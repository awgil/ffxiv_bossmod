namespace BossMod.Heavensward.Trial.T07Zurvan;

public enum OID : uint
{
    Boss = 0x1996,
    BossP2 = 0x1997,
    Infinity = 0x1998,
    ExecratedWill = 0x1999,
    ExecratedWit = 0x199A,
    ExecratedThew = 0x199C,
    Helper = 0x199D,
    ExecratedWitHelper = 0x19A,
    ArenaFloor = 0x1EA289,
    PlatformE = 0x1EA28A,
    PlatformN = 0x1EA28B,
    PlatformW = 0x1EA28C,
    FlamingHalberdVoidzone = 0x1EA2A4,
    IcyVoidzone = 0x1EA2A5,
    SouthernCrossVoidzone = 0x1EA2A6,
    FireTower = 0x1EA2A7,
    IceTower = 0x1EA2A8
}

public enum AID : uint
{
    AutoAttackP2 = 872,
    AutoAttackAdd = 6498,
    Soar = 7689,
    FlareStarVisual = 7710,
    FlareStar = 7711,
    ThePurge = 7712,
    Sarva1 = 7713,
    TwinSpiritFirst = 7714,
    TwinSpiritSecond = 7715,
    FlamingHalberd = 7716,
    DemonicDive = 7717,
    Sarva2 = 7719,
    IceAndFire = 7720,
    BitingHalberd = 7721, // BossP2->self, 5.0s cast, range 50+R 270-degree cone
    TailEnd = 7722, // BossP2->self, 5.0s cast, range 15 circle
    Ciclicle = 7723,
    SouthernCrossVisual = 7724,
    SouthernCross = 7725,
    Sarva3 = 7727,
    AhuraMazda = 7728,
    HardThrust = 7729,
    Berserk = 7730,
    MeracydianMeteor = 7731,
    Comet = 7732,
    Tyrfing = 7735,
    TyrfingRest = 7736,
    FireIII = 7737,
    MetalCutterP2 = 7738,
    WaveCannon = 7741,
    MetalCutterP1 = 7744,
    InfiniteFire = 7770,
    InfiniteIce = 7771,
    TheSouthStar = 7772,
    TheNorthStar = 7773,
    TheSouthStarFail = 7774, // Helper->self, no cast, range 100 circle, tower soaked wrong or not at all
    TheNorthStarFail = 7775, // Helper->self, no cast, range 100 circle, tower soaked wrong or not at all
    BrokenSeal = 7776
}

public enum SID : uint
{
    InfiniteFire = 1143,
    InfiniteIce = 1144
}

public enum IconID : uint
{
    FlamingHalberd = 44,
    DemonicDive = 62
}

abstract class MetalCutter(BossModule module, AID aid, AOEShape shape, uint enemyOID = 0) : Components.Cleave(module, aid, shape, enemyOID)
{
    private bool Imminent => NextExpected != default && WorldState.CurrentTime >= NextExpected.AddSeconds(-2.5f);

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

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Imminent)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class MetalCutterP1 : MetalCutter
{
    public MetalCutterP1(BossModule module) : base(module, AID.MetalCutterP1, new AOEShapeCone(37.4f, 45f.Degrees()))
    {
        NextExpected = WorldState.FutureTime(2);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        NextExpected = (AID)spell.Action.ID switch
        {
            AID.MetalCutterP1 => WorldState.FutureTime(4.1f),
            AID.FlareStarVisual => WorldState.FutureTime(5.1f),
            AID.ThePurge => default,
            _ => NextExpected
        };
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.FlareStarVisual)
            NextExpected = default;
    }
}

class MetalCutterP2(BossModule module) : MetalCutter(module, AID.MetalCutterP2, new AOEShapeCone(35.3f, 45f.Degrees()), (uint)OID.BossP2)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        NextExpected = (AID)spell.Action.ID switch
        {
            AID.DemonicDive or AID.Sarva1 or AID.IceAndFire => WorldState.FutureTime(6.1f),
            AID.MetalCutterP2 => default,
            _ => NextExpected
        };
    }
}

