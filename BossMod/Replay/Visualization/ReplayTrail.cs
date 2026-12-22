using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.ReplayVisualization;

// movement trail for the replay window: draws where an actor (or the whole party) walked over the last few seconds
class ReplayTrail(Replay replay, ReplayViewerConfig config)
{
    private const ulong TargetPov = 0;
    private const ulong TargetParty = ulong.MaxValue;
    private static readonly uint[] PartyColors = [0x00ff00, 0xffc040, 0x4080ff, 0xff40ff, 0x40ffff, 0xffff40, 0xa0a0ff, 0xffffff];

    private ulong _target = TargetPov;

    public void DrawControls(WorldState ws, int povSlot)
    {
        if (ImGui.Checkbox("Trail", ref config.ShowTrail))
            config.Modified.Fire();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Draw where the chosen actor walked over the last few seconds, older parts fainter, a dot per second.");
        if (!config.ShowTrail)
            return;

        ImGui.SameLine();
        ImGui.SetNextItemWidth(180);
        using (var combo = ImRaii.Combo("###trailtarget", TargetName(ws, povSlot, _target)))
        {
            if (combo)
            {
                Option(ws, povSlot, TargetPov);
                Option(ws, povSlot, TargetParty);
                ImGui.Separator();
                foreach (var (_, actor) in ws.Party.WithSlot(true, excludeAlliance: true))
                    Option(ws, povSlot, actor.InstanceID);
                ImGui.Separator();
                foreach (var actor in ws.Actors.Where(a => !a.IsAlly && a.IsTargetable).OrderBy(a => a.Name))
                    Option(ws, povSlot, actor.InstanceID);
            }
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(70);
        if (ImGui.DragFloat("seconds", ref config.TrailSeconds, 0.2f, 1, 120, "%.0f"))
            config.Modified.Fire();
    }

    public void DrawOverlay(MiniArena arena, WorldState ws, int povSlot, DateTime now)
    {
        if (!config.ShowTrail)
            return;
        switch (_target)
        {
            case TargetPov:
                if (ws.Party[povSlot] is { } pov)
                    DrawTrail(arena, pov.InstanceID, now, PartyColors[0]);
                break;
            case TargetParty:
                foreach (var (slot, actor) in ws.Party.WithSlot(true, excludeAlliance: true))
                    DrawTrail(arena, actor.InstanceID, now, PartyColors[slot % PartyColors.Length]);
                break;
            default:
                var actorColor = ws.Actors.Find(_target) is { IsAlly: false } ? 0x4040ffu : PartyColors[0];
                DrawTrail(arena, _target, now, actorColor);
                break;
        }
    }

    private void DrawTrail(MiniArena arena, ulong instanceID, DateTime now, uint rgb)
    {
        var participant = replay.FindParticipant(instanceID, now);
        if (participant == null)
            return;

        var seconds = config.TrailSeconds;
        var from = now.AddSeconds(-seconds);
        var history = participant.PosRotHistory;
        var start = Math.Max(history.LowerBound(from) - 1, 0); // include the sample before the window, so the trail reaches its edge
        var end = history.UpperBound(now);
        WPos? prev = null;
        var lastDot = -1;
        for (var i = start; i < end; ++i)
        {
            var t = history.Keys[i];
            var v = history.Values[i];
            var pos = new WPos(v.X, v.Z);
            var strength = Math.Clamp(1 - (float)(now - t).TotalSeconds / seconds, 0.15f, 1);
            var color = ((uint)(0xff * strength) << 24) | (rgb & 0xffffff);
            if (prev is { } p && p != pos)
            {
                arena.AddLine(p, pos, ((uint)(0x80 * strength) << 24), 4);
                arena.AddLine(p, pos, color, 2);
            }
            var second = (int)Math.Floor((t - from).TotalSeconds);
            if (second != lastDot && t >= from)
            {
                arena.AddCircleFilled(pos, 0.25f, color);
                lastDot = second;
            }
            prev = pos;
        }
    }

    private void Option(WorldState ws, int povSlot, ulong target)
    {
        if (ImGui.Selectable($"{TargetName(ws, povSlot, target)}###{target}", _target == target))
            _target = target;
    }

    private static string TargetName(WorldState ws, int povSlot, ulong target) => target switch
    {
        TargetPov => $"POV ({ws.Party[povSlot]?.Name ?? "none"})",
        TargetParty => "Whole party",
        _ => ws.Actors.Find(target) is { } actor ? $"{actor.Name} ({actor.InstanceID & 0xFFFF:X4})" : $"{target:X} (gone)"
    };
}
