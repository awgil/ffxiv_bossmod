namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2SuperJump(BossModule module) : Components.GenericBaitAway(module, AID.SuperJumpAOE, centerAtTarget: true)
{
    private static readonly AOEShapeCircle _shape = new(10);
    private readonly DateTime _activation = module.WorldState.FutureTime(7.5f);

    public override void Update()
    {
        CurrentBaits.Clear();
        var source = ((TEA)Module).BruteJustice();
        var target = source != null ? Raid.WithoutSlot().Farthest(source.Position) : null;
        if (source != null && target != null)
            CurrentBaits.Add(new(source, target, _shape));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (assignment == PartyRolesConfig.Assignment.R1)
            hints.AddDestinationForced(new(118, 100), actor.Position, _activation);
        else
            hints.AddForbiddenZone(ShapeDistance.Circle(new(118, 100), 25.5f), _activation);
    }
}
