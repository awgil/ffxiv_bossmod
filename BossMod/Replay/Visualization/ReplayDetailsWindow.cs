using Autofac;
using BossMod.Autorotation;
using HTimeline = BossMod.Dev.Timeline;
using BossMod.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using System.IO;
using System.Reflection;

namespace BossMod.ReplayVisualization;

class ReplayDetailsWindow : UIWindow
{
    private readonly ILifetimeScope _parentScope;
    private ILifetimeScope _playerScope;
    private ReplayPlayer Player => _playerScope.Resolve<ReplayPlayer>();
    private BossModuleManager Bmm => _playerScope.Resolve<BossModuleManager>();
    private ZoneModuleManager Zmm => _playerScope.Resolve<ZoneModuleManager>();
    private RotationModuleManager Rmm => _playerScope.Resolve<RotationModuleManager>();
    private AIHintsBuilder HintsBuilder => _playerScope.Resolve<AIHintsBuilder>();
    private AIHints Hints => _playerScope.Resolve<AIHints>();
    private RotationDatabase RotationDB => _playerScope.Resolve<RotationDatabase>();
    private readonly DateTime _first;
    private readonly DateTime _last;
    private readonly HTimeline _scrub;
    private DateTime _curTime; // note that is could fall between frames
    private DateTime _prevFrame;
    private float _playSpeed;
    private float _azimuth;
    private bool _azimuthOverride = true;
    private int _povSlot = PartyState.PlayerSlot;
    private readonly PartyRolesConfig _roles = Service.Config.Get<PartyRolesConfig>();
    private bool _showDebug = true;
    private TimeSpan _lastDrawTime;
    private readonly EventList _events;
    private readonly ReplayAnalysis.AnalysisManager _analysis;
    private readonly ReplayCastLog _castLog;
    private readonly ReplayTrail _trail;
    private readonly ReplayZoneOverlay _zoneOverlay;
    private UIWindow? _modulePopout;
    private GenericDrawModule? _debugModule;
    private readonly EventSubscriptions _subscriptions;
    private readonly ReplayViewerConfig _viewerConfig;
    private readonly List<(DateTime Time, ulong InstanceID, string Name)> _deaths;
    private bool _drawAllActors;
    private float _arenaColumnWidth;
    private WPos? _rulerA;
    private WPos? _rulerB;
    private float _rulerHalfWidth = 1;
    private float _rulerHalfAngle = 45;
    private RulerShape _rulerShape;
    bool _drawPaused;

    private readonly UITree _pfTree = new();
    private AIHintsVisualizer? _pfVisu;
    private float _pfCushion;
    private Positional _pfPositional = Positional.Any;
    private enum RulerShape
    {
        None,
        Line,
        Circle,
        Cone,
        Rect
    }

    public DateTime CurrentTime
    {
        get => _curTime;
        set => MoveTo(value);
    }

    public ReplayDetailsWindow(Replay data, DateTime? initialTime, ILifetimeScope scope) : base($"Replay: {data.Path}", false, default)
    {
        Size = (ImGui.GetMainViewport().Size - new Vector2(150, 150)) / ImGuiHelpers.GlobalScale;
        _parentScope = scope;
        _playerScope = ReplayPlayer.CreateScope(data, _parentScope);
        Player.HandleReplayEvents = true;
        _first = data.Ops[0].Timestamp;
        _last = data.Ops[^1].Timestamp;
        _curTime = initialTime ?? _first;
        _scrub = new(0, MathF.Max(1, (float)(_last - _first).TotalSeconds)) { FitToWidth = true, HoverTooltip = false, HighlightRows = false, FormatTime = FormatReplayTime };
        _scrub.Rows.Add(new ScrubRow(this));
        Player.AdvanceTo(_curTime, UpdateWorld);
        _events = new(data, MoveTo, _parentScope.Resolve<RotationDatabase>().Plans, this);
        _viewerConfig = _parentScope.Resolve<ConfigRoot>().Get<ReplayViewerConfig>();
        _deaths = CollectDeaths(data);
        _analysis = new([data]);
        _castLog = new(data, _viewerConfig, MoveTo);
        _trail = new(data, _viewerConfig);
        _zoneOverlay = new(_viewerConfig);
        _subscriptions = new(
            _parentScope.Resolve<ModulePackService>().BeforeModified.Subscribe(() => _drawPaused = true),
            _parentScope.Resolve<ModulePackService>().Modified.Subscribe(() =>
            {
                var ts = Player.WorldState.CurrentTime;
                MoveTo(_first); // recreate player state
                MoveTo(ts);
                _drawPaused = false;
            })
        );
    }

    protected override void Dispose(bool disposing)
    {
        _modulePopout?.Dispose();
        _debugModule?.Dispose();
        _analysis.Dispose();
        _playerScope.Dispose();
        _subscriptions.Dispose();
        base.Dispose(disposing);
    }

    public override void Draw()
    {
        if (_drawPaused)
        {
            ImGui.Text("Reloading modules...");
            return;
        }

        var curFrame = DateTime.Now;
        if (_playSpeed > 0)
            MoveTo(_curTime + (curFrame - _prevFrame) * _playSpeed);
        _prevFrame = curFrame;

        DrawControlRow();
        DrawTimelineRow();

        HintsBuilder.Update(Hints, _povSlot, false);
        Rmm.PlayerSlot = _povSlot;
        Rmm.Update(0, false, false);
        _zoneOverlay.Update(Hints, _curTime); // after rotation modules, which can add goal zones too

        var module = Bmm.DrawnModule ?? _debugModule;
        var pov = Bmm.WorldState.Party[_povSlot];
        var resetPF = false;
        module?.Arena.ScaleOverride = _viewerConfig.ArenaScale;

        using (var layout = ImRaii.Table("layout", 2, ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerV))
        {
            if (layout)
            {
                var arenaWidth = ArenaColumnWidth(module);
                ImGui.TableSetupColumn("Arena", ImGuiTableColumnFlags.WidthFixed, arenaWidth);
                ImGui.TableSetupColumn("Details", ImGuiTableColumnFlags.WidthStretch);
                // follow the arena when its size changes (scale slider); a manually dragged divider is kept otherwise
                if (_arenaColumnWidth != 0 && _arenaColumnWidth != arenaWidth)
                    ImGuiP.TableSetColumnWidth(0, arenaWidth);
                _arenaColumnWidth = arenaWidth;
                ImGui.TableNextRow();

                ImGui.TableNextColumn();
                using (ImRaii.Child("arena"))
                    DrawArenaColumn(module, pov);

                ImGui.TableNextColumn();
                using (ImRaii.Child("details", default, false, ImGuiWindowFlags.HorizontalScrollbar))
                    resetPF |= DrawDetailsColumn(module, pov);
            }
        }

        if (resetPF)
            ResetPF();
    }

