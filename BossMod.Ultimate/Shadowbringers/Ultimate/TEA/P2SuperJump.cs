namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2SuperJump(BossModule module) : Components.GenericBaitAway(module, AID.SuperJumpAOE, centerAtTarget: true)
{
    private static readonly AOEShapeCircle _shape = new(10);
    private readonly DateTime _activation = module.WorldState.FutureTime(7.5f);
    protected static readonly WPos TakeJumpAt = new(118.5f, 100);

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
            hints.AddDestinationForced(TakeJumpAt, actor.Position, _activation);
        else
            hints.AddForbiddenZone(ShapeDistance.Circle(TakeJumpAt, 25.5f), _activation);
    }
}

class P3InceptionSuperJump(BossModule module) : P2SuperJump(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (assignment == Service.Config.Get<TEAConfig>().P3InceptionSuperjump)
            // bj spawn position is static, so far east is always correct bait spot
            hints.AddDestinationForced(TakeJumpAt, actor.Position);
    }
}

class P3WormholeSuperJump(BossModule module) : P2SuperJump(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
}
