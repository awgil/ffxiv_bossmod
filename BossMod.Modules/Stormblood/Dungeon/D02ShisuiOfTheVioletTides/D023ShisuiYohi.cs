namespace BossMod.Stormblood.Dungeon.D02ShisuiOfTheVioletTides.D023ShisuiYohi;

public enum OID : uint
{
    Boss = 0x1B0F, // R3.85
    Churn = 0x1B11, // R1.0
    NaishiNoKami = 0x1B10, // R3.0
    NaishiNoJo = 0x1C87, // R1.5
    Helper = 0x18D6
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    FoulNail = 8071, // Boss->players, no cast, single-target
    ThickFog = 8064, // Boss->self, 5.0s cast, range 40 circle
    WaterSplashVisual = 8067, // Helper->self, no cast, single-target
    BlackTide = 8065, // Boss->self, no cast, range 13 circle
    BubbleBurst = 8068, // Churn->self, no cast, range 40 circle, failed to kill bubble in time
    MadStare = 8066, // Boss->self, 5.0s cast, range 40 circle, gaze
    BiteAndRun1 = 8069, // NaishiNoKami->player, 30.0s cast, width 5 rect charge
    BiteAndRun2 = 8070 // NaishiNoJo->player, 15.0s cast, width 5 rect charge
}

class BlackTide(BossModule module) : Components.GenericAOEs(module, AID.BlackTide)
{
    private Actor? _splash;
    private DateTime _activation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_splash != null && WorldState.CurrentTime > _activation.AddSeconds(-8.5f))
            yield return new(new AOEShapeCircle(13), _splash.Position, default, _activation);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.WaterSplashVisual:
                if (_splash == null)
                    _activation = WorldState.FutureTime(NumCasts < 2 ? 21.5f : 31.6f);
                _splash = caster;
                break;
            case AID.BlackTide:
                ++NumCasts;
                _splash = null;
                break;
        }
    }
}

abstract class BiteAndRun(BossModule module, AID aid) : Components.BaitAwayChargeCast(module, aid, 2.5f)
{
    private const float MoveTime = 5;

    private bool Imminent => CurrentBaits.Count > 0 && CurrentBaits[0].Activation < WorldState.FutureTime(MoveTime);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Imminent)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Imminent)
            base.AddAIHints(slot, actor, assignment, hints);
    }
}

class BiteAndRun1(BossModule module) : BiteAndRun(module, AID.BiteAndRun1);
class BiteAndRun2(BossModule module) : BiteAndRun(module, AID.BiteAndRun2);
class MadStare(BossModule module) : Components.CastGaze(module, AID.MadStare);
class ThickFog(BossModule module) : Components.RaidwideCast(module, AID.ThickFog);

class NaishiNo(BossModule module) : Components.AddsMulti(module, [OID.NaishiNoKami, OID.NaishiNoJo], 2);
class Churn(BossModule module) : Components.Adds(module, (uint)OID.Churn, 1);

class D023ShisuiYohiStates : StateMachineBuilder
{
    public D023ShisuiYohiStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BlackTide>()
            .ActivateOnEnter<BiteAndRun1>()
            .ActivateOnEnter<BiteAndRun2>()
            .ActivateOnEnter<MadStare>()
            .ActivateOnEnter<ThickFog>()
            .ActivateOnEnter<NaishiNo>()
            .ActivateOnEnter<Churn>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 235, NameID = 6243)]
public class D023ShisuiYohi(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(2.79f, -452.34f), new(4.19f, -452.35f), new(4.76f, -452.15f), new(10.37f, -449.83f), new(10.9f, -449.57f),
    new(16.48f, -443.99f), new(16.9f, -443.55f), new(19.45f, -437.37f), new(19.6f, -435.43f), new(19.58f, -428.49f),
    new(16.99f, -422.23f), new(16.64f, -421.71f), new(12.82f, -417.88f), new(12.4f, -417.49f), new(10.77f, -415.88f),
    new(6.6f, -414.16f), new(-6.31f, -414.07f), new(-6.89f, -414.27f), new(-10.64f, -415.82f), new(-11.2f, -416.27f),
    new(-16.59f, -421.66f), new(-16.93f, -422.06f), new(-19.43f, -428.1f), new(-19.6f, -436.96f), new(-19.42f, -437.47f),
    new(-17.08f, -443.11f), new(-16.81f, -443.66f), new(-10.96f, -449.52f), new(-10.52f, -449.78f), new(-4.32f, -452.34f)];
    private static readonly WPos ArenaCenter = new(0.0f, -433.21f);
    private static readonly ArenaBoundsCustom arena = new(20.4f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));
}