    private static float ArenaColumnWidth(BossModule? module)
    {
        if (module == null)
            return 400 * ImGuiHelpers.GlobalScale;
        var arena = module.Arena;
        return 2 * (arena.ScreenMarginSize + (arena.Config.AddSlackForRotations ? 1.5f : 1.0f) * arena.ScreenHalfSize) + 2 * ImGui.GetStyle().WindowPadding.X;
    }

    private void DrawArenaColumn(BossModule? module, Actor? pov)
    {
        // above the arena, so resizing the arena doesn't move the slider while it is being dragged
        ImGui.SetNextItemWidth(150);
        if (ImGui.SliderFloat("Arena scale", ref _viewerConfig.ArenaScale, 0.25f, 4, "%.2f", ImGuiSliderFlags.Logarithmic))
            _viewerConfig.Modified.Fire();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Replay viewer only, your radar window keeps its own scale. Ctrl+click to type a value.");

        if (Zmm.ActiveModule is { } zm)
        {
            if (zm.WantDrawHints())
                zm.DrawGlobalHints();

            if (zm.GetWindowDescription() is { } desc)
            {
                _modulePopout ??= new UISimpleWindow($"{desc.Name}###replay-zonemod", () => zm.DrawWindow(Rmm), true, new(600, 400), desc.Flags)
                {
                    IsOpen = true
                };
            }
            else
            {
                _modulePopout?.Dispose();
                _modulePopout = null;
            }
        }

        DrawActiveModule(module);
        if (module != null)
        {
            DrawAllActors(module);
            UpdateRuler(module);
        }

        ImGui.Checkbox("Draw all actors", ref _drawAllActors);
        ImGui.SameLine();
        ImGui.Checkbox("Show debug", ref _showDebug);
        if (_drawAllActors)
        {
            if (ImGui.Checkbox("Group same names", ref _viewerConfig.GroupHoveredActors))
                _viewerConfig.Modified.Fire();
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("List actors under the cursor that share a name as one line with a count. Turn off to see every actor with its instance ID.");
            ImGui.SameLine();
            if (ImGui.Checkbox("Magnifier", ref _viewerConfig.ShowMagnifier))
                _viewerConfig.Modified.Fire();
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Zoom in on the actors around the cursor. A number marks a spot that several actors share.");
        }
        DrawRulerControls(module);
        _trail.DrawControls(Player.WorldState, _povSlot);
        _zoneOverlay.DrawControls();

        if (!_azimuthOverride)
            _azimuth = Bmm.WorldState.Client.CameraAzimuth.Deg;
        ImGui.SetNextItemWidth(150);
        ImGui.DragFloat("Camera azimuth", ref _azimuth, 1, -180, 180);
        ImGui.SameLine();
        ImGui.Checkbox("Override", ref _azimuthOverride);

        DrawGauge();
    }

    private static bool MouseOverArena(MiniArena arena)
    {
        var halfSize = arena.ScreenMarginSize + (arena.Config.AddSlackForRotations ? 1.5f : 1.0f) * arena.ScreenHalfSize;
        var offset = ImGui.GetMousePos() - arena.ScreenCenter;
        return ImGui.IsWindowHovered() && Math.Abs(offset.X) <= halfSize && Math.Abs(offset.Y) <= halfSize;
    }

    private void UpdateRuler(BossModule module)
    {
        if (_rulerShape == RulerShape.None)
            return;

        var arena = module.Arena;
        var mouse = ImGui.GetMousePos();
        var overArena = MouseOverArena(arena);
        // hold shift to place a point exactly under the mouse, without snapping
        var snapped = false;
        var cursorPos = overArena ? RulerSnap(module, mouse, !ImGui.GetIO().KeyShift, out snapped) : (WPos?)null;

        if (cursorPos != null && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            if (_rulerA == null || _rulerB != null)
            {
                _rulerA = cursorPos;
                _rulerB = null;
            }
            else
            {
                _rulerB = cursorPos;
            }
        }
        if (overArena && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            _rulerA = _rulerB = null;

        // everything is drawn with a dark outline, so it stays readable over bright AOEs
        const uint color = 0xff00ffff;
        const uint outline = 0xff000000;
        if (snapped && cursorPos is { } snap)
            OutlinedCircle(arena, snap, 0.6f, 0xffffffff);
        if (_rulerA is { } a)
        {
            OutlinedCircle(arena, a, 0.3f, color);
            if ((_rulerB ?? cursorPos) is { } b)
            {
                RulerOutline(arena, a, b, outline, 5);
                RulerOutline(arena, a, b, color, 2);
                OutlinedCircle(arena, b, 0.3f, color);
                RulerLabel(arena, b, $"{(b - a).Length():f2}", color);
            }
        }
    }

    private void RulerOutline(MiniArena arena, WPos a, WPos b, uint color, float thickness)
    {
        var dir = b - a;
        var length = dir.Length();
        arena.AddLine(a, b, color, thickness);
        switch (_rulerShape)
        {
            case RulerShape.Circle:
                arena.AddCircle(a, length, color, thickness);
                break;
            case RulerShape.Cone:
                arena.AddCone(a, length, Angle.FromDirection(dir), _rulerHalfAngle.Degrees(), color, thickness);
                break;
            case RulerShape.Rect:
                arena.AddRect(a, Angle.FromDirection(dir).ToDirection(), length, 0, _rulerHalfWidth, color, thickness);
                break;
        }
    }

    private static void OutlinedCircle(MiniArena arena, WPos center, float radius, uint color)
    {
        arena.AddCircle(center, radius, 0xff000000, 4);
        arena.AddCircle(center, radius, color, 2);
    }

    private static void RulerLabel(MiniArena arena, WPos anchor, string text, uint color)
    {
        var size = ImGui.CalcTextSize(text);
        var pos = arena.WorldPositionToScreenPosition(anchor) + new Vector2(8, -size.Y - 6);
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos - new Vector2(3, 1), pos + size + new Vector2(3, 1), 0xd0000000, 3);
        dl.AddText(pos, color, text);
    }

