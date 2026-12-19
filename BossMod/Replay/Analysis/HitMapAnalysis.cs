using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.ReplayAnalysis;

// top-down map of every player around an action's origin, over all instances: hit in red, missed in green
// the AOE's real shape shows up as the boundary between the two
class HitMapAnalysis
{
    public enum Origin
    {
        [PropertyDisplay("Caster")]
        Caster,
        [PropertyDisplay("Target spot")]
        TargetSpot,
    }

    public enum Facing
    {
        [PropertyDisplay("Caster facing")]
        CasterFacing,
        [PropertyDisplay("Action rotation")]
        ActionRotation,
        [PropertyDisplay("Toward the target spot")]
        TowardTarget,
        [PropertyDisplay("World (north up)")]
        World,
    }

    private readonly record struct Point(AbilityInfo.Instance Inst, Replay.Participant Target, WPos Pos, bool Hit);
    private readonly record struct Cast(AbilityInfo.Instance Inst, WPos Source, Angle SourceRot, WPos TargetSpot, Angle ActionRot, List<Point> Points);

    private readonly List<Cast> _casts = [];
    private Origin _origin = Origin.Caster;
    private Facing _facing = Facing.CasterFacing;
    private bool _autoRadius = true;
    private float _radius = 30;

    public HitMapAnalysis(List<AbilityInfo.Instance> infos)
    {
        foreach (var i in infos)
        {
            // same origin rules as the cone analysis: the cast bar's location and rotation when there was one
            var cast = i.Action.Source.Casts.LastOrDefault(c => c.ID == i.Action.ID && c.Time.Start < i.Action.Timestamp);
            var sourcePosRot = cast == null ? i.Action.Source.PosRotAt(i.Action.Timestamp) : new Vector4(cast.Location, cast.Rotation.Rad);
            var source = new WPos(sourcePosRot.XZ());
            var spot = new WPos((cast?.Location ?? i.Action.TargetPos).XZ());
            if (spot == source && i.Action.MainTarget is { } mt && mt != i.Action.Source)
                spot = new(mt.PosRotAt(i.Action.Timestamp).XZ());

            List<Point> points = [];
            foreach (var p in i.Replay.Participants.Where(p => p.Type is ActorType.Player or ActorType.Chocobo or ActorType.DutySupport && p.ExistsInWorldAt(i.Action.Timestamp) && !p.DeadAt(i.Action.Timestamp)))
                points.Add(new(i, p, new(p.PosRotAt(i.Action.Timestamp).XZ()), i.Action.Targets.Any(t => t.Target.InstanceID == p.InstanceID)));
            _casts.Add(new(i, source, sourcePosRot.W.Radians(), spot, i.Action.Rotation, points));
        }
    }

    public void Draw()
    {
        using (ImRaii.ItemWidth(200 * ImGuiHelpers.GlobalScale))
        {
            UICombo.Enum("Center", ref _origin);
            ImGui.SameLine();
            UICombo.Enum("Up is", ref _facing);
            ImGui.Checkbox("Auto zoom", ref _autoRadius);
            if (!_autoRadius)
            {
                ImGui.SameLine();
                ImGui.SliderFloat("Radius (y)", ref _radius, 2, 80, "%.0f");
            }
        }

        // local coordinates: x = to the right of 'up', y = along 'up'
        List<(Point P, Vector2 Local)> pts = [];
        foreach (var c in _casts)
        {
            var origin = _origin == Origin.Caster ? c.Source : c.TargetSpot;
            var up = _facing switch
            {
                Facing.CasterFacing => c.SourceRot.ToDirection(),
                Facing.ActionRotation => c.ActionRot.ToDirection(),
                Facing.TowardTarget => c.TargetSpot != c.Source ? (c.TargetSpot - c.Source).Normalized() : c.SourceRot.ToDirection(),
                _ => new WDir(0, -1),
            };
            var right = -up.OrthoL();
            foreach (var p in c.Points)
            {
                var off = p.Pos - origin;
                pts.Add((p, new(off.Dot(right), off.Dot(up))));
            }
        }

        var hits = pts.Where(p => p.P.Hit).ToList();
        var misses = pts.Where(p => !p.P.Hit).ToList();
        var farthestHit = hits.Count > 0 ? hits.Max(p => p.Local.Length()) : 0;
        var nearestMiss = misses.Count > 0 ? misses.Min(p => p.Local.Length()) : float.NaN;
        ImGui.TextUnformatted($"{_casts.Count} casts, {hits.Count} hits, {misses.Count} misses; farthest hit {farthestHit:f1}y, nearest miss {(float.IsNaN(nearestMiss) ? "none" : $"{nearestMiss:f1}y")}");

        var radius = _autoRadius ? Math.Clamp(MathF.Ceiling(farthestHit * 1.25f / 5) * 5, 5, 80) : _radius;
        var size = 420 * ImGuiHelpers.GlobalScale;
        var scale = size * 0.5f / radius;
        var origin2 = ImGui.GetCursorScreenPos();
        var center = origin2 + new Vector2(size * 0.5f);
        Vector2 S(Vector2 local) => center + new Vector2(local.X, -local.Y) * scale;

        ImGui.Dummy(new(size));
        var dl = ImGui.GetWindowDrawList();
        using var clip = ImRaii.PushClipRect(origin2, origin2 + new Vector2(size), true);
        dl.AddRectFilled(origin2, origin2 + new Vector2(size), 0xff202020);

        // distance rings
        var step = radius <= 10 ? 1 : radius <= 25 ? 5 : 10;
        for (var r = step; r <= radius; r += step)
        {
            dl.AddCircle(center, r * scale, 0x40ffffff, 64);
            dl.AddText(center + new Vector2(2, -r * scale), 0x80ffffff, $"{r}");
        }
        dl.AddLine(new(origin2.X, center.Y), new(origin2.X + size, center.Y), 0x30ffffff);
        dl.AddLine(new(center.X, origin2.Y), new(center.X, origin2.Y + size), 0x30ffffff);

        // misses under hits, so a stray miss inside the shape still shows
        foreach (var (_, l) in misses)
            dl.AddCircleFilled(S(l), 2.5f, 0xa040ff40);
        foreach (var (_, l) in hits)
            dl.AddCircleFilled(S(l), 2.5f, 0xc03030ff);

        // origin marker: an arrow for 'up' unless the map is world aligned
        if (_facing == Facing.World)
            dl.AddCircleFilled(center, 4, 0xff00ffff);
        else
            dl.AddTriangleFilled(center + new Vector2(0, -8), center + new Vector2(-5, 5), center + new Vector2(5, 5), 0xff00ffff);

        if (ImGui.IsItemHovered())
        {
            var mouse = ImGui.GetMousePos();
            var near = pts.Where(p => (S(p.Local) - mouse).LengthSquared() < 25).Take(5).ToList();
            if (near.Count > 0)
                ImGui.SetTooltip(string.Join("\n", near.Select(p => $"{(p.P.Hit ? "hit" : "miss")} {p.P.Target.NameAt(p.P.Inst.Action.Timestamp).name}, {p.Local.Length():f1}y, {p.P.Inst.TimestampString()}")));
            else
            {
                var l = (mouse - center) / scale;
                ImGui.SetTooltip($"{l.Length():f1}y, {MathF.Atan2(l.X, -l.Y) * 180 / MathF.PI:f0} deg from up");
            }
        }
    }
}
