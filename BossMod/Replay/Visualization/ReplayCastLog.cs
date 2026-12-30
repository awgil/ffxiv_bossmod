using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.ReplayVisualization;

// cast log for the replay window: pick an action, list every cast of it, and draw recent casts on the arena with a chosen shape
// replaces adding a DebugCasts component to a module and rebuilding
class ReplayCastLog(Replay replay, ReplayViewerConfig config, Action<DateTime> moveTo)
{
    public enum ShapeKind
    {
        [PropertyDisplay("No shape (dot)")]
        None,
        Circle,
        Cone,
        Rect,
        Donut,
    }

    public enum OriginKind
    {
        [PropertyDisplay("Auto (ground target, else caster)")]
        Auto,
        Caster,
        [PropertyDisplay("Target location")]
        Target,
    }

    private ActionID _action;
    private bool _thisPullOnly = true;
    private bool _enemiesOnly = true;
    private string _filter = "";
    private ShapeKind _shape;
    private OriginKind _origin;
    private float _radius = 5;
    private float _innerRadius = 3;
    private float _halfAngle = 45;
    private float _length = 20;
    private float _halfWidth = 2;
    private float _showFor = 10;
    private int _hovered = -1;

    private (Replay.Encounter? Encounter, bool Enemies) _actionsKey = (null, false);
    private List<(ActionID ID, string Name, int Count)> _actions = [];
    private (Replay.Encounter? Encounter, bool Enemies, ActionID Action) _castsKey = (null, false, default);
    private List<Replay.Action> _casts = [];

    public void Draw(DateTime now)
    {
        var enc = _thisPullOnly ? EncounterAt(now) : null;
        RefreshActions(enc);
        RefreshCasts(enc);

        DrawActionPicker(enc, now);
        ImGui.SameLine();
        ImGui.Checkbox("This pull only", ref _thisPullOnly);
        ImGui.SameLine();
        ImGui.Checkbox("Enemies only", ref _enemiesOnly);

        ImGui.SetNextItemWidth(160);
        UICombo.Enum("Shape", ref _shape);
        switch (_shape)
        {
            case ShapeKind.Circle:
                DragParam("Radius", ref _radius, 0.5f, 100);
                break;
            case ShapeKind.Cone:
                DragParam("Radius", ref _radius, 0.5f, 100);
                DragParam("Half angle", ref _halfAngle, 1, 180);
                break;
            case ShapeKind.Rect:
                DragParam("Length", ref _length, 0.5f, 100);
                DragParam("Half width", ref _halfWidth, 0.5f, 50);
                break;
            case ShapeKind.Donut:
                DragParam("Inner", ref _innerRadius, 0, 100);
                DragParam("Outer", ref _radius, 0.5f, 100);
                break;
        }
        ImGui.SetNextItemWidth(220);
        UICombo.Enum("Origin", ref _origin);
        DragParam("Show for (s)", ref _showFor, 0.5f, 120);

        DrawTable(enc, now);
    }

    // draws casts that happened in the last few seconds, older ones fainter
    public void DrawOverlay(MiniArena arena, DateTime now)
    {
        if (_casts.Count == 0)
            return;
        var shape = BuildShape();
        for (var i = 0; i < _casts.Count; ++i)
        {
            var a = _casts[i];
            var age = (float)(now - a.Timestamp).TotalSeconds;
            var highlighted = i == _hovered;
            if (!highlighted && (age < 0 || age > _showFor))
                continue;

            var strength = highlighted ? 1 : 1 - age / _showFor;
            var fill = ((uint)(0x60 * strength) << 24) | 0x0080ff;
            var outline = ((uint)(0x40 + 0xbf * strength) << 24) | 0x0080ff;
            var origin = Origin(a);
            if (shape != null)
            {
                shape.Draw(arena, origin, a.Rotation, fill);
                shape.Outline(arena, origin, a.Rotation, outline);
            }
            else
            {
                arena.AddCircleFilled(origin, 0.5f, outline);
            }
        }
    }

    private void DrawActionPicker(Replay.Encounter? enc, DateTime now)
    {
        var preview = _actions.FirstOrDefault(a => a.ID == _action).Name ?? "Pick an action...";
        ImGui.SetNextItemWidth(320);
        using var combo = ImRaii.Combo("Action", preview, ImGuiComboFlags.HeightLarge);
        if (!combo)
            return;

        if (ImGui.Checkbox("Highlight actions active now", ref config.HighlightActiveActions))
            config.Modified.Fire();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("White: being cast now, or cast within the last 'Show for' seconds. Grey: the rest.");
        if (ImGui.IsWindowAppearing())
            ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("###filter", "filter by name or id", ref _filter, 64);

        var active = config.HighlightActiveActions ? ActiveActions(enc, now) : null;
        foreach (var (id, name, count) in _actions)
        {
            if (_filter.Length > 0 && !name.Contains(_filter, StringComparison.OrdinalIgnoreCase))
                continue;
            using var color = ImRaii.PushColor(ImGuiCol.Text, 0xff808080, active != null && !active.Contains(id));
            if (ImGui.Selectable($"{name} x{count}###{id.Raw}", id == _action))
                _action = id;
        }
    }

