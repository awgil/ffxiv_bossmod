namespace BossMod.Stormblood.Dungeon.D11FractalContinuumHard.D112UltimaWarrior;

public enum OID : uint
{
    Boss = 0x20C4, // R3.000, x1
    EinSof = 0x1EA8C4, // R0.500, x0 (spawn during fight), EventObj type
    SouthernStar = 0x1EA8C5, // R0.500, x0 (spawn during fight), EventObj type
    NorthernStar = 0x1EA8C6, // R0.500, x0 (spawn during fight), EventObj type
    Helper = 0x18D6 // R0.500, x42, Helper type
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    CitadelBuster = 10130, // Boss->self, 4.0s cast, range 40+R width 6 rect
    Aetheroplasm = 10131, // Boss->player, 3.0s cast, single-target
    CeruleumVent = 10132, // Boss->self, 3.0s cast, range 40+R circle, knockback 20
    MassAetheroplasm = 10133, // Boss->players, 5.0s cast, range 6 circle
    PrimordialAether = 10134, // Boss->self, 6.0s cast, single-target
    Ratzon = 10135, // Helper->player, no cast, range 5 circle
    EinSof = 10136, // Helper->self, no cast, range 1 circle, grows
    DischordantCleansingBlack = 10138, // Helper->player, no cast, single-target
    DischordantCleansingWhite = 10140, // Helper->player, no cast, single-target
    InfiniteFire = 10141, // Helper->player, no cast, single-target
    InfiniteIce = 10142, // Helper->player, no cast, single-target
    SouthernStar = 10143, // Helper->self, no cast, range 2 circle
    NorthernStar = 10144, // Helper->self, no cast, range 2 circle
    SouthernStarFail = 10145, // Helper->self, no cast, range 100 circle
    NorthernStarFail = 10146 // Helper->self, no cast, range 100 circle
}

public enum SID : uint
{
    InfiniteFire = 1143, // Helper->player, extra=0x0
    InfiniteIce = 1144 // Helper->player, extra=0x0
}

public enum IconID : uint
{
    MassAetheroplasm = 62, // player
    Ratzon = 70, // player
    SophiaBlack = 77, // player
    SophiaWhite = 78 // player
}

public enum TetherID : uint
{
    PrimordialAether = 74 // Boss->Helper
}

class CitadelBuster(BossModule module) : Components.StandardAOEs(module, AID.CitadelBuster, new AOEShapeRect(43, 3));
class Aetheroplasm(BossModule module) : Components.SingleTargetCast(module, AID.Aetheroplasm);
class CeruleumVent(BossModule module) : Components.RaidwideCast(module, AID.CeruleumVent);
class CeruleumVentKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.CeruleumVent, 20, stopAtWall: true);

class MassAetheroplasm(BossModule module) : Components.StackWithCastTargets(module, AID.MassAetheroplasm, 6, 4)
{
    private readonly EinSof? _circles = module.FindComponent<EinSof>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_circles?.Active != true)
        {
            base.AddAIHints(slot, actor, assignment, hints);
            return;
        }

        foreach (var s in ActiveStacks)
        {
            if (s.Target != actor)
                hints.GoalZones.Add(AIHints.GoalSingleTarget(s.Target.Position, s.Radius - 1, 100));
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), s.Activation, AIHints.PredictedDamageType.Shared);
        }
    }
}

class Ratzon(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Ratzon, AID.Ratzon, 5, 5.1f);

class EinSof(BossModule module) : Components.GenericAOEs(module, AID.EinSof)
{
    private readonly List<(Actor Orb, int Ticks, DateTime Full)> _orbs = [];

