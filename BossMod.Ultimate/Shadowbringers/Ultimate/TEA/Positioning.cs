namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1BossPositioning(BossModule module) : BossComponent(module)
{
    public WPos? DesiredLiquidPosition;
    public Angle? DesiredLiquidRotation;
#pragma warning disable CS0649
    public WPos? DesiredHandPosition;
    public Angle? DesiredHandRotation;
#pragma warning restore CS0649

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var module = (TEA)Module;

        if (hints.FindEnemy(module.BossP1()) is { } ll)
        {
            ll.DesiredPosition = DesiredLiquidPosition;
            ll.DesiredRotation = DesiredLiquidRotation;
        }

        if (hints.FindEnemy(module.LiquidHand()) is { } lh)
        {
            lh.DesiredPosition = DesiredHandPosition;
            lh.DesiredRotation = DesiredHandRotation;
        }
    }
}

class PartyPositioning : BossComponent
{
    public PartyPositioning(BossModule module) : base(module)
    {
        Boss = Module.PrimaryActor;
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