    // snaps to an actor or the arena center if one is within a few pixels of the mouse
    private WPos RulerSnap(BossModule module, Vector2 mouse, bool allowSnap, out bool snapped)
    {
        var arena = module.Arena;
        const float snapPixels = 8;
        snapped = false;
        var best = arena.ScreenPositionToWorldPosition(mouse);
        if (!allowSnap)
            return best;

        var bestDistance = snapPixels;
        foreach (var pos in Player.WorldState.Actors.Where(a => _drawAllActors || a.IsTargetable || a.Type == ActorType.Player).Select(a => a.Position).Prepend(module.Center))
        {
            var distance = (arena.WorldPositionToScreenPosition(pos) - mouse).Length();
            if (distance <= bestDistance && (!snapped || distance < bestDistance))
            {
                snapped = true;
                bestDistance = distance;
                best = pos;
            }
        }
        return best;
    }

    private void DrawRulerControls(BossModule? module)
    {
        ImGui.SetNextItemWidth(150);
        UICombo.Enum("Ruler", ref _rulerShape);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Left click two points on the arena to measure between them; snaps to actors and the arena center (white ring), hold Shift to place a point freely. Right click clears.");
        if (_rulerShape == RulerShape.None)
            return;

        ImGui.SetNextItemWidth(150);
        if (_rulerShape == RulerShape.Cone)
            ImGui.SliderFloat("Half angle", ref _rulerHalfAngle, 1, 180, "%.1f");
        else if (_rulerShape == RulerShape.Rect)
            ImGui.SliderFloat("Half width", ref _rulerHalfWidth, 0.5f, 50, "%.1f");

        if (_rulerA is { } a && _rulerB is { } b)
        {
            var dir = b - a;
            var length = dir.Length();
            var angle = Angle.FromDirection(dir).Deg;
            ImGui.SetNextItemWidth(150);
            var changed = ImGui.SliderFloat("Length", ref length, 0.1f, 100, "%.2f");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(150);
            changed |= ImGui.SliderFloat("Angle", ref angle, -180, 180, "%.1f");
            if (changed)
                _rulerB = a + length * angle.Degrees().ToDirection();
            ImGui.SameLine();
            if (ImGui.Button("Clear"))
                _rulerA = _rulerB = null;
        }

        DrawRulerReadout(module);
    }

    private void DrawRulerReadout(BossModule? module)
    {
        if (_rulerA is not { } a)
        {
            ImGui.TextUnformatted("Ruler: click the first point");
            return;
        }
        if (_rulerB is not { } b)
        {
            ImGui.TextUnformatted($"Ruler: from {a}, click the second point");
            return;
        }
        var d = b - a;
        ImGui.TextUnformatted($"Ruler: {a} -> {b}");
        ImGui.TextUnformatted($"Offset: dx={d.X:f2}, dz={d.Z:f2}, distance {d.Length():f2}, angle {Angle.FromDirection(d).Deg:f1} deg");
        if (module != null)
            ImGui.TextUnformatted($"From center: {a - module.Center} -> {b - module.Center}");
    }

    private bool DrawDetailsColumn(BossModule? module, Actor? pov)
    {
        var resetPF = false;
        using var tabs = ImRaii.TabBar("details_tabs");
        if (!tabs)
            return false;

        using (var tab = ImRaii.TabItem("Actors"))
        {
            if (tab)
            {
                resetPF |= DrawPartyTable();
                DrawEnemyTables();
                DrawAllActorsTable();
            }
        }

        using (var tab = ImRaii.TabItem("Casts"))
            if (tab)
                _castLog.Draw(_curTime);

        using (var tab = ImRaii.TabItem("Plan execution"))
            if (tab)
                resetPF |= DrawPlanExecution(pov);

        using (var tab = ImRaii.TabItem("AI hints"))
            if (tab)
                DrawAI();

        using (var tab = ImRaii.TabItem("Events"))
        {
            if (tab)
            {
                ImGui.TextUnformatted($"Game version: {Player.Replay.GameVersion}");
                _events.Draw();
            }
        }

        using (var tab = ImRaii.TabItem("Analysis"))
            if (tab)
                _analysis.Draw();

        using (var tab = ImRaii.TabItem("Module"))
            if (tab)
                DrawModuleInfo(module, pov);

        using (var tab = ImRaii.TabItem("Config"))
            if (tab)
                _playerScope.Resolve<ConfigUI>().Draw();

        return resetPF;
    }

    private bool DrawPlanExecution(Actor? pov)
    {
        var resetPF = UIRotationWindow.DrawRotationSelector(Rmm);

        if (Bmm.DrawnModule != null && ImGui.Button("Timeline"))
        {
            _ = new StateMachineWindow(Bmm.DrawnModule);
        }

        if (Bmm.DrawnModule?.Info?.PlanLevel > 0)
        {
            ImGui.SameLine();
            var plans = RotationDB.Plans.GetPlans(Bmm.DrawnModule.GetType(), pov?.Class ?? Class.None);
            var newSel = UIPlanDatabaseEditor.DrawPlanCombo(plans, plans.SelectedIndex, "Plan");
            if (newSel != plans.SelectedIndex)
            {
                plans.SelectedIndex = newSel;
                RotationDB.Plans.ModifyManifest(Bmm.DrawnModule.GetType(), pov?.Class ?? Class.None);
                resetPF = true;
            }

            ImGui.SameLine();
            if (ImGui.Button(plans.SelectedIndex >= 0 ? "Edit" : "New"))
            {
                if (plans.SelectedIndex < 0)
                {
                    var plan = new Plan($"New {plans.Plans.Count + 1}", Bmm.DrawnModule.GetType()) { Guid = Guid.NewGuid().ToString(), Class = pov?.Class ?? Class.None, Level = Bmm.DrawnModule.Info.PlanLevel };
                    plans.SelectedIndex = plans.Plans.Count;
                    RotationDB.Plans.ModifyPlan(null, plan);
                }

                var enc = Player.Replay.Encounters.FirstOrDefault(e => e.InstanceID == Bmm.DrawnModule.PrimaryActor.InstanceID);
                if (enc != null)
                {
                    _ = new ReplayTimelineWindow(Player.Replay, enc, BitMask.Build(_povSlot), RotationDB.Plans, this);
                }
            }
        }

        // TODO: more fancy action history/queue...
        ImGui.TextUnformatted($"Modules: {Rmm}");
        ImGui.TextUnformatted($"GCD={Bmm.WorldState.Client.Cooldowns[ActionDefinitions.GCDGroup].Remaining:f3}, AnimLock={Bmm.WorldState.Client.AnimationLock:f3}, Combo={Bmm.WorldState.Client.ComboState.Remaining:f3}, RBIn={Bmm.RaidCooldowns.NextDamageBuffIn():f3}");
        if (pov != null)
        {
            var best = Hints.ActionsToExecute.FindBest(Bmm.WorldState, pov, Bmm.WorldState.Client.Cooldowns, Bmm.WorldState.Client.AnimationLock, Hints, 0.02f, false);
            ImGui.TextUnformatted($"! {best.Action} ({best.Priority:f2}) in {best.Delay:f3} @ {best.Target}");
        }
        foreach (var a in Hints.ActionsToExecute.Entries)
        {
            ImGui.TextUnformatted($"> {a.Action} ({a.Priority:f2}) in {a.Delay:f3} @ {a.Target}");
        }
        return resetPF;
    }