    public bool Active => _orbs.Count > 0;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (orb, ticks, full) in _orbs)
        {
            if (ticks < 5)
                yield return new(new AOEShapeCircle(2 * ticks + 1), orb.Position);
            yield return new(new AOEShapeCircle(10), orb.Position, default, ticks < 5 ? full : default);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.EinSof)
            _orbs.Add((actor, 0, WorldState.FutureTime(14)));
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.EinSof && state == 0x00010200)
            _orbs.RemoveAll(o => o.Orb == actor);
    }

    public override void OnActorDestroyed(Actor actor) => _orbs.RemoveAll(o => o.Orb == actor);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            var i = _orbs.FindIndex(o => o.Orb.Position.AlmostEqual(caster.Position, 1));
            if (i >= 0)
                _orbs[i] = _orbs[i] with { Ticks = _orbs[i].Ticks + 1 };
        }
    }
}

class DischordantCleansing(BossModule module) : BossComponent(module)
{
    private Actor? _black;
    private Actor? _white;
    private DateTime _activation;

    private Actor? Partner(Actor actor) => actor == _black ? _white : actor == _white ? _black : null;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Partner(actor) is { } partner)
            hints.Add("Stack with partner!", !actor.Position.InCircle(partner.Position, 1));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Partner(actor) is { } partner)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(partner.Position, 1), _activation);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => Partner(pc) == player ? PlayerPriority.Interesting : PlayerPriority.Irrelevant;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Partner(pc) is { } partner)
        {
            Arena.AddLine(pc.Position, partner.Position, ArenaColor.Safe);
            Arena.AddCircle(partner.Position, 1, ArenaColor.Safe);
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch ((IconID)iconID)
        {
            case IconID.SophiaBlack:
                _black = actor;
                _activation = WorldState.FutureTime(5.1f);
                break;
            case IconID.SophiaWhite:
                _white = actor;
                _activation = WorldState.FutureTime(5.1f);
                break;
        }
    }

    public override void Update()
    {
        if (_activation != default && WorldState.CurrentTime > _activation)
        {
            _black = _white = null;
            _activation = default;
        }
    }
}

class InfiniteStars(BossModule module) : Components.GenericAOEs(module, AID.SouthernStar, "Wrong star!", invertedText: "Stand in your star!")
{
    private Actor? _fire;
    private Actor? _ice;
    private DateTime _activation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var fire = actor.FindStatus(SID.InfiniteFire) != null;
        if (!fire && actor.FindStatus(SID.InfiniteIce) == null)
            yield break;
        if ((fire ? _ice : _fire) is { } wrong)
            yield return new(new AOEShapeCircle(2), wrong.Position, default, _activation);
        if ((fire ? _fire : _ice) is { } right)
            yield return new(new AOEShapeCircle(2), right.Position, default, _activation, ArenaColor.SafeFromAOE, Inverted: true);
    }

    public override void OnActorCreated(Actor actor)
    {
        switch ((OID)actor.OID)
        {
            case OID.SouthernStar:
                _fire = actor;
                _activation = WorldState.FutureTime(7.9f);
                break;
            case OID.NorthernStar:
                _ice = actor;
                _activation = WorldState.FutureTime(7.9f);
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.SouthernStar:
            case AID.SouthernStarFail:
                _fire = null;
                break;
            case AID.NorthernStar:
            case AID.NorthernStarFail:
                _ice = null;
                break;
        }
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if (actor == _fire)
            _fire = null;
        else if (actor == _ice)
            _ice = null;
    }
}

class D112UltimaWarriorStates : StateMachineBuilder
{
    public D112UltimaWarriorStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<CitadelBuster>()
            .ActivateOnEnter<Aetheroplasm>()
            .ActivateOnEnter<CeruleumVent>()
            .ActivateOnEnter<CeruleumVentKnockback>()
            .ActivateOnEnter<EinSof>()
            .ActivateOnEnter<MassAetheroplasm>()
            .ActivateOnEnter<Ratzon>()
            .ActivateOnEnter<DischordantCleansing>()
            .ActivateOnEnter<InfiniteStars>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 285, NameID = 7055)]
public class D112UltimaWarrior(ModuleInit init) : BossModule(init, new(-340, 250), new ArenaBoundsCircle(19.5f));
