namespace BossMod.Stormblood.Dungeon.D08TempleOfTheFist.D082Arbuda;

public enum OID : uint
{
    Boss = 0x1B55, // R2.800, x1
    Floor = 0x1EA491, // R2.000, x1, EventObj type
    Helper = 0x18D6 // R0.500, x45
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    FourfoldShear = 8153, // Boss->players, 4.0s cast, single-target
    CardinalShift = 8154, // Boss->self, no cast, range 80+R circle
    ForeAndAft = 8155, // Boss->self, 3.8s cast, single-target
    PortAndStar = 8156, // Boss->self, 3.8s cast, single-target
    Shear = 8157, // Helper->self, 4.0s cast, range 30+R 90-degree cone
    KillerInstinct = 8158, // Boss->self, 3.0s cast, single-target
    KillerInstinctHelper = 8159, // Helper->self, no cast, single-target
    CounterParry = 8160, // Helper->player, no cast, single-target
    HellsealVisual = 8161, // Boss->self, 4.5s cast, single-target
    HellsealSuccess = 8162, // Helper->player, no cast, single-target
    HellsealFail = 8207, // Helper->player, no cast, single-target
    TapasVisual = 8163, // Boss->self, 3.0s cast, single-target
    Tapas = 8164 // Helper->location, 3.0s cast, range 5 circle
}

public enum SID : uint
{
    Sunseal = 1135, // none->player, extra=0x0
    Moonseal = 1136 // none->player, extra=0x0
}

class FourfoldShear(BossModule module) : Components.SingleTargetCast(module, AID.FourfoldShear);
class Shear(BossModule module) : Components.StandardAOEs(module, AID.Shear, new AOEShapeCone(30.5f, 45.Degrees()));
class Tapas(BossModule module) : Components.StandardAOEs(module, AID.Tapas, 5);
class KillerInstinct(BossModule module) : Components.DirectionalParry(module, (uint)OID.Boss);

class CardinalShift(BossModule module) : Components.RaidwideInstant(module, AID.CardinalShift, 4.2f)
{
    private AID _previous;
    private int _remaining;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FourfoldShear:
            case AID.KillerInstinct:
            case AID.HellsealVisual:
            case AID.TapasVisual:
                _previous = (AID)spell.Action.ID;
                break;
            case AID.ForeAndAft:
            case AID.PortAndStar:
                if (_previous != AID.KillerInstinct)
                {
                    _remaining = _previous == AID.HellsealVisual ? 2 : 1;
                    Activation = Module.CastFinishAt(spell, Delay);
                }
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction && --_remaining > 0)
            Activation = WorldState.FutureTime(4.1f);
    }
}

class Hellseal(BossModule module) : Components.GenericAOEs(module, AID.HellsealVisual, invertedText: "Stand on your symbol!")
{
    private const float Radius = 2.3f;
    private const float Offset = 10.6f;

    private WPos[] _suns = [];
    private WPos[] _moons = [];
    private DateTime _activation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var spots = actor.FindStatus(SID.Sunseal) != null ? _suns : actor.FindStatus(SID.Moonseal) != null ? _moons : [];
        if (spots.Length > 0)
            yield return new(new AOEShapeCustom(new(spots.Select(s => new RelPolygonWithHoles([.. CurveApprox.Circle(s, Radius, 0.05f).Select(p => p - Module.Center)])).ToList())), Module.Center, default, _activation, ArenaColor.SafeFromAOE, Inverted: true);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID != OID.Floor)
            return;
        WPos nw = Module.Center + new WDir(-Offset, -Offset), ne = Module.Center + new WDir(Offset, -Offset), sw = Module.Center + new WDir(-Offset, Offset), se = Module.Center + new WDir(Offset, Offset);
        (_suns, _moons) = state switch
        {
            0x00040008 => ([nw, se], [ne, sw]),
            0x00200040 => ([nw], [ne]),
            0x01000200 => ([se], [sw]),
            _ => ((WPos[])[], (WPos[])[])
        };
        _activation = WorldState.FutureTime(6.3f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.HellsealSuccess or AID.HellsealFail)
        {
            _suns = [];
            _moons = [];
        }
    }
}

class D082ArbudaStates : StateMachineBuilder
{
    public D082ArbudaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<FourfoldShear>()
            .ActivateOnEnter<Shear>()
            .ActivateOnEnter<CardinalShift>()
            .ActivateOnEnter<Tapas>()
            .ActivateOnEnter<KillerInstinct>()
            .ActivateOnEnter<Hellseal>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 236, NameID = 6118)]
public class D082Arbuda(ModuleInit init) : BossModule(init, new(-250, -98), arena)
{
    private static readonly ArenaBoundsCustom arena = new(19.5f, new PolygonClipper().Simplify(new(CurveApprox.Circle(19.5f, 0.05f).Select(p => new WDir(p.X, Math.Clamp(p.Z, -18.35f, 18.53f))))));
}
