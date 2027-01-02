namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1FluidSwing(BossModule module) : Components.Cleave(module, AID.FluidSwing, new AOEShapeCone(11.5f, 45.Degrees()));
class P1FluidStrike(BossModule module) : Components.Cleave(module, AID.FluidSwing, new AOEShapeCone(11.6f, 45.Degrees()), (uint)OID.LiquidHand);
class P1Sluice(BossModule module) : Components.StandardAOEs(module, AID.Sluice, 5);
class P1Splash(BossModule module) : Components.CastCounter(module, AID.Splash);
class P2JKick(BossModule module) : Components.CastCounter(module, AID.JKick);
class P2EyeOfTheChakram(BossModule module) : Components.StandardAOEs(module, AID.EyeOfTheChakram, new AOEShapeRect(73, 3));
class P2HawkBlasterOpticalSight : Components.StandardAOEs
{
    public P2HawkBlasterOpticalSight(BossModule module) : base(module, AID.HawkBlasterP2, 10)
    {
        Risky = false;
    }
}
class P2Photon(BossModule module) : Components.CastCounter(module, AID.PhotonAOE);
class P2SpinCrusher(BossModule module) : Components.StandardAOEs(module, AID.SpinCrusher, new AOEShapeCone(10, 60.Degrees()));
class P2Drainage(BossModule module) : Components.Voidzone(module, 8, OID.LiquidRage, activationDelay: 3.8f); // TODO: verify distance

class P2PropellerWind(BossModule module) : Components.CastLineOfSightAOE(module, AID.PropellerWind, 50, false)
{
    public override IEnumerable<Actor> BlockerActors() => Module.Enemies(OID.GelidGaol);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
}

class P2DoubleRocketPunch(BossModule module) : Components.CastSharedTankbuster(module, AID.DoubleRocketPunch, 3);
class P3ChasteningHeat(BossModule module) : Components.BaitAwayCast(module, AID.ChasteningHeat, new AOEShapeCircle(5), true)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!CurrentBaits.Any(p => p.Target == actor))
            base.AddAIHints(slot, actor, assignment, hints);
    }
}
class P3DivineSpear(BossModule module) : Components.Cleave(module, AID.DivineSpear, new AOEShapeCone(24.2f, 45.Degrees()), (uint)OID.AlexanderPrime);
class P3DivineJudgmentRaidwide(BossModule module) : Components.CastCounter(module, AID.DivineJudgmentRaidwide);
class P3JStorm(BossModule module) : Components.RaidwideCastDelay(module, AID.SummonAlexander, AID.JStorm, 6.3f);

[ModuleInfo(PrimaryActorOID = (uint)OID.BossP1, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 694, PlanLevel = 80)]
public class TEA : BossModule
{
    private readonly IReadOnlyList<Actor> _liquidHand;
    public Actor? BossP1() => PrimaryActor.IsDestroyed ? null : PrimaryActor;
    public Actor? LiquidHand() => _liquidHand.FirstOrDefault();

    private Actor? _bruteJustice;
    private Actor? _cruiseChaser;
    public Actor? BruteJustice() => _bruteJustice;
    public Actor? CruiseChaser() => _cruiseChaser;

    private Actor? _alexPrime;
    private readonly IReadOnlyList<Actor> _trueHeart;
    public Actor? AlexPrime() => _alexPrime;
    public Actor? TrueHeart() => _trueHeart.FirstOrDefault();

    private Actor? _perfectAlex;
    public Actor? PerfectAlex() => _perfectAlex;

    public const float EstimatedStillnessSnapshot = 0.6f;

    public TEA(ModuleInit init) : base(init, new(100, 100), new ArenaBoundsCircle(20))
    {
        _liquidHand = Enemies(OID.LiquidHand);
        _trueHeart = Enemies(OID.TrueHeart);
    }

    public override bool ShouldPrioritizeAllEnemies => true;

    protected override void UpdateModule()
    {
        // TODO: this is an ugly hack, think how multi-actor fights can be implemented without it...
        // the problem is that on wipe, any actor can be deleted and recreated in the same frame
        _bruteJustice ??= StateMachine.ActivePhaseIndex >= 0 ? Enemies(OID.BruteJustice).FirstOrDefault() : null;
        _cruiseChaser ??= StateMachine.ActivePhaseIndex >= 0 ? Enemies(OID.CruiseChaser).FirstOrDefault() : null;
        _alexPrime ??= StateMachine.ActivePhaseIndex >= 0 ? Enemies(OID.AlexanderPrime).FirstOrDefault() : null;
        _perfectAlex ??= StateMachine.ActivePhaseIndex >= 0 ? Enemies(OID.PerfectAlexander).FirstOrDefault() : null;
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        switch (StateMachine.ActivePhaseIndex)
        {
            case -1:
            case 0:
                Arena.Actor(BossP1(), ArenaColor.Enemy);
                Arena.Actor(LiquidHand(), ArenaColor.Enemy);
                break;
            case 1:
                Arena.Actor(_bruteJustice, ArenaColor.Enemy, true);
                Arena.Actor(_cruiseChaser, ArenaColor.Enemy, true);
                break;
            case 2:
                Arena.Actor(_alexPrime, ArenaColor.Enemy);
                Arena.Actor(TrueHeart(), ArenaColor.Enemy);
                Arena.Actor(_bruteJustice, ArenaColor.Enemy);
                Arena.Actor(_cruiseChaser, ArenaColor.Enemy);
                break;
            case 3:
                Arena.Actor(_perfectAlex, ArenaColor.Enemy);
                break;
        }
    }
}
