namespace BossMod.RealmReborn.Trial.T17ShivaH;

public enum OID : uint
{
    Boss = 0xC1C, // R2.000, x1
    IceSoldier = 0xC20, // R1.900, x4, spawn during fight
    IceBoulder = 0xC1F, // R2.160, spawn during fight, encases a player who touches the edge after diamond dust
    IcicleHelper = 0xC21, // R0.500, x9, Helper type
    HailstormHelper = 0xC22, // R0.500, x8, Helper type
    Helper = 0xC23, // R0.500, x8
}

public enum AID : uint
{
    AutoAttackSoldier = 872, // IceSoldier->player, no cast, single-target
    AutoAttackStaff = 2458, // Boss->player, no cast, single-target
    AutoAttackUnarmed = 2459, // Boss->player, no cast, single-target
    AutoAttackBlade = 2463, // Boss->player, no cast, single-target
    FrostBlade = 2451, // Boss->self, no cast, single-target, sword stance; icebrand 5.1s later
    Melt = 2452, // Boss->self, no cast, single-target, leaves sword stance
    FrostStaff = 2453, // Boss->self, no cast, single-target, staff stance
    Melt2 = 3199, // Boss->self, no cast, single-target, leaves staff stance
    Icebrand = 2454, // Boss->self, no cast, range 12+R 120-degree cone, tankbuster
    HailstormVisual = 2455, // Boss->self, 3.0s cast, single-target
    Hailstorm = 2456, // HailstormHelper->players, 3.0s cast, range 6 circle spread
    Permafrost = 2457, // Boss->self, 0.7s cast, range 20 circle, raidwide, thin ice 1.2s later
    AbsoluteZero = 2460, // Boss->self, no cast, range 60+R circle, raidwide
    DreamsOfIce = 2461, // Boss->self, 2.0s cast, single-target, damage up stack, precedes icicle impact
    IcicleImpact = 2462, // IcicleHelper->self, 5.0s cast, range 10 circle
    HeavenlyStrike = 2464, // Boss->self, no cast, range 20 circle, 5y knockback that lands ~0.8s later, 6.3s after icebrand and again ~29s later in the same sword stance
    GlacierBash = 2465, // Boss->self, 3.0s cast, range 8+R 120-degree cone, stun
    DiamondDust = 2466, // Boss->self, 9.0s cast, range 60+R circle, raidwide, wipe if a soldier is alive
    DiamondDustHelper = 3094, // HailstormHelper->self, 9.0s cast, range 60+R circle
    DiamondDustHit = 2442, // Boss->players, no cast, range 60 circle
    IceBoulder = 2467, // Helper->player, no cast, single-target, freezes a player past about 19.5y after diamond dust, pushes them ~2.5y back in
}

public enum SID : uint
{
    FrostBrand = 527, // Boss->Boss, extra=0x0, staff stance
    FrostBlade = 526, // Boss->Boss, extra=0x0, sword stance
    DamageUp = 443, // Boss->Boss, extra=stacks
    DeepFreeze = 487, // Boss->player, extra=0x1, after diamond dust
    VulnerabilityUp = 202, // IcicleHelper->player, extra=stacks
    Stun = 149, // Boss->player, glacier bash
    ThinIce = 604, // none->player, extra=0xC8, 5s after permafrost, any step slides you ~20y
    Frostbite = 605, // Boss->player, extra=0x0, permafrost dot
}

public enum IconID : uint
{
    Hailstorm = 29, // player
}

class Hailstorm(BossModule module) : Components.SpreadFromCastTargets(module, AID.Hailstorm, 6);
class GlacierBash(BossModule module) : Components.StandardAOEs(module, AID.GlacierBash, new AOEShapeCone(10, 60.Degrees()));
class DiamondDust(BossModule module) : Components.RaidwideCast(module, AID.DiamondDust, "Raidwide, wipe if a soldier is alive");
class IceSoldier(BossModule module) : Components.Adds(module, (uint)OID.IceSoldier, 1);
class IceBoulder(BossModule module) : Components.Adds(module, (uint)OID.IceBoulder, 2);
class Permafrost(BossModule module) : Components.RaidwideCast(module, AID.Permafrost);