    private void DrawModuleInfo(BossModule? module, Actor? pov)
    {
        ImGui.TextUnformatted($"Loaded modules: {Bmm.LoadedModules.Count}, active: {Bmm.LoadedModules.Count(m => m.StateMachine.ActiveState != null)}");
        ImGui.TextUnformatted($"Drawn module: {Bmm.DrawnModule?.GetType()}");
        ImGui.TextUnformatted($"Zone module: {Zmm.ActiveModule?.GetType()}");
        if (module == null)
            return;

        ImGui.Separator();
        ImGui.TextUnformatted($"Current state: {module.StateMachine.ActiveState?.ID:X}, time since pull: {module.StateMachine.TimeSinceActivation:f3}");
        ImGui.TextUnformatted($"Draw time: {_lastDrawTime.TotalMilliseconds:f3}ms, draw cache: {module.Arena.DrawCacheStats()}");
        if (pov != null)
        {
            var povOffset = pov.Position - module.Center;
            ImGui.TextUnformatted($"Player offset: {povOffset} [R={povOffset.Length():f3}, dir={Angle.FromDirection(povOffset)}]");
        }
        ImGui.TextWrapped($"Components: {string.Join(", ", module.Components.Select(c => c.GetType().Name))}");
    }

    private void DrawGauge()
    {
        if (_showDebug && _povSlot == 0 && Bmm.WorldState.Party[0] is { } player)
            Service.GaugeVisualizer.Draw(player, Bmm.WorldState.Client);
    }