    private void DrawTable(Replay.Encounter? enc, DateTime now)
    {
        _hovered = -1;
        if (_action == default)
        {
            ImGui.TextUnformatted("Pick an action to list its casts.");
            return;
        }
        ImGui.TextUnformatted($"{_casts.Count} casts. Click a row to jump there, hover to highlight it on the arena.");

        using var table = ImRaii.Table("casts", 5, ImGuiTableFlags.Resizable | ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV);
        if (!table)
            return;
        ImGui.TableSetupColumn("Time", ImGuiTableColumnFlags.WidthFixed, 90);
        ImGui.TableSetupColumn("Caster", ImGuiTableColumnFlags.WidthFixed, 200);
        ImGui.TableSetupColumn("Origin", ImGuiTableColumnFlags.WidthFixed, 140);
        ImGui.TableSetupColumn("Rot", ImGuiTableColumnFlags.WidthFixed, 60);
        ImGui.TableSetupColumn("Targets hit");
        ImGui.TableHeadersRow();

        for (var i = 0; i < _casts.Count; ++i)
        {
            var a = _casts[i];
            var future = a.Timestamp > now;
            using var color = ImRaii.PushColor(ImGuiCol.Text, 0xff808080, future);
            ImGui.TableNextRow();

            ImGui.TableNextColumn();
            var time = enc != null ? $"{(a.Timestamp - enc.Time.Start).TotalSeconds:f1}" : $"{a.Timestamp:HH:mm:ss.f}";
            if (ImGui.Selectable($"{time}###cast{i}", false, ImGuiSelectableFlags.SpanAllColumns))
                moveTo(a.Timestamp);
            if (ImGui.IsItemHovered())
                _hovered = i;

            ImGui.TableNextColumn();
            ImGui.TextUnformatted(ReplayUtils.ParticipantString(a.Source, a.Timestamp));
            ImGui.TableNextColumn();
            var origin = Origin(a);
            ImGui.TextUnformatted($"({origin.X:f1}, {origin.Z:f1})");
            ImGui.TableNextColumn();
            ImGui.TextUnformatted($"{a.Rotation.Deg:f0}");
            ImGui.TableNextColumn();
            var hit = a.Targets.Where(t => t.Target.Type == ActorType.Player).Select(t => t.Target.NameAt(a.Timestamp).name ?? "?").ToList();
            ImGui.TextUnformatted(hit.Count > 0 ? $"{hit.Count}: {string.Join(", ", hit)}" : a.Targets.Count > 0 ? $"{a.Targets.Count} non-players" : "-");
        }
    }

    // actions with a cast bar running at this time, or a cast event within the last 'show for' seconds
    private HashSet<ActionID> ActiveActions(Replay.Encounter? enc, DateTime now)
    {
        var from = now.AddSeconds(-_showFor);
        var res = ActionsInScope(enc).Where(a => a.Timestamp >= from && a.Timestamp <= now).Select(a => a.ID).ToHashSet();
        var participants = enc != null ? enc.ParticipantsByOID.Values.SelectMany(l => l) : replay.Participants;
        foreach (var p in participants)
        {
            if (_enemiesOnly && (p.Type == ActorType.Player || p.WasAlly))
                continue;
            foreach (var c in p.Casts)
                if (c.Time.Contains(now))
                    res.Add(c.ID);
        }
        return res;
    }

    private static void DragParam(string label, ref float value, float min, float max)
    {
        ImGui.SameLine();
        ImGui.SetNextItemWidth(70);
        ImGui.DragFloat(label, ref value, 0.1f, min, max, "%.1f");
    }

    private AOEShape? BuildShape() => _shape switch
    {
        ShapeKind.Circle => new AOEShapeCircle(_radius),
        ShapeKind.Cone => new AOEShapeCone(_radius, _halfAngle.Degrees()),
        ShapeKind.Rect => new AOEShapeRect(_length, _halfWidth),
        ShapeKind.Donut => new AOEShapeDonut(_innerRadius, _radius),
        _ => null
    };

    private WPos Origin(Replay.Action a)
    {
        var caster = a.Source.PosRotAt(a.Timestamp);
        var casterPos = new WPos(caster.X, caster.Z);
        var targetPos = new WPos(a.TargetPos.X, a.TargetPos.Z);
        return _origin switch
        {
            OriginKind.Caster => casterPos,
            OriginKind.Target => targetPos,
            _ => a.MainTarget == null && a.TargetPos != default ? targetPos : casterPos
        };
    }

    private Replay.Encounter? EncounterAt(DateTime t) => replay.Encounters.Find(e => e.Time.Contains(t));

    private IEnumerable<Replay.Action> ActionsInScope(Replay.Encounter? enc)
    {
        var actions = enc != null ? replay.EncounterActions(enc) : replay.Actions;
        return _enemiesOnly ? actions.Where(a => a.Source.Type != ActorType.Player && !a.Source.WasAlly) : actions;
    }

    private void RefreshActions(Replay.Encounter? enc)
    {
        if (_actionsKey == (enc, _enemiesOnly))
            return;
        _actionsKey = (enc, _enemiesOnly);
        var aidType = enc != null ? BossModuleRegistry.FindByOID(enc.OID)?.ActionIDType : null;
        _actions = [.. ActionsInScope(enc)
            .GroupBy(a => a.ID)
            .Select(g => (g.Key, ActionName(g.Key, aidType), g.Count()))
            .OrderBy(a => a.Item2)];
    }

    private void RefreshCasts(Replay.Encounter? enc)
    {
        if (_castsKey == (enc, _enemiesOnly, _action))
            return;
        _castsKey = (enc, _enemiesOnly, _action);
        _casts = _action == default ? [] : [.. ActionsInScope(enc).Where(a => a.ID == _action)];
    }

    private static string ActionName(ActionID id, Type? aidType)
    {
        var enumName = aidType?.GetEnumName(id.ID);
        return enumName != null ? $"{enumName} ({id.ID})" : id.ToString();
    }
}
