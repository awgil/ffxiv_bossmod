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
        }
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