class FlareStar(BossModule module) : Components.StandardAOEs(module, AID.FlareStar, 6f);
class TwinSpiritFirst(BossModule module) : Components.ChargeAOEs(module, AID.TwinSpiritFirst, 5);
class TwinSpiritSecond(BossModule module) : Components.ChargeAOEs(module, AID.TwinSpiritSecond, 5);
class DemonicDive(BossModule module) : Components.StackWithIcon(module, (uint)IconID.DemonicDive, AID.DemonicDive, 7f, 5.2f, 7)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == StackAction)
        {
            Stacks.Clear();
            ++NumFinishedStacks;
        }
    }
}
class Ciclicle(BossModule module) : Components.StandardAOEs(module, AID.Ciclicle, new AOEShapeDonut(10f, 20f));
class SouthernCross(BossModule module) : Components.StandardAOEs(module, AID.SouthernCross, 6f);
class Comet(BossModule module) : Components.StandardAOEs(module, AID.Comet, 4f);
class MeracydianMeteor(BossModule module) : Components.CastHint(module, AID.MeracydianMeteor, "Kill the Execrated Wit!", true);
class Tyrfing(BossModule module) : Components.SingleTargetCast(module, AID.Tyrfing);
class FireIII(BossModule module) : Components.GenericBaitAway(module, AID.FireIII, centerAtTarget: true)
{
    private static readonly AOEShapeCircle _shape = new(5);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Tyrfing && WorldState.Actors.Find(spell.TargetID) is var target && target != null)
        {
            CurrentBaits.Clear();
            CurrentBaits.Add(new(caster, target, _shape, Module.CastFinishAt(spell, 5.3f)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            CurrentBaits.Clear();
        }
    }
}

class BitingHalberd(BossModule module) : Components.StandardAOEs(module, AID.BitingHalberd, new AOEShapeCone(55.27f, 135.Degrees()));
class TailEnd(BossModule module) : Components.StandardAOEs(module, AID.TailEnd, 15);

class AhuraMazda(BossModule module) : Components.RaidwideInstant(module, AID.AhuraMazda, 9.6f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.Sarva3)
            Activation = WorldState.FutureTime(Delay);
    }
}
class WaveCannon(BossModule module) : Components.StandardAOEs(module, AID.WaveCannon, new AOEShapeRect(55.3f, 5f));

class FlamingHalberd(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.FlamingHalberd, AID.FlamingHalberd, 12f, 5.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.FlamingHalberd)
            Spreads.Clear();
    }
}

class FlamingHalberdVoidzone(BossModule module) : Components.Voidzone(module, 8, OID.FlamingHalberdVoidzone, a => a.EventState == 7);
class IcyVoidzone(BossModule module) : Components.Voidzone(module, 5, OID.IcyVoidzone, a => a.EventState == 7);
class SouthernCrossVoidzone(BossModule module) : Components.Voidzone(module, 6, OID.SouthernCrossVoidzone, a => a.EventState == 7);

class Platforms(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCone _shape = new(20f, 45f.Degrees());
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes;

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.ArenaFloor && state == 0x00100000u)
        {
            _aoes.Clear();
            Arena.Bounds = T07Zurvan.FullFloor;
            return;
        }

        Angle? dir = (OID)actor.OID switch
        {
            OID.PlatformE => 90f.Degrees(),
            OID.PlatformN => 180f.Degrees(),
            OID.PlatformW => -90f.Degrees(),
            _ => null
        };
        if (dir is not Angle d)
            return;

        switch (state)
        {
            case 0x00040008u:
                _aoes.Add(new(_shape, Arena.Center, d, WorldState.FutureTime(5f)));
                break;
            case 0x00100020u:
                _aoes.RemoveAll(a => a.Rotation.AlmostEqual(d, 0.1f));
                if (Arena.Bounds is ArenaBoundsCustom floor)
                    Arena.Bounds = new ArenaBoundsCustom(20, floor.Clipper.Difference(new(floor.Poly), new(CurveApprox.CircleSector(21, d - 45f.Degrees(), d + 45f.Degrees(), 0.05f))));
                break;
        }
    }
}

class BrokenSeal(BossModule module) : BossComponent(module)
{
    private readonly List<Actor> _towers = [];
    private const float Radius = 2;
    private DateTime _activation;

