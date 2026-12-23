using Autofac;
using BossMod.Autorotation;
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
    private DateTime _curTime; // note that is could fall between frames
    private DateTime _prevFrame;
    private float _playSpeed;
    private float _azimuth;
    private bool _azimuthOverride = true;
    private int _povSlot = PartyState.PlayerSlot;
    private readonly PartyRolesConfig _roles = Service.Config.Get<PartyRolesConfig>();
    private bool _showConfig;
    private bool _showDebug = true;
    private readonly EventList _events;
    private readonly ReplayAnalysis.AnalysisManager _analysis;
    private UIWindow? _modulePopout;
    private GenericDrawModule? _debugModule;
    private readonly EventSubscriptions _subscriptions;
    bool _drawPaused;

    private readonly UITree _pfTree = new();
    private AIHintsVisualizer? _pfVisu;
    private float _pfCushion;
    private Positional _pfPositional = Positional.Any;
    private bool _drawAllActors;

    private WPos? RulerA;
    private WPos? RulerB;
    private float RulerX = 1;
    private Shape RulerShape;

    enum Shape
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
        Player.AdvanceTo(_curTime, UpdateWorld);
        _events = new(data, MoveTo, _parentScope.Resolve<RotationDatabase>().Plans, this);
        _analysis = new([data]);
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

        var resetPF = false;

        DrawControlRow();
        DrawTimelineRow();
        ImGui.TextUnformatted($"Num loaded modules: {Bmm.LoadedModules.Count}, num active modules: {Bmm.LoadedModules.Count(m => m.StateMachine.ActiveState != null)}, active module: {Bmm.DrawnModule?.GetType()}, zone module: {Zmm.ActiveModule?.GetType()}");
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
        if (!_azimuthOverride)
            _azimuth = Bmm.WorldState.Client.CameraAzimuth.Deg;
        ImGui.SetNextItemWidth(150);
        ImGui.DragFloat("Camera azimuth", ref _azimuth, 1, -180, 180);
        ImGui.SameLine();
        ImGui.Checkbox("Override", ref _azimuthOverride);
        HintsBuilder.Update(Hints, _povSlot, false);
        Rmm.PlayerSlot = _povSlot;
        Rmm.Update(0, false, false);

        var pov = Bmm.WorldState.Party[_povSlot];

        DrawActiveModule(Bmm.DrawnModule ?? _debugModule, pov);

        if (ImGui.CollapsingHeader("Plan execution"))
        {
            resetPF |= UIRotationWindow.DrawRotationSelector(Rmm);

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
        }

        resetPF |= DrawPartyTable();
        DrawEnemyTables();
        DrawAllActorsTable();
        DrawAI();

        if (ImGui.CollapsingHeader($"Events (version: {Player.Replay.GameVersion})"))
            _events.Draw();
        if (ImGui.CollapsingHeader("Analysis"))
            _analysis.Draw();

        if (resetPF)
            ResetPF();
    }

    private bool DrawGauge(bool inline)
    {
        if (_showDebug && _povSlot == 0 && Bmm.WorldState.Party[0] is { } player)
        {
            var cursor = ImGui.GetCursorPos();
            if (inline)
                ImGui.SameLine();
            Service.GaugeVisualizer.Draw(player, Bmm.WorldState.Client);
            if (inline)
                ImGui.SetCursorPos(cursor);
            return true;
        }

        return false;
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
        ImGui.Checkbox("Show config", ref _showConfig);
        ImGui.SameLine();
        ImGui.Checkbox("Show debug", ref _showDebug);
        ImGui.SameLine();
        if (ImGui.Button("Split"))
            SplitLog();
        ImGui.SameLine();
        if (ImGui.Button("Split (encounter)"))
            IsolateEncounter();

        if (_showConfig)
            _playerScope.Resolve<ConfigUI>().Draw();
    }

    private void DrawTimelineRow()
    {
        var dl = ImGui.GetWindowDrawList();
        var cursor = ImGui.GetCursorScreenPos();
        var w = ImGui.GetWindowWidth() - 2 * ImGui.GetCursorPosX() - 15;
        cursor.Y += 4;
        dl.AddLine(cursor, cursor + new Vector2(w, 0), 0xff00ffff);

        var curp = cursor + new Vector2(w * (float)((_curTime - _first) / (_last - _first)), 0);
        dl.AddTriangleFilled(curp, curp + new Vector2(3, 5), curp + new Vector2(-3, 5), 0xff00ffff);
        foreach (var e in Player.Replay.Encounters)
        {
            var label = BossModuleRegistry.FindByOID(e.OID)?.ModuleType?.Name?.ToString() ?? "<unknown>";

            DrawCheckpoint(e.Time.Start, 0xff00ff00, cursor, w, $"{label} start");
            DrawCheckpoint(e.Time.End, 0xff0000ff, cursor, w, $"{label} end");
        }
        foreach (var m in Player.Replay.UserMarkers)
        {
            DrawCheckpoint(m.Key, 0xffff0000, cursor, w, $"User marker: {m.Value}");
        }
        if (ImGui.IsWindowFocused() && (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)))
        {
            var pos = ImGui.GetMousePos();
            if (Math.Abs(pos.Y - cursor.Y) <= 3 && pos.X >= cursor.X && pos.X <= cursor.X + w)
            {
                var t = _first + (pos.X - cursor.X) / w * (_last - _first);
                var margin = (_last - _first).TotalSeconds * 3 / w;
                var enc = Player.Replay.Encounters.Find(e => Math.Abs((t - e.Time.Start).TotalSeconds) <= margin);
                MoveTo(enc?.Time.Start ?? t);
            }
        }
        ImGui.Dummy(new(w, 8));
    }

    private void DrawCheckpoint(DateTime timestamp, uint color, Vector2 cursor, float w, string label)
    {
        var off = (float)((timestamp - _first) / (_last - _first));
        var center = cursor + new Vector2(w * off, 0);
        ImGui.GetWindowDrawList().AddCircleFilled(center, 3, color);
        var mp = ImGui.GetMousePos();
        if ((mp - center).Length() < 10)
            ImGui.SetTooltip(label);
    }

    private void DrawActiveModule(BossModule? module, Actor? pov)
    {
        if (module == null)
            return;

        var cursor = ImGui.GetMousePos();

        ImGui.Checkbox("Draw all actors", ref _drawAllActors);

        ImGui.Text($"{module.WorldState.Network.LastRTT * 1000:f1}ms {1 / module.WorldState.Frame.DurationRaw:f1}fps");

        if (module.WorldState.Client.CountdownRemaining != null)
        {
            ImGui.SameLine();
            ImGui.Text($"Countdown: {module.WorldState.Client.CountdownRemaining.Value:f3}");
        }

        var drawTimerPre = DateTime.Now;
        module.Draw(_azimuthOverride ? _azimuth.Degrees() : module.WorldState.Client.CameraAzimuth, _povSlot, true, true, Hints);
        var drawTimerPost = DateTime.Now;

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

        DrawGauge(true);

        DrawAllActors(module);
        DrawRuler(module);

        var compList = string.Join(", ", module.Components.Select(c => c.GetType().Name));
        var povOffsetString = "";
        if (pov != null)
        {
            var povOffset = pov.Position - module.Center;
            povOffsetString = $"{povOffset} [R={povOffset.Length():f3}, dir={Angle.FromDirection(povOffset)}]";
        }

        ImGui.TextUnformatted($"Current state: {module.StateMachine.ActiveState?.ID:X}, Time since pull: {module.StateMachine.TimeSinceActivation:f3}, Draw time: {(drawTimerPost - drawTimerPre).TotalMilliseconds:f3}ms, Components: {compList}, Player offset: {povOffsetString}, Draw cache: {module.Arena.DrawCacheStats()}");
    }

    private void DrawAllActors(BossModule module)
    {
        if (!_drawAllActors)
            return;

        var cursor = ImGui.GetMousePos();

        foreach (var actor in module.WorldState.Actors)
        {
            module.Arena.ActorInsideBounds(actor.Position, actor.Rotation, ArenaColor.Object);
            var s = module.Arena.WorldPositionToScreenPosition(actor.Position);
            if ((s - cursor).LengthSquared() < 100)
            {
                ImGui.SetNextWindowPos(s);
                ImGui.Begin($"##actor_{actor.InstanceID}", flags: ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.Tooltip);
                ImGui.Text(actor.ToString());
                ImGui.End();
            }
        }
    }

    private void DrawRuler(BossModule module)
    {
        UICombo.Enum("Ruler", ref RulerShape);

        if (RulerShape == Shape.None)
            return;

        var cursor = ImGui.GetMousePos();

        if (RulerA is { } rulerA)
        {
            if (RulerB is { } rulerB)
            {
                switch (RulerShape)
                {
                    case Shape.Line:
                        module.Arena.AddCircle(rulerA, 0.5f, 0xFFFF00FF);
                        module.Arena.AddCircle(rulerB, 0.5f, 0xFFFF00FF);
                        module.Arena.AddLine(rulerA, rulerB, 0xFFFF00FF);
                        break;
                    case Shape.Circle:
                        var radius = (rulerB - rulerA).Length();
                        module.Arena.AddCircle(rulerA, radius, 0xFFFF00FF);
                        break;
                    case Shape.Rect:
                        module.Arena.AddRect(rulerA, (rulerB - rulerA).Normalized(), (rulerA - rulerB).Length(), 0, RulerX, 0xFFFF00FF);
                        break;
                    case Shape.Cone:
                        module.Arena.AddCone(rulerA, (rulerB - rulerA).Length(), (rulerB - rulerA).ToAngle(), RulerX.Degrees(), 0xFFFF00FF);
                        break;
                }
            }
            else
            {
                var mousePos = module.Arena.ScreenPositionToWorldPosition(cursor);
                module.Arena.AddLine(rulerA, mousePos, 0xFFFF00FF);

                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                {
                    RulerB = module.Arena.ScreenPositionToWorldPosition(cursor);
                    Snap(module, ref RulerB);
                }
            }
        }
        else if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            RulerA = module.Arena.ScreenPositionToWorldPosition(cursor);
            if (!module.Arena.InBounds(RulerA.Value))
                RulerA = null;
            Snap(module, ref RulerA);
        }

        if (RulerA is { } ra && RulerB is { } rb)
        {
            var dir = rb - ra;
            var len = dir.Length();
            var deg = dir.ToAngle().Deg;
            if (ImGui.Button("Clear ruler"))
            {
                RulerA = RulerB = null;
                return;
            }

            ImGui.SameLine();
            ImGui.TextUnformatted($"{ra} <-> {rb} ({len} units; {deg} degrees)");

            ImGui.SetNextItemWidth(150 * ImGuiHelpers.GlobalScale);
            if (ImGui.SliderFloat("Length", ref len, 0, 100))
                RulerB = RulerA + dir.Normalized() * len;
            ImGui.SameLine();
            ImGui.SetNextItemWidth(150 * ImGuiHelpers.GlobalScale);
            if (ImGui.SliderFloat("Angle", ref deg, -180, 180))
                RulerB = RulerA + new WDir(0, len).Rotate(deg.Degrees());
            /*
            var x = ra.X;
            if (ImGui.SliderFloat("X", ref x, -1000, 1000))
            {
                var wd = new WDir(x - ra.X, 0);
                RulerA += wd;
                RulerB += wd;
            }
            var z = ra.Z;
            if (ImGui.SliderFloat("Z", ref z, -1000, 1000))
            {
                var wd = new WDir(0, z - ra.Z);
                RulerA += wd;
                RulerB += wd;
            }
            */
        }
    }

    void Snap(BossModule module, ref WPos? p)
    {
        if (p == null)
            return;

        if (ImGui.GetIO().KeyShift)
            return;

        if (module.WorldState.Actors.Where(a => _drawAllActors || a.IsTargetable).Closest(p.Value) is { } snapped)
            p = snapped.Position;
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

    private bool DrawPartyTable()
    {
        if (!ImGui.CollapsingHeader("Party"))
            return false;

        var resetPF = false;
        ImGui.BeginTable("party", 12, ImGuiTableFlags.Resizable);
        ImGui.TableSetupColumn("POV", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 25);
        ImGui.TableSetupColumn("Class", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 30);
        ImGui.TableSetupColumn("Assign", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 50);
        ImGui.TableSetupColumn("X", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Z", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("Rot", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoResize, 90);
        ImGui.TableSetupColumn("HP", ImGuiTableColumnFlags.WidthFixed, 200);
        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthFixed, 100);
        ImGui.TableSetupColumn("Target", ImGuiTableColumnFlags.WidthFixed, 100);
        ImGui.TableSetupColumn("Cast", ImGuiTableColumnFlags.WidthFixed, 100);
        ImGui.TableSetupColumn("Statuses", ImGuiTableColumnFlags.WidthFixed, 100);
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

        ImGui.BeginTable($"enemy_{oid}", 8, ImGuiTableFlags.Resizable);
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
        if (!ImGui.CollapsingHeader("All actors"))
            return;

        ImGui.BeginTable($"actors", 8, ImGuiTableFlags.Resizable);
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
        if (!ImGui.CollapsingHeader("AI hints"))
            return;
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
