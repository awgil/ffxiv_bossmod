namespace BossMod.Shadowbringers.Ultimate.TEA;

class ApocalypticRay(BossModule module) : Components.GenericAOEs(module)
{
    public WPos? PredictedSource { get; private set; }
    public DateTime Activation { get; private set; }
    protected Actor? CurrentTarget;

    (WPos, Angle)? ActiveSource;

    public bool IsActive => ActiveSource.HasValue;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (ActiveSource is { } asrc)
            yield return new(new AOEShapeCone(25.5f, 45.Degrees()), asrc.Item1, asrc.Item2, Activation);

        if (PredictedSource is { } src && CurrentTarget is { } target)
            yield return new(new AOEShapeCone(25.5f, 45.Degrees()), src, (target.Position - src).ToAngle(), Activation);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.SuperJumpAOE)
        {
            PredictedSource = spell.TargetXZ;
            Activation = WorldState.FutureTime(3);
        }

        if ((AID)spell.Action.ID == AID.ApocalypticRayAOE)
        {
            NumCasts++;
            PredictedSource = null;
            CurrentTarget = null;
            ActiveSource = (caster.Position, spell.Rotation);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        // if (PredictedSource is { } src)
        //     hints.AddForbiddenZone(ShapeDistance.Circle(src, 0.5f), Activation);

        if (PredictedSource.HasValue || ActiveSource.HasValue)
            hints.FindEnemy(((TEA)Module).BruteJustice())?.CanMove = false;
    }

    public override void Update()
    {
        CurrentTarget = null;
        if (PredictedSource is { } src)
            CurrentTarget = Raid.WithoutSlot().Farthest(src);
    }
}

class P2ApocalypticRay(BossModule module) : ApocalypticRay(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        // FIXME: rasterization error kills R1 at random
        if (PredictedSource is { } src)
            hints.AddForbiddenZone(ShapeDistance.Circle(src, 1), Activation);
    }
}

class P3ApocalypticRay(BossModule module) : ApocalypticRay(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (CurrentTarget == actor && PredictedSource is { } src)
        {
            var opposite = (Module.Center - src).Normalized() * 19 + Module.Center;
            hints.AddDestinationForced(opposite, actor.Position, Activation);
        }
    }
}