    private static bool Matches(Actor tower, Actor player) => player.FindStatus((OID)tower.OID == OID.FireTower ? SID.InfiniteFire : SID.InfiniteIce) != null;
    private bool Covered(Actor tower, Actor except) => Raid.WithoutSlot().Exclude(except).Any(p => Matches(tower, p) && p.Position.InCircle(tower.Position, Radius));

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var own = _towers.Where(t => Matches(t, actor)).ToList();
        if (own.Count > 0)
            hints.Add("Soak a tower of your color!", !own.Any(t => actor.Position.InCircle(t.Position, Radius)));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var t in _towers.Where(t => !Matches(t, actor)))
            hints.AddForbiddenZone(ShapeDistance.Circle(t.Position, Radius + 1), _activation);

        var own = _towers.Where(t => Matches(t, actor)).ToList();
        if (own.Count == 0)
            return;
        var open = own.Where(t => !Covered(t, actor) && WorldState.FutureTime((t.Position - actor.Position).Length() / 6 + 0.3f) < _activation).ToList();
        hints.AddForbiddenZone(ShapeDistance.Union([.. (open.Count > 0 ? open : own).Select(t => ShapeDistance.Circle(t.Position, Radius - 0.5f))]).Inverted(), _activation);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID is OID.FireTower or OID.IceTower && state == 0x00040008u)
        {
            _towers.Add(actor);
            _activation = WorldState.FutureTime(8.5f);
        }
    }

    public override void OnActorDestroyed(Actor actor) => _towers.Remove(actor);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.TheSouthStar or AID.TheNorthStar or AID.TheSouthStarFail or AID.TheNorthStarFail)
            _towers.Clear();
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var t in _towers)
            Arena.AddCircle(t.Position, Radius, Matches(t, pc) ? ArenaColor.Safe : ArenaColor.Danger, 2);
    }
}

class ExecratedWit(BossModule module) : Components.Adds(module, (uint)OID.ExecratedWit, 2);
class ExecratedAdds(BossModule module) : Components.AddsMulti(module, [OID.ExecratedWill, OID.ExecratedThew], 1);

class T07ZurvanStates : StateMachineBuilder
{
    public T07ZurvanStates(BossModule module) : base(module)
    {
        SimplePhase(default, id => SimpleState(id, 10000f, "Enrage")
            .ActivateOnEnter<MetalCutterP1>()
            .ActivateOnEnter<MetalCutterP2>()
            .ActivateOnEnter<FlareStar>()
            .ActivateOnEnter<DemonicDive>()
            .ActivateOnEnter<Ciclicle>()
            .ActivateOnEnter<SouthernCross>()
            .ActivateOnEnter<Comet>()
            .ActivateOnEnter<MeracydianMeteor>()
            .ActivateOnEnter<Tyrfing>()
            .ActivateOnEnter<WaveCannon>()
            .ActivateOnEnter<FlamingHalberd>()
            .ActivateOnEnter<Platforms>()
            .ActivateOnEnter<TwinSpiritFirst>()
            .ActivateOnEnter<TwinSpiritSecond>()
            .ActivateOnEnter<FlamingHalberdVoidzone>()
            .ActivateOnEnter<IcyVoidzone>()
            .ActivateOnEnter<SouthernCrossVoidzone>()
            .ActivateOnEnter<BrokenSeal>()
            .ActivateOnEnter<FireIII>()
            .ActivateOnEnter<BitingHalberd>()
            .ActivateOnEnter<TailEnd>()
            .ActivateOnEnter<AhuraMazda>()
            .ActivateOnEnter<ExecratedWit>()
            .ActivateOnEnter<ExecratedAdds>(), "Single phase")
            .Raw.Update = () =>
            {
                var p2 = module.Enemies((uint)OID.BossP2);
                return module.PrimaryActor.IsDestroyed || p2.Count != 0 && p2[0].IsDead;
            };
    }
}

[ModuleInfo(Contributors = "LTS & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 223, NameID = 5567)]
public class T07Zurvan(ModuleInit init) : BossModule(init, default, P1Floor)
{
    private static readonly ArenaBoundsCustom P1Floor = new(20, new(CurveApprox.Donut(5.4f, 20, 0.05f)));
    public static readonly ArenaBoundsCircle FullFloor = new(20);

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.BossP2), ArenaColor.Enemy);
    }
}
