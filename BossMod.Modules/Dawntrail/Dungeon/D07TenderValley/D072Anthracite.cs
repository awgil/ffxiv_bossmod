namespace BossMod.Dawntrail.Dungeon.D07TenderValley.D072Anthracite;

public enum OID : uint
{
    Boss = 0x41BE,
    Helper = 0x233C
}

public enum AID : uint
{
    AutoAttack = 872,

    AnthrabombLong = 36401,
    AnthrabombShort = 36402,
    AnthrabombSetup = 36542,
    AnthrabombMid = 36543,
    AnthrabombMidResolve = 36544,
    HotBlastLong = 36545,
    HotBlastLongResolve = 36546,
    Carniflagration = 36547,
    CarniflagrationVisual = 36548,
    AnthrabombFast = 36549,
    AnthrabombFastResolve = 36550,
    HotBlastShort = 36551,
    HotBlastShortResolve = 36552,
    AnthrabombSpread = 36553,
    BurningCoalsVisual = 36554,
    BurningCoals = 36555,
    CarbonaceousCombustion = 36556,
    CarbonaceousCombustionAOE = 36557,
    ChimneySmack = 38467,
    ChimneySmackTarget = 38468
}

class CarbonaceousCombustion(BossModule module) : Components.RaidwideCastDelay(module, AID.CarbonaceousCombustion, AID.CarbonaceousCombustionAOE, 0.5f);
class BurningCoals(BossModule module) : Components.StackWithCastTargets(module, AID.BurningCoals, 6, 4);
class ChimneySmack(BossModule module) : Components.SingleTargetCast(module, AID.ChimneySmackTarget);
class AnthrabombSpread(BossModule module) : Components.SpreadFromCastTargets(module, AID.AnthrabombSpread, 6);
class CarniflagrationHint(BossModule module) : Components.CastHint(module, AID.Carniflagration, "Bomb sequence + spreads");

class Anthrabombs(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _circle = new(10);
    private static readonly AOEShapeRect _line = new(40, 3);
    private readonly List<(AID aid, ulong caster, AOEInstance aoe)> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes.Select(e => e.aoe);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.AnthrabombLong:
            case AID.AnthrabombShort:
            case AID.AnthrabombMid:
            case AID.AnthrabombFast:
                _aoes.Add(((AID)spell.Action.ID, caster.InstanceID, new(_circle, caster.Position, Activation: Module.CastFinishAt(spell))));
                break;
            case AID.HotBlastLong:
            case AID.HotBlastShort:
                _aoes.Add(((AID)spell.Action.ID, caster.InstanceID, new(_line, caster.Position, spell.Rotation, Module.CastFinishAt(spell))));
                break;
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        var aid = (AID)spell.Action.ID;
        var index = _aoes.FindIndex(e => e.aid == aid && e.caster == caster.InstanceID);
        if (index >= 0)
            _aoes.RemoveAt(index);
    }
}

class D072AnthraciteStates : StateMachineBuilder
{
    public D072AnthraciteStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<CarbonaceousCombustion>()
            .ActivateOnEnter<Anthrabombs>()
            .ActivateOnEnter<CarniflagrationHint>()
            .ActivateOnEnter<AnthrabombSpread>()
            .ActivateOnEnter<BurningCoals>()
            .ActivateOnEnter<ChimneySmack>();
    }
}

[ModuleInfo(Contributors = "CerQ, Kagekazu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 834, NameID = 12853)]
public class D072Anthracite(ModuleInit init) : BossModule(init, new(-130, -51), PillarBounds)
{
    private static readonly ArenaBoundsCustom PillarBounds = BuildBounds();

    private static ArenaBoundsCustom BuildBounds()
    {
        PolygonClipper.Operand pillars = new();
        foreach (var c in (WDir[])[new(-12, 6), new(-6, -12), new(6, 12), new(12, -6)])
            pillars.AddContour(CurveApprox.Circle(3.3f, 0.05f).Select(p => p + c));
        return new(18, new PolygonClipper().Difference(new(CurveApprox.Rect(new(18, 0), new(0, 18))), pillars));
    }
}
