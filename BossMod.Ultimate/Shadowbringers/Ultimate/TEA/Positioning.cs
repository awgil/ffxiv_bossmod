namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1BossPositioning(BossModule module) : BossComponent(module)
{
    public (WPos? Position, Angle? Angle) DesiredLiquid = (module.Arena.Center, 180.Degrees());
    public (WPos? Position, Angle? Angle) DesiredHand;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var module = (TEA)Module;

        if (hints.FindEnemy(module.BossP1()) is { } ll)
        {
            ll.DesiredPosition = DesiredLiquid.Position;
            ll.DesiredRotation = DesiredLiquid.Angle;
        }

        if (hints.FindEnemy(module.LiquidHand()) is { } lh)
        {
            lh.DesiredPosition = DesiredHand.Position;
            lh.DesiredRotation = DesiredHand.Angle;
        }
    }
}

class P2BossPositioning(BossModule module) : BossComponent(module)
{
    public (WPos? Position, Angle? Angle) DesiredBJ = (module.Arena.Center, 0.Degrees());
    public (WPos? Position, Angle? Angle) DesiredCC = (module.Arena.Center, 180.Degrees());
    public bool ArcPull;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var module = (TEA)Module;

        if (hints.FindEnemy(module.BruteJustice()) is { } bj)
        {
            bj.DesiredPosition = DesiredBJ.Position;
            bj.DesiredRotation = DesiredBJ.Angle;
        }

        if (hints.FindEnemy(module.CruiseChaser()) is { } cc)
        {
            cc.DesiredPosition = DesiredCC.Position;
            cc.DesiredRotation = DesiredCC.Angle;

            if (ArcPull && cc.Actor.TargetID == actor.InstanceID && cc.Actor.CastInfo == null)
            {
                if (cc.Actor.Position.InCircle(Arena.Center, 12))
                {
                    // first, pull from shield spot to the top of the C marker ish
                    cc.DesiredPosition = new(100, 112.5f);
                    return;
                }

                // then, pull around arena edge to move her closer
                hints.AddForbiddenZone(ShapeDistance.Cone(Arena.Center, 18, default(Angle), 90.Degrees()));
                hints.AddDestinationGoal(new(82, 99), actor.Position, 8);
            }
        }
    }
}

class P34BossPositioning : BossComponent
{
    public WPos? DesiredPosition;
    public Angle? DesiredRotation;

    public P34BossPositioning(BossModule module) : base(module)
    {
        KeepOnPhaseChange = true;
        DesiredPosition = module.Arena.Center;
        DesiredRotation = 180.Degrees();
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (hints.FindEnemy(((TEA)Module).AlexPrime()) is { } p3)
        {
            p3.DesiredPosition = DesiredPosition;
            p3.DesiredRotation = DesiredRotation;
        }

        if (hints.FindEnemy(((TEA)Module).PerfectAlex()) is { } p4)
        {
            p4.DesiredPosition = DesiredPosition;
            p4.DesiredRotation = DesiredRotation;
        }
    }

    public void Reset()
    {
        DesiredPosition = null;
        DesiredRotation = null;
    }
}

class PartyPositioning : BossComponent
{
    public PartyPositioning(BossModule module) : base(module)
    {
        // Boss = Module.PrimaryActor;
        KeepOnPhaseChange = true;
    }

    public Actor? Boss;
    public (WPos, float)? DesiredPosition
    {
        get;
        set
        {
            field = value;
            Priority = 0.1f;
        }
    }
    public float Priority = 0.1f;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (DesiredPosition != null)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(DesiredPosition.Value.Item1, DesiredPosition.Value.Item2, Priority));
            return;
        }

        if (Boss is not { } boss)
            return;

        hints.GoalZones.Add(AIHints.GoalSingleTarget(boss.Position, boss.HitboxRadius + actor.HitboxRadius + 3, 0.1f));
    }

    public void Reset()
    {
        Boss = null;
        DesiredPosition = null;
    }
}