    private void DrawControlRow()
    {
        ImGui.TextUnformatted($"{_curTime:O}");
        ImGui.SameLine();
        if (UIMisc.IconButtonWithText(FontAwesomeIcon.StepBackward, "20s"))
            Rewind(20);
        ImGui.SameLine();
        if (UIMisc.IconButtonWithText(FontAwesomeIcon.StepBackward, "5s"))
            Rewind(5);
        ImGui.SameLine();
        if (UIMisc.IconButtonWithText(FontAwesomeIcon.StepBackward, "1s"))
            Rewind(1);
        ImGui.SameLine();
        if (UIMisc.IconButton(FontAwesomeIcon.StepBackward))
            RewindPrevFrame();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Back 1 frame");
        ImGui.SameLine();
        if (UIMisc.IconButton(_playSpeed == 0 ? FontAwesomeIcon.Play : FontAwesomeIcon.Pause))
            _playSpeed = _playSpeed == 0 ? 1 : 0;
        ImGui.SameLine();
        if (UIMisc.IconButton(FontAwesomeIcon.StepForward))
            AdvanceNextFrame();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Forward 1 frame");
        ImGui.SameLine();
        if (UIMisc.IconButtonWithText(FontAwesomeIcon.Play, "0.2x"))
            _playSpeed = 0.2f;
        ImGui.SameLine();
        if (UIMisc.IconButtonWithText(FontAwesomeIcon.Play, "1x"))
            _playSpeed = 1;
        ImGui.SameLine();
        if (UIMisc.IconButtonWithText(FontAwesomeIcon.Play, "10x"))
            _playSpeed = 10;

        ImGui.SameLine();
        if (ImGui.Button("Split"))
            SplitLog();
        ImGui.SameLine();
        if (ImGui.Button("Split (encounter)"))
            IsolateEncounter();
        ImGui.SameLine();
        if (ImGui.Checkbox("Deaths on timeline", ref _viewerConfig.ShowDeaths))
            _viewerConfig.Modified.Fire();
        if (_viewerConfig.ShowDeaths)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(110);
            if (UICombo.Enum("###deathfilter", ref _viewerConfig.ShowDeathsOf))
                _viewerConfig.Modified.Fire();
        }
    }

    private void DrawTimelineRow()
    {
        _scrub.LabelSizeRaw = new(0, 24);
        _scrub.AxisHeightRaw = 20;
        _scrub.Size = new(0, _scrub.AxisHeight + _scrub.RowHeight);
        _scrub.Draw();
    }

    private static string FormatReplayTime(float seconds) => $"{(int)(seconds / 60)}:{(int)(seconds % 60):d2}";

    // the scrub bar, a single row on the horizontal timeline: pull spans, user markers, deaths and the playback cursor; click or drag and release to seek
    private sealed class ScrubRow(ReplayDetailsWindow w) : Dev.TimelineRow
    {
        private readonly record struct Marker(float X, string Label, DateTime? Death);

        public override void DrawLabel(HTimeline timeline) { }

        public override void DrawTrack(HTimeline timeline)
        {
            var dl = ImGui.GetWindowDrawList();
            var origin = ImGui.GetCursorScreenPos();
            var h = timeline.RowHeight;
            var len = timeline.AxisLength;
            float X(DateTime t) => origin.X + timeline.TimeToX((float)(t - w._first).TotalSeconds);

            dl.AddRectFilled(origin, origin + new Vector2(len, h), ImGui.GetColorU32(ImGuiCol.FrameBg));

            List<Marker> markers = [];
            foreach (var e in w.Player.Replay.Encounters)
            {
                var name = BossModuleRegistry.FindByOID(e.OID)?.ModuleType?.Name ?? "<unknown>";
                var x0 = X(e.Time.Start);
                var x1 = MathF.Max(X(e.Time.End), x0 + 2);
                dl.AddRectFilled(new(x0, origin.Y), new(x1, origin.Y + h), 0x5030a030);
                dl.AddLine(new(x0, origin.Y), new(x0, origin.Y + h), 0xff00ff00, 2);
                dl.AddLine(new(x1, origin.Y), new(x1, origin.Y + h), 0xff0000ff, 2);
                var textSize = ImGui.CalcTextSize(name);
                if (textSize.X + 8 < x1 - x0)
                    dl.AddText(new(x0 + 4, origin.Y + (h - textSize.Y) * 0.5f), 0xc0ffffff, name);
                markers.Add(new(x0, $"{name} start", null));
                markers.Add(new(x1, $"{name} end ({(e.Time.End - e.Time.Start).TotalSeconds:f0}s)", null));
            }
            foreach (var m in w.Player.Replay.UserMarkers)
            {
                var x = X(m.Key);
                dl.AddLine(new(x, origin.Y), new(x, origin.Y + h), 0xffff8000, 2);
                markers.Add(new(x, $"User marker: {m.Value}", null));
            }
            if (w._viewerConfig.ShowDeaths)
            {
                var y = origin.Y + h * 0.5f;
                foreach (var (time, instanceID, name) in w._deaths)
                {
                    if (!w.DeathVisible(instanceID))
                        continue;
                    var x = X(time);
                    dl.AddLine(new(x - 4, y - 4), new(x + 4, y + 4), 0xff000000, 4);
                    dl.AddLine(new(x - 4, y + 4), new(x + 4, y - 4), 0xff000000, 4);
                    dl.AddLine(new(x - 4, y - 4), new(x + 4, y + 4), 0xff3050ff, 2);
                    dl.AddLine(new(x - 4, y + 4), new(x + 4, y - 4), 0xff3050ff, 2);
                    markers.Add(new(x, $"{name} died {w.TimeLabel(time)}", time));
                }
            }

            // playback cursor
            var cx = X(w._curTime);
            dl.AddLine(new(cx, origin.Y), new(cx, origin.Y + h), 0xff00ffff, 2);
            dl.AddTriangleFilled(new(cx - 5, origin.Y), new(cx + 5, origin.Y), new(cx, origin.Y + 6), 0xff00ffff);

            ImGui.InvisibleButton("scrub", new(MathF.Max(1, len), h));
            var mouse = ImGui.GetMousePos();
            var near = markers.Where(m => Math.Abs(m.X - mouse.X) <= 5 * ImGuiHelpers.GlobalScale).ToList();
            var mouseTime = w._first + TimeSpan.FromSeconds(timeline.CoordinatesToTime(mouse));

            if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                // preview where the release will land; seeking backwards replays from the start, so it only happens on release
                var mx = Math.Clamp(mouse.X, origin.X, origin.X + len);
                dl.AddLine(new(mx, origin.Y), new(mx, origin.Y + h), 0xc0ffffff, 1);
                ImGui.SetTooltip(w.TimeLabel(mouseTime));
            }
            else if (ImGui.IsItemHovered())
            {
                var lines = new List<string> { $"{FormatReplayTime((float)(mouseTime - w._first).TotalSeconds)}, {w.TimeLabel(mouseTime)}" };
                lines.AddRange(near.Select(m => m.Label));
                if (near.Any(m => m.Death != null))
                    lines.Add("Click to jump to 3s before the death");
                ImGui.SetTooltip(string.Join("\n", lines));
            }

            if (ImGui.IsItemDeactivated())
            {
                var death = near.Select(m => m.Death).FirstOrDefault(d => d != null);
                var start = near.FirstOrDefault(m => m.Label.EndsWith(" start", StringComparison.Ordinal));
                DateTime target;
                if (death != null)
                    target = death.Value.AddSeconds(-3); // a bit before, so the mechanic that caused it is visible
                else if (start != default)
                    target = w.Player.Replay.Encounters.MinBy(e => Math.Abs(X(e.Time.Start) - mouse.X))!.Time.Start;
                else
                    target = mouseTime;
                w.MoveTo(target < w._first ? w._first : target > w._last ? w._last : target);
            }
        }
    }

    // party membership comes from the world state at the current replay time, the replay itself doesn't keep party history
    private bool DeathVisible(ulong instanceID) => _viewerConfig.ShowDeathsOf switch
    {
        ReplayViewerConfig.DeathFilter.Party => Player.WorldState.Party.FindSlot(instanceID) is >= 0 and < PartyState.MaxPartySize,
        ReplayViewerConfig.DeathFilter.Me => Player.WorldState.Party.FindSlot(instanceID) == PartyState.PlayerSlot,
        _ => true,
    };

    private string TimeLabel(DateTime t)
    {
        var enc = Player.Replay.Encounters.Find(e => e.Time.Start <= t && e.Time.End >= t);
        return enc != null ? $"{(t - enc.Time.Start).TotalSeconds:f1}s into the pull" : $"at {t:HH:mm:ss}";
    }

    private static List<(DateTime Time, ulong InstanceID, string Name)> CollectDeaths(Replay data)
    {
        List<(DateTime Time, ulong InstanceID, string Name)> deaths = [];
        foreach (var p in data.Participants.Where(p => p.Type == ActorType.Player))
            foreach (var (time, dead) in p.DeadHistory)
                if (dead)
                    deaths.Add((time, p.InstanceID, p.NameAt(time).name ?? $"{p.InstanceID:X}"));
        deaths.SortBy(d => d.Time);
        return deaths;
    }

    private void DrawActiveModule(BossModule? module)
    {
        if (module == null)
            return;

        ImGui.Text($"{module.WorldState.Network.LastRTT * 1000:f1}ms {1 / module.WorldState.Frame.DurationRaw:f1}fps");

        if (module.WorldState.Client.CountdownRemaining != null)
        {
            ImGui.SameLine();
            ImGui.Text($"Countdown: {module.WorldState.Client.CountdownRemaining.Value:f3}");
        }

        var drawTimerPre = DateTime.Now;
        module.Draw(_azimuthOverride ? _azimuth.Degrees() : module.WorldState.Client.CameraAzimuth, _povSlot, true, true, Hints);
        _lastDrawTime = DateTime.Now - drawTimerPre;
        DrawOverlays(module);

        if (_showDebug && module.Raid[_povSlot] is var pc && pc != null)
        {
            if (Hints.ForcedMovement != null)
            {
                var movementDest = pc.Position + new WDir(Hints.ForcedMovement.Value.XZ());
                module.Arena.AddLine(pc.Position, movementDest, 0x80ff00ff);
                module.Arena.AddCircle(movementDest, 0.5f, 0x80ff00ff);
            }

            var movement = module.CalculateMovementHintsForRaidMember(_povSlot, pc);
            foreach (var (from, to, col) in movement)
            {
                module.Arena.AddLine(from, to, (col & 0xffffff) | 0x80000000);
                module.Arena.AddCircle(to, 0.5f, (col & 0xffffff) | 0x80000000);
            }
        }
    }

    // the module has already popped its clip rect, so clip to the arena square again
    private void DrawOverlays(BossModule module)
    {
        var arena = module.Arena;
        var halfSize = new Vector2(arena.ScreenMarginSize + (arena.Config.AddSlackForRotations ? 1.5f : 1.0f) * arena.ScreenHalfSize);
        ImGui.PushClipRect(arena.ScreenCenter - halfSize, arena.ScreenCenter + halfSize, true);
        _zoneOverlay.DrawOverlay(arena);
        _castLog.DrawOverlay(arena, _curTime);
        _trail.DrawOverlay(arena, Player.WorldState, _povSlot, _curTime);
        ImGui.PopClipRect();
    }

    private void DrawAllActors(BossModule module)
    {
        if (!_drawAllActors)
            return;

        var cursor = ImGui.GetMousePos();
        List<(Actor Actor, float DistSq)> hovered = [];

        foreach (var actor in module.WorldState.Actors)
        {
            module.Arena.ActorInsideBounds(actor.Position, actor.Rotation, ArenaColor.Object);
            var s = module.Arena.WorldPositionToScreenPosition(actor.Position);
            var distSq = (s - cursor).LengthSquared();
            if (distSq < 100)
                hovered.Add((actor, distSq));
        }

        // one tooltip for everyone under the cursor, stacked actors would cover each other's; the nearest is listed first and ringed
        hovered.SortBy(h => h.DistSq);
        WPos? nearest = hovered.Count > 0 ? hovered[0].Actor.Position : null;
        var magnify = _viewerConfig.ShowMagnifier && MouseOverArena(module.Arena);
        if (magnify)
            ReplayMagnifier.Draw(module.Arena, module.WorldState, _povSlot, nearest, _rulerShape != RulerShape.None ? _rulerA : null, _rulerB);
        if (nearest is { } pos)
        {
            OutlinedCircle(module.Arena, pos, 0.8f, 0xffffffff);
            var actors = hovered.Select(h => h.Actor);
            if (magnify)
                DrawActorTooltip(actors, cursor, ReplayMagnifier.HalfSize + 8);
            else
                DrawActorTooltip(actors, module.Arena.WorldPositionToScreenPosition(pos), 24);
        }
    }

    // drawn next to the anchor instead of the mouse, flipped to the other side if it doesn't fit on the screen
    private void DrawActorTooltip(IEnumerable<Actor> actors, Vector2 anchor, float distance)
    {
        var lines = _viewerConfig.GroupHoveredActors
            ? actors.GroupBy(a => (a.OID, a.Name)).Select(g => g.Count() > 1 ? $"{g.Key.OID:X} '{g.Key.Name}' x{g.Count()}" : g.First().ToString())
            : actors.Select(a => a.ToString());
        var text = string.Join("\n", lines);

        var viewport = ImGui.GetWindowViewport();
        var min = viewport.Pos;
        var max = viewport.Pos + viewport.Size;
        var size = ImGui.CalcTextSize(text) + 2 * ImGui.GetStyle().WindowPadding;
        var x = anchor.X + distance;
        if (x + size.X > max.X)
            x = anchor.X - distance - size.X;
        ImGui.SetNextWindowPos(new(MathF.Max(x, min.X), MathF.Max(MathF.Min(anchor.Y, max.Y - size.Y), min.Y)));
        ImGui.SetTooltip(text);
    }

    // x, z, rot, hp, name, target, cast, statuses
    private void DrawCommonColumns(Actor actor)
    {
        (WPos center, float radius) bounds = Bmm.DrawnModule == null ? (new(100, 100), 20) : (Bmm.DrawnModule.Center, Bmm.DrawnModule.Bounds.Radius);
        var minx = bounds.center.X - bounds.radius;
        var maxx = bounds.center.X + bounds.radius;
        var minz = bounds.center.Z - bounds.radius;
        var maxz = bounds.center.Z + bounds.radius;

        var posX = actor.Position.X;
        var posZ = actor.Position.Z;
        var rot = actor.Rotation.Deg;
        var modified = false;
        ImGui.TableNextColumn();
        modified |= ImGui.DragFloat("###X", ref posX, 0.25f, minx, maxx);
        ImGui.TableNextColumn();
        modified |= ImGui.DragFloat("###Z", ref posZ, 0.25f, minz, maxz);
        ImGui.TableNextColumn();
        modified |= ImGui.DragFloat("###Rot", ref rot, 1, -180, 180);
        if (modified)
            actor.PosRot = new(posX, actor.PosRot.Y, posZ, rot.Degrees().Rad);

        ImGui.TableNextColumn();
        if (actor.HPMP.MaxHP > 0)
        {
            var frac = Math.Min((float)(actor.HPMP.CurHP + actor.HPMP.Shield) / actor.HPMP.MaxHP, 1);
            ImGui.ProgressBar(frac, new(ImGui.GetColumnWidth(), 0), $"{frac:#0.#%} ({actor.HPMP.CurHP} + {actor.HPMP.Shield} / {actor.HPMP.MaxHP}) [{actor.PendingHPDifference} pending]");
        }

        ImGui.TableNextColumn();
        ImGui.TextUnformatted($"{(actor.IsDead ? "(Dead) " : "")}{actor} (r={actor.HitboxRadius:f2}, s={(actor.Position - actor.PrevPosition).Length() / Player.WorldState.Frame.Duration:f3})");

        ImGui.TableNextColumn();
        var target = Player.WorldState.Actors.Find(actor.TargetID);
        if (target != null)
        {
            var dist = target.DistanceToHitbox(actor);
            var distfull = dist + target.HitboxRadius + actor.HitboxRadius;
            ImGui.TextUnformatted($"{target} (d={distfull:f3} hb={dist:f3})");
        }

        ImGui.TableNextColumn();
        if (actor.CastInfo != null)
            ImGui.TextUnformatted($"{actor.CastInfo.Action}: {Utils.CastTimeString(actor.CastInfo)}");

        ImGui.TableNextColumn();
        var numRealStatuses = actor.Statuses.Count(s => s.ID != 0);
        var numIncoming = actor.IncomingEffects.Count(i => i.GlobalSequence != 0);
        ImGui.TextUnformatted($"{(actor.PendingKnockbacks.Count > 0 ? "Knockbacks pending, " : "")}{(actor.MountId != 0 ? $"Mounted ({actor.MountId}), " : "")}{numRealStatuses} + {actor.PendingStatuses.Count} statuses, {actor.PendingDispels.Count} dispels, {numIncoming} incoming effects");
        if (ImGui.IsItemHovered() && numRealStatuses + actor.PendingStatuses.Count + actor.PendingDispels.Count + numIncoming > 0)
        {
            using var tooltip = ImRaii.Tooltip();
            if (tooltip.Alive)
            {
                string fromString(string prefix, ulong instanceId) => instanceId == 0 ? "" : $", {prefix} {Player.WorldState.Actors.Find(instanceId)?.ToString() ?? instanceId.ToString("X")}";
                for (var i = 0; i < actor.Statuses.Length; ++i)
                {
                    ref var s = ref actor.Statuses[i];
                    if (s.ID != 0)
                    {
                        ImGui.TextUnformatted($"[{i}] {Utils.StatusString(s.ID)} ({s.Extra}): {Utils.StatusTimeString(s.ExpireAt, Player.WorldState.CurrentTime)}{fromString("from", s.SourceID)}");
                    }
                }
                foreach (ref var s in actor.PendingStatuses.AsSpan())
                {
                    ImGui.TextUnformatted($"[pending] {Utils.StatusString(s.StatusId)} ({s.ExtraLo}){fromString("from", s.Effect.SourceInstanceId)}");
                }
                foreach (ref var s in actor.PendingDispels.AsSpan())
                {
                    ImGui.TextUnformatted($"[dispel] {Utils.StatusString(s.StatusId)}{fromString("by", s.Effect.SourceInstanceId)}");
                }
                for (var i = 0; i < actor.IncomingEffects.Length; ++i)
                {
                    ref var inc = ref actor.IncomingEffects[i];
                    if (inc.GlobalSequence != 0)
                    {
                        ImGui.TextUnformatted($"[incoming {i}] {inc.GlobalSequence}/{inc.TargetIndex} {inc.Action}{fromString("from", inc.SourceInstanceId)}");
                    }
                }
            }
        }
    }

    // actor tables keep at least this width; the details column scrolls sideways when it is narrower
    private static float TableWidth(float minWidth) => MathF.Max(ImGui.GetContentRegionAvail().X, minWidth);

    private bool DrawPartyTable()
    {
        var resetPF = false;
        ImGui.BeginTable("party", 12, ImGuiTableFlags.Resizable, new(TableWidth(1425), 0));
        ImGui.TableSetupColumn("POV", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 25);
        ImGui.TableSetupColumn("Class", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 30);
        ImGui.TableSetupColumn("Assign", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 50);
        ImGui.TableSetupColumn("X", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Z", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Rot", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("HP", ImGuiTableColumnFlags.WidthFixed, 200);
        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthFixed, 150);
        ImGui.TableSetupColumn("Target", ImGuiTableColumnFlags.WidthFixed, 150);
        ImGui.TableSetupColumn("Cast", ImGuiTableColumnFlags.WidthFixed, 150);
        ImGui.TableSetupColumn("Statuses", ImGuiTableColumnFlags.WidthFixed, 150);
        ImGui.TableSetupColumn("Hints", ImGuiTableColumnFlags.WidthFixed, 250);
        ImGui.TableHeadersRow();
        foreach ((var slot, var player) in Player.WorldState.Party.WithSlot(true))
        {
            ImGui.PushID((int)player.InstanceID);
            ImGui.TableNextRow();

            var isPOV = _povSlot == slot;
            ImGui.TableNextColumn();
            if (ImGui.Checkbox("###POV", ref isPOV) && isPOV)
            {
                _povSlot = slot;
                Rmm.PlayerSlot = slot;
                resetPF = true;
            }

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(player.Class.ToString());
            ImGui.TableNextColumn();
            var cid = Player.WorldState.Party.Members[slot].ContentId;
            var currentRole = _roles[cid];

            // FIXME: doesn't touch ReplayAssignments, which overrides this setting, so this dropdown won't do anything for replays with recorded roles
            // but if we make Assignments take precedence over ReplayAssignments then manually changing roles for a specific player will silently "break" debugging those recorded replays since their roles are overwritten
            // TODO: needs some kind of temporary assignment UI indicator...or a cloned PartyRolesConfig should be registered to the player scope so it can be modified but not saved? but boss modules see the top-level one...
            if (UICombo.Enum("", ref currentRole))
                _roles.Assignments[cid] = currentRole;

            DrawCommonColumns(player);

            ImGui.TableNextColumn();
            if (Bmm.DrawnModule != null)
            {
                var hints = Bmm.DrawnModule.CalculateHintsForRaidMember(slot, player);
                foreach ((var hint, var risk) in hints)
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, risk ? 0xff00ffff : 0xff00ff00);
                    ImGui.TextUnformatted(hint);
                    ImGui.PopStyleColor();
                    ImGui.SameLine();
                }
            }

            ImGui.PopID();
        }
        ImGui.EndTable();
        return resetPF;
    }

    private void DrawEnemyTables()
    {
        if (Bmm.DrawnModule == null)
            return;

        DrawEnemyTable(Bmm.DrawnModule.PrimaryActor.OID, Bmm.DrawnModule.RelevantEnemies.GetValueOrDefault(Bmm.DrawnModule.PrimaryActor.OID) ?? [Bmm.DrawnModule.PrimaryActor]);
        foreach ((var oid, var list) in Bmm.DrawnModule.RelevantEnemies)
        {
            if (oid != Bmm.DrawnModule.PrimaryActor.OID)
            {
                DrawEnemyTable(oid, list);
            }
        }
    }

    private void DrawEnemyTable(uint oid, List<Actor> actors)
    {
        var moduleInfo = Bmm.DrawnModule != null ? BossModuleRegistry.FindByOID(Bmm.DrawnModule.PrimaryActor.OID) : null;
        var oidName = moduleInfo?.ObjectIDType?.GetEnumName(oid);
        if (!ImGui.CollapsingHeader($"Enemy {oid:X} {oidName ?? ""}") || actors.Count == 0)
            return;

        ImGui.BeginTable($"enemy_{oid}", 8, ImGuiTableFlags.Resizable, new(TableWidth(1100), 0));
        ImGui.TableSetupColumn("X", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Z", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Rot", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("HP", ImGuiTableColumnFlags.WidthFixed, 200);
        ImGui.TableSetupColumn("Name");
        ImGui.TableSetupColumn("Target");
        ImGui.TableSetupColumn("Cast");
        ImGui.TableSetupColumn("Statuses");
        ImGui.TableHeadersRow();
        foreach (var enemy in actors)
        {
            ImGui.PushID((int)enemy.InstanceID);
            ImGui.TableNextRow();
            DrawCommonColumns(enemy);
            ImGui.PopID();
        }
        ImGui.EndTable();
    }

    private void DrawAllActorsTable()
    {
        ImGui.BeginTable($"actors", 8, ImGuiTableFlags.Resizable, new(TableWidth(1100), 0));
        ImGui.TableSetupColumn("X", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Z", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Rot", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("HP", ImGuiTableColumnFlags.WidthFixed, 200);
        ImGui.TableSetupColumn("Name");
        ImGui.TableSetupColumn("Target");
        ImGui.TableSetupColumn("Cast");
        ImGui.TableSetupColumn("Statuses");
        ImGui.TableHeadersRow();
        foreach (var actor in Player.WorldState.Actors)
        {
            using var _ = ImRaii.PushId($"actor_{actor.InstanceID}");
            ImGui.TableNextRow();
            DrawCommonColumns(actor);
        }
        ImGui.EndTable();
    }

    private void DrawAI()
    {
        var player = Player.WorldState.Party[_povSlot];
        if (player == null)
            return;

        _pfVisu ??= new(Hints, Bmm.WorldState, player, _pfCushion);
        _pfVisu.Draw(_pfTree);

        var rebuild = false;
        rebuild |= ImGui.SliderFloat("Zone cushion", ref _pfCushion, 0, 5);
        rebuild |= UICombo.Enum("Ability positional", ref _pfPositional);
        if (rebuild)
            ResetPF();
    }

    //private string FlagTransitionString((bool active, float transIn) arg) => $"{(arg.active ? "end" : "start")} in {arg.transIn:f2}s";

    private void MoveTo(DateTime t)
    {
        if (t < Player.WorldState.CurrentTime)
        {
            var data = Player.Replay;
            _playerScope.Dispose();
            _playerScope = ReplayPlayer.CreateScope(data, _parentScope);
            Player.HandleReplayEvents = true;
            _modulePopout?.Dispose();
            _modulePopout = null;
            _debugModule?.Dispose();
            _debugModule = null;
        }
        Player.AdvanceTo(t, UpdateWorld);
        _curTime = t;
        ResetPF();
    }

    private void UpdateWorld()
    {
        Bmm.Update();
        Zmm.ActiveModule?.Update();

        _debugModule ??= new(new(
            Bmm.WorldState,
            new Actor(1, 0xFFFFFFFF, -1, 0, "", 0, ActorType.None, Class.None, 0, new()),
            (BossModuleRegistry.Info)Activator.CreateInstance(typeof(BossModuleRegistry.Info), BindingFlags.NonPublic | BindingFlags.Instance, null, [typeof(GenericDrawModule), typeof(GenericDrawModuleStates)], null)!
        ));
        _debugModule?.Update();
    }

    private void Rewind(float seconds)
    {
        _playSpeed = 0;
        MoveTo(_curTime.AddSeconds(-seconds));
    }

    private void AdvanceNextFrame()
    {
        _playSpeed = 0;
        var ts = Player.NextTimestamp();
        if (ts != default)
            MoveTo(ts);
    }

    private void RewindPrevFrame()
    {
        _playSpeed = 0;
        MoveTo(Player.PrevTimestamp());
    }

    private void ResetPF()
    {
        _pfVisu = null;
    }

    private void SplitLog()
    {
        if (Player.Replay.Ops.Count == 0)
            return;

        ReplayPlayer.WithPlayer(Player.Replay, _parentScope, splitPlayer =>
        {
            splitPlayer.WorldState.Frame.Timestamp = Player.Replay.Ops[0].Timestamp; // so that we get correct name etc.
            using (var relogger = new ReplayRecorder(splitPlayer.WorldState, ReplayLogFormat.BinaryCompressed, false, new FileInfo(Player.Replay.Path).Directory!, "Before", false))
                splitPlayer.AdvanceTo(_curTime, () => { });
            using (var relogger = new ReplayRecorder(splitPlayer.WorldState, ReplayLogFormat.BinaryCompressed, true, new FileInfo(Player.Replay.Path).Directory!, "After", false))
                splitPlayer.AdvanceTo(DateTime.MaxValue, () => { });
        });
    }

    private void IsolateEncounter()
    {
        if (Player.Replay.Ops.Count == 0)
            return;

        var enc = Player.Replay.Encounters.Find(e => e.Time.Start <= _curTime && e.Time.End >= _curTime);
        if (enc == null)
            return;

        var primaryActorName = enc.ParticipantsByOID.TryGetValue(enc.OID, out var primary) ? primary[0].NameAt(enc.Time.Start).name : null;

        ReplayPlayer.WithPlayer(Player.Replay, _parentScope, encPlayer =>
        {
            encPlayer.WorldState.Frame.Timestamp = Player.Replay.Ops[0].Timestamp;
            encPlayer.AdvanceTo(enc.Time.Start, () => { });
            using var relogger = new ReplayRecorder(encPlayer.WorldState, ReplayLogFormat.BinaryCompressed, true, new FileInfo(Player.Replay.Path).Directory!, $"Encounter_{Utils.StringToIdentifier(primaryActorName ?? "unknown")}", false);
            encPlayer.AdvanceTo(enc.Time.End, () => { });
        });
    }

    public override void OnClose()
    {
        base.OnClose();
        _modulePopout?.IsOpen = false;
        _modulePopout = null;
    }
}

class GenericDrawModuleStates : StateMachineBuilder
{
    public GenericDrawModuleStates(BossModule module) : base(module)
    {
        TrivialPhase().Raw.Update = () => false;
    }
}

class GenericDrawModule(ModuleInit init) : BossModule(init, init.World.Party.Player()?.Position ?? default, new ArenaBoundsSquare(30))
{
    protected override bool CheckPull() => true;

    protected override void UpdateModule()
    {
        Arena.Center = WorldState.Party.Player()?.Position ?? default;
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        foreach (var enemy in WorldState.Actors.Where(a => !a.IsAlly && a.IsTargetable))
            Arena.Actor(enemy, ArenaColor.Enemy);
    }
}
