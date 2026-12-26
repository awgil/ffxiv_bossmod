namespace BossMod.Heavensward.Dungeon.D16GreatGubalLibraryHard.D162LiquidFlame;

public enum OID : uint
{
    Boss = 0x176B,
    Helper = 0x1B2,
    FireRing = 0x1EA1D5,
    Floor = 0x1EA1D6,
    FireCenter = 0x1EA1FA
}

public enum AID : uint
{
    AutoAttack = 872,
    SearingWind1 = 6468,
    Bibliocide = 6469,
    SeaOfFlamesVisual = 6470,
    Slosh = 6471,
    SearingWind2 = 6472,
    SealOfNightAndDay = 6473,
    SealOfNightAndDayFail = 6474,
    Ferrofluid = 6475,
    Magnetism = 6476,
    Repel = 6477,
    SealOfNightAndDaySuccess = 6483,
    SeaOfFlames = 6504
}

public enum SID : uint
{
    PositiveCharge = 698,
    NegativeCharge = 699,
    Anthropomorph = 766,
    Chiromorph = 767,
    Anemomorph = 768,
    Sunseal = 1135,
    Moonseal = 1136
}

public enum TetherID : uint
{
    Ferrofluid = 28,
    Slosh = 57
}

abstract class SearingWind(BossModule module, AID aid, float range) : Components.Cleave(module, aid, new AOEShapeCone(range, 30f.Degrees()))
{
    private DateTime _from;
    private DateTime _to;

    protected bool Active => WorldState.CurrentTime >= _from && WorldState.CurrentTime < _to;

    protected void Expect(float from, float to)
    {
        _from = WorldState.FutureTime(from);
        _to = WorldState.FutureTime(to);
        NextExpected = WorldState.FutureTime(to - 0.7f);
    }

    protected void Clear() => _to = default;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class SearingWind1(BossModule module) : SearingWind(module, AID.SearingWind1, 12)
{
    private const float SafeDistance = 13;
    private bool _pulled;
    private ulong _charged;

    private bool MustRun(Actor actor)
    {
        if (!Active || actor.InstanceID != _charged)
            return false;
        var tank = WorldState.Actors.Find(Module.PrimaryActor.TargetID);
        return tank != null && tank != actor && !tank.Position.InCircle(Module.PrimaryActor.Position, 3.5f);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (MustRun(actor))
            hints.Add("Get away from the boss, its cone follows the tank!", actor.Position.InCircle(Module.PrimaryActor.Position, SafeDistance));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (MustRun(actor))
            hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, SafeDistance), NextExpected);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.AutoAttack:
                if (!_pulled && caster == Module.PrimaryActor)
                {
                    _pulled = true;
                    Expect(0, 6.9f);
                }
                break;
            case AID.Slosh:
                _charged = spell.MainTargetID;
                Expect(1.5f, 5.3f);
                break;
            case AID.SearingWind1:
                _charged = 0;
                Clear();
                break;
        }
    }
}

class SearingWind2(BossModule module) : SearingWind(module, AID.SearingWind2, 13)
{
    private bool _again;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.SealOfNightAndDay:
                _again = true;
                Expect(1.5f, 4.8f);
                break;
            case AID.SearingWind2:
                if (_again)
                    Expect(1.5f, 4.8f);
                else
                    Clear();
                _again = false;
                break;
        }
    }
}
class Bibliocide(BossModule module) : Components.RaidwideCast(module, AID.Bibliocide);
class SeaOfFlames(BossModule module) : Components.StandardAOEs(module, AID.SeaOfFlames, 6f);

class Slosh(BossModule module) : Components.BaitAwayChargeCast(module, AID.Slosh, 2f)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (ActiveBaitsOn(actor).Any(b => actor.Position.InCircle(b.Source.Position, 18f)))
            hints.Add("Stretch the tether, run from the boss!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var b in ActiveBaitsOn(actor))
            hints.AddForbiddenZone(ShapeDistance.Circle(b.Source.Position, 18f), b.Activation);
    }
}

class VortexFire(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _center = new(4);
    private static readonly AOEShapeDonut _ring = new(18, 25);
    private readonly IReadOnlyList<Actor> _centers = module.Enemies(OID.FireCenter);
    private readonly IReadOnlyList<Actor> _rings = module.Enemies(OID.FireRing);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var a in _centers.Where(a => a.EventState != 7))
            yield return new(_center, a.Position);
        foreach (var a in _rings.Where(a => a.EventState != 7))
            yield return new(_ring, a.Position);
    }
}

class Ferrofluid(BossModule module) : Components.Knockback(module, stopAtWall: true)
{
    private DateTime _activation;

    private static int Charge(Actor actor) => actor.FindStatus(SID.PositiveCharge) != null ? 1 : actor.FindStatus(SID.NegativeCharge) != null ? -1 : 0;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (_activation == default)
            yield break;
        var bc = Charge(Module.PrimaryActor);
        var pc = Charge(actor);
        if (bc != 0 && pc != 0)
            yield return new(Module.PrimaryActor.Position, 10, _activation, Kind: bc == pc ? Kind.AwayFromOrigin : Kind.TowardsOrigin);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Ferrofluid)
            _activation = Module.CastFinishAt(spell, 0.8f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.Magnetism or AID.Repel)
            _activation = default;
    }

    public override void Update()
    {
        if (_activation != default && WorldState.CurrentTime > _activation.AddSeconds(1.5f))
            _activation = default;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_activation == default || IsImmune(slot, _activation))
            return;
        var bc = Charge(Module.PrimaryActor);
        var pc = Charge(actor);
        if (bc == 0 || pc == 0)
            return;
        hints.AddForbiddenZone(bc == pc ? ShapeDistance.InvertedCircle(Module.PrimaryActor.Position, 7.5f) : ShapeDistance.Circle(Module.PrimaryActor.Position, 14.5f), _activation);
    }
}