class FrozenEdge(BossModule module) : BossComponent(module)
{
    public bool Active { get; private set; }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.DiamondDust)
        {
            Active = true;
            Arena.Bounds = new ArenaBoundsCircle(19);
        }
    }
}

class ThinIce(BossModule module) : Components.Knockback(module, ignoreImmunes: true)
{
    private const float SlideDistance = 20;
    private DateTime _lands;

    private static bool OnIce(Actor actor) => actor.FindStatus(SID.ThinIce) != null;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (OnIce(actor))
            yield return new(actor.Position, SlideDistance, default, null, actor.Rotation, Kind.DirForward);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Permafrost)
            _lands = Module.CastFinishAt(spell, 1.2f);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (OnIce(actor))
            hints.Add($"Thin ice: any step slides you {SlideDistance:f0}y, stand still!", false);
        else if (_lands != default && WorldState.CurrentTime < _lands)
            hints.Add("Stop moving before the ice lands", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!OnIce(actor))
        {
            if (_lands != default && WorldState.CurrentTime < _lands)
                hints.AddSpecialMode(AIHints.SpecialMode.NoMovement, _lands);
            return;
        }

        var isUnsafe = DestinationUnsafe(slot, actor);
        if (!isUnsafe.CallOnce(actor.Position))
        {
            hints.AddSpecialMode(AIHints.SpecialMode.NoMovement, WorldState.CurrentTime);
            return;
        }

        var from = new WVec(actor.Position);
        hints.AddForbiddenZone(Sdf.Discrete(p =>
        {
            var dir = (p - from).Normalized();
            var land = from + dir * VV.Min(VV.Create(SlideDistance), CalculateDistance(from, dir));
            return isUnsafe.Call(WVec.Select((p - from).LengthSq() < 1f, from, land));
        }), WorldState.CurrentTime);
    }
}

class HeavenlyStrike(BossModule module) : Components.Knockback(module, AID.HeavenlyStrike)
{
    private DateTime _next;
    private DateTime _showFrom;
    private readonly FrozenEdge? _edge = module.FindComponent<FrozenEdge>();

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (_next != default && WorldState.CurrentTime >= _showFrom && _edge is { Active: true })
            yield return new(Module.PrimaryActor.Position, 5, _next);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Icebrand:
                _next = WorldState.FutureTime(7.1f);
                _showFrom = default;
                break;
            case AID.HeavenlyStrike:
                ++NumCasts;
                _next = WorldState.FutureTime(30.2f);
                _showFrom = WorldState.FutureTime(24);
                break;
            case AID.Melt:
                _next = default;
                break;
        }
    }
}

class IcicleImpact(BossModule module) : Components.GenericAOEs(module, AID.IcicleImpact)
{
    private static readonly AOEShapeCircle _shape = new(10);
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        return _aoes.Take(8);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.IcicleImpact)
        {
            _aoes.Add(new(_shape, spell.LocXZ, default, Module.CastFinishAt(spell)));
            _aoes.SortBy(a => a.Activation);
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.IcicleImpact)
        {
            ++NumCasts;
            _aoes.RemoveAll(a => a.Origin.AlmostEqual(spell.LocXZ, 1));
        }
    }
}

class Icebrand(BossModule module) : Components.Cleave(module, AID.Icebrand, new AOEShapeCone(14, 60.Degrees()))
{
    private bool _active;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.FrostBlade)
        {
            _active = true;
            NextExpected = WorldState.FutureTime(5.1f);
        }
        else if ((AID)spell.Action.ID == AID.Icebrand)
        {
            _active = false;
            ++NumCasts;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_active)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class T17ShivaHStates : StateMachineBuilder
{
    public T17ShivaHStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Hailstorm>()
            .ActivateOnEnter<IcicleImpact>()
            .ActivateOnEnter<Icebrand>()
            .ActivateOnEnter<GlacierBash>()
            .ActivateOnEnter<DiamondDust>()
            .ActivateOnEnter<IceSoldier>()
            .ActivateOnEnter<IceBoulder>()
            .ActivateOnEnter<Permafrost>()
            .ActivateOnEnter<FrozenEdge>()
            .ActivateOnEnter<ThinIce>()
            .ActivateOnEnter<HeavenlyStrike>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 79, NameID = 2994)]
public class T17ShivaH(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsCircle(22));
