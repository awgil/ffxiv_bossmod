namespace BossMod.RealmReborn.Dungeon.D22BrayfloxHard;

class Snipers(BossModule module, uint oid) : Components.Adds(module, oid, 2)
{
    private readonly Dictionary<ulong, Actor> _targets = [];

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == 84 && WorldState.Actors.Find(tether.Target) is { } t)
            _targets[source.InstanceID] = t;
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == 84)
            _targets.Remove(source.InstanceID);
    }

    private IEnumerable<(Actor sniper, Actor target)> Tethers()
    {
        foreach (var s in ActiveActors)
            if (_targets.TryGetValue(s.InstanceID, out var t))
                yield return (s, t);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        var tethers = Tethers().ToList();
        if (tethers.Count == 0)
            return;
        (Actor sniper, Actor target)? grab = actor.Role == Role.Tank
            ? tethers.Where(t => t.target.Role != Role.Tank).Select(t => ((Actor sniper, Actor target)?)t).MinBy(t => (actor.Position - GrabEnd(t!.Value.sniper, t.Value.target)).LengthSq())
            : null;
        foreach (var (s, t) in tethers)
            if (t != actor && grab?.sniper != s)
                hints.AddForbiddenZone(ShapeDistance.Rect(s.Position, t.Position, 1.5f), WorldState.FutureTime(2));
        if (grab is var (gs, gt))
            hints.AddForbiddenZone(ShapeDistance.InvertedRect(gs.Position, GrabEnd(gs, gt), 1), WorldState.FutureTime(1));
    }

    private static WPos GrabEnd(Actor sniper, Actor holder)
    {
        var dir = holder.Position - sniper.Position;
        var len = dir.Length();
        return sniper.Position + dir * (MathF.Max(len - 3, 1) / MathF.Max(len, 0.001f));
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Role == Role.Tank && Tethers().Any(e => e.target.Role != Role.Tank))
            hints.Add("Take the Sniper's tether (walk through it) or kill the Sniper", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var (s, t) in Tethers())
            Arena.AddLine(s.Position, t.Position, t == pc ? ArenaColor.Danger : ArenaColor.Safe);
    }
}