class SealOfNightAndDay(BossModule module) : Components.CastCounter(module, AID.SealOfNightAndDay)
{
    private static readonly WPos _nw = new(167.18f, 16.51f);
    private static readonly WPos _se = new(188.40f, 37.73f);
    private static readonly WPos _ne = new(188.40f, 16.51f);
    private static readonly WPos _sw = new(167.18f, 37.73f);
    private static readonly WPos[] _allSuns = [_se, _nw];
    private static readonly WPos[] _allMoons = [_ne, _sw];
    private static readonly WPos[] _northSuns = [_nw];
    private static readonly WPos[] _northMoons = [_ne];
    private static readonly WPos[] _southSuns = [_se];
    private static readonly WPos[] _southMoons = [_sw];
    private const float SpotRadius = 2.5f;

    private WPos[] _suns = [];
    private WPos[] _moons = [];
    private DateTime _activation;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.SealOfNightAndDay)
        {
            _activation = Module.CastFinishAt(spell, 1.1f);
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID != (uint)OID.Floor)
        {
            return;
        }

        switch (state)
        {
            case 0x00040008u:
                _suns = _allSuns;
                _moons = _allMoons;
                break;
            case 0x00200040u:
                _suns = _northSuns;
                _moons = _northMoons;
                break;
            case 0x01000200u:
                _suns = _southSuns;
                _moons = _southMoons;
                break;
            default:
                _suns = [];
                _moons = [];
                _activation = default;
                break;
        }
    }

    private WPos[] GoodSpots(Actor actor)
    {
        if (actor.FindStatus((uint)SID.Sunseal) != null)
        {
            return _suns;
        }
        if (actor.FindStatus((uint)SID.Moonseal) != null)
        {
            return _moons;
        }
        return [];
    }

    private WPos[] BadSpots(Actor actor)
    {
        if (actor.FindStatus((uint)SID.Sunseal) != null)
        {
            return _moons;
        }
        if (actor.FindStatus((uint)SID.Moonseal) != null)
        {
            return _suns;
        }
        return [];
    }

    private static bool InAnySpot(Actor actor, WPos[] spots)
    {
        for (var i = 0; i < spots.Length; ++i)
        {
            if (actor.Position.InCircle(spots[i], SpotRadius))
            {
                return true;
            }
        }
        return false;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus((uint)SID.Sunseal) != null)
        {
            hints.Add("Go to the glowing sun symbol!", _suns.Length > 0 && !InAnySpot(actor, _suns));
        }
        else if (actor.FindStatus((uint)SID.Moonseal) != null)
        {
            hints.Add("Go to the glowing moon symbol!", _moons.Length > 0 && !InAnySpot(actor, _moons));
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var spots = GoodSpots(actor);
        if (spots.Length == 0)
            return;
        var best = spots[0];
        var bestDistSq = (best - actor.Position).LengthSq();
        for (var i = 1; i < spots.Length; ++i)
        {
            var dSq = (spots[i] - actor.Position).LengthSq();
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = spots[i];
            }
        }
        hints.AddForbiddenZone(ShapeDistance.InvertedCircle(best, SpotRadius - 0.5f), _activation != default ? _activation : WorldState.FutureTime(5f));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        var spots = GoodSpots(pc);
        for (var i = 0; i < spots.Length; ++i)
        {
            Arena.ZoneCircle(spots[i], SpotRadius, ArenaColor.SafeFromAOE);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var good = GoodSpots(pc);
        var bad = BadSpots(pc);
        if (good.Length > 0)
        {
            foreach (var p in good)
                Arena.AddCircle(p, SpotRadius, ArenaColor.Safe, 2f);
            foreach (var p in bad)
                Arena.AddCircle(p, SpotRadius, ArenaColor.Danger, 2f);
        }
        else
        {
            foreach (var p in _suns)
                Arena.AddCircle(p, SpotRadius, ArenaColor.Object, 2f);
            foreach (var p in _moons)
                Arena.AddCircle(p, SpotRadius, ArenaColor.Object, 2f);
        }
    }
}

class D162LiquidFlameStates : StateMachineBuilder
{
    public D162LiquidFlameStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SearingWind1>()
            .ActivateOnEnter<SearingWind2>()
            .ActivateOnEnter<Bibliocide>()
            .ActivateOnEnter<SeaOfFlames>()
            .ActivateOnEnter<Slosh>()
            .ActivateOnEnter<SealOfNightAndDay>()
            .ActivateOnEnter<VortexFire>()
            .ActivateOnEnter<Ferrofluid>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 196, NameID = 5218)]
public class D162LiquidFlame(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos ArenaCenter = new(177.79f, 27.12f);
    private static readonly ArenaBoundsCustom arena = new(24.35f, new PolygonClipper().Difference(new(CurveApprox.Circle(24.35f, 1 / 90f)),
        new PolygonClipper.Operand(new PolygonClipper().Union(new(new WPos[] { new(169.79f, 1.34f), new(185.79f, 1.34f), new(185.79f, 3.34f), new(169.79f, 3.34f) }.Select(p => p - ArenaCenter)), new(new WPos[] { new(169.79f, 50.88f), new(185.79f, 50.88f), new(185.79f, 52.88f), new(169.79f, 52.88f) }.Select(p => p - ArenaCenter))))));
}
