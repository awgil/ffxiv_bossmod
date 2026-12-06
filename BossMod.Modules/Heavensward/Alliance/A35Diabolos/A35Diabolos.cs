#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A35Diabolos;

public enum OID : uint
{
    _Gen_Diabolos = 0x19A, // R0.500, x1 (spawn during fight), Helper type
    Boss = 0x1907, // R1.500, x1
    _Gen_Scathach = 0x196D, // R5.000, x1
    _Gen_Deathgate = 0x190A, // R3.200, x0 (spawn during fight)
    _Gen_Lifegate = 0x190C, // R5.440, x0 (spawn during fight)
    _Gen_Diabolos1 = 0x1909, // R1.500, x0 (spawn during fight)
    BossP2 = 0x1908, // R3.000, x0 (spawn during fight)
    _Gen_DiabolicGate = 0x190B, // R3.200, x0 (spawn during fight)
    _Gen_NightHound = 0x190E, // R5.850, x0 (spawn during fight)
    _Gen_Shadowsphere = 0x19AF, // R1.500, x0 (spawn during fight)
}

public enum AID : uint
{
    _AutoAttack_Attack = 7180, // Boss->players, no cast, range 9+R ?-degree cone
    _Weaponskill_Camisado = 7181, // Boss->player, no cast, single-target
    _Ability_Noctoshield = 7183, // Boss->self, no cast, single-target
    _Ability_RuinousOmen = 7184, // Boss->self, 15.0s cast, range 50 circle
    _Ability_RuinousOmen1 = 7185, // _Gen_Diabolos->self, 16.0s cast, range 30 circle
    _Ability_NightTerror = 7187, // Boss->players, no cast, range 10 circle, stack
    _Weaponskill_UltimateTerror = 7186, // Boss->self, 4.0s cast, range 9-19.5 donut
    _Ability_ = 7190, // Boss->self, no cast, single-target
    _Ability_1 = 6907, // _Gen_Diabolos1->_Gen_Scathach, no cast, single-target
    _Ability_2 = 6909, // _Gen_Diabolos1->self, no cast, single-target
    _Weaponskill_DreamShroud = 7601, // BossP2->self, no cast, range 80 circle
    _AutoAttack_Attack1 = 7742, // BossP2->player, no cast, single-target
    _Weaponskill_HollowCamisado = 7193, // BossP2->player, 3.0s cast, single-target
    _Weaponskill_Shadethrust = 7194, // BossP2->location, 3.0s cast, range 40+R width 5 rect
    _Ability_Nox = 7196, // _Gen_Diabolos->location, 5.0s cast, range 10 circle
    _Ability_Nox1 = 7195, // _Gen_Diabolos->location, no cast, range 10 circle
    _Ability_HollowNight = 7197, // BossP2->players, no cast, range 8 circle
    _Ability_Hollowshield = 7198, // BossP2->self, no cast, single-target
    _Ability_VoidCall = 7188, // _Gen_Deathgate->self, 9.0s cast, single-target
    _AutoAttack_Attack2 = 870, // _Gen_NightHound->player, no cast, single-target
    _Ability_PavorInanis = 7199, // BossP2->self, 4.0s cast, range 40 circle
    _Weaponskill_RavenousBite = 7687, // _Gen_NightHound->player, no cast, single-target
    _Ability_HollowNightmare = 7200, // BossP2->self, 4.0s cast, range 50 circle
    _Weaponskill_CriticalGravity = 7767, // _Gen_Shadowsphere->self, no cast, range 8+R circle
    _Ability_ParticleBeam = 7205, // _Gen_Diabolos->location, no cast, range 5 circle
    _Ability_ParticleBeam1 = 7207, // _Gen_Diabolos->location, no cast, range 5 circle
    _Weaponskill_HollowTerror = 7201, // BossP2->self, 4.0s cast, range 6-20 donut
    _Ability_3 = 7192, // BossP2->location, no cast, ???
    _Ability_HollowOmen = 7202, // BossP2->self, 15.0s cast, range 50 circle
    _Ability_HollowOmen1 = 7203, // _Gen_Diabolos->self, 20.0s cast, range 30 circle
    _Ability_DoubleEdge = 7211, // BossP2->self, 3.0s cast, single-target
    _Ability_Blindside = 7208, // BossP2->self, no cast, range 11 90?-degree cone stack
    _Ability_EarthShaker = 7209, // BossP2->self, 4.0s cast, single-target
    _Weaponskill_EarthShaker = 7210, // _Gen_Diabolos->self, no cast, range 60+R ?-degree cone
    _Weaponskill_Nightmare = 7182, // Boss->self, 4.0s cast, range 50 circle
    _Ability_DeepFlow = 7189, // _Gen_DiabolicGate->self, 28.0s cast, range 40 circle
}

public enum SID : uint
{
    _Gen_Noctoshield = 426, // Boss->Boss/_Gen_Diabolos, extra=0x0
    _Gen_DiabolicCurse = 424, // Boss/BossP2->player, extra=0x1/0x2
    _Gen_HPBoost = 586, // none->_Gen_Lifegate, extra=0x1/0x2/0x3/0x4
    _Gen_BlessingOfTheVoid = 777, // none->BossP2, extra=0x0
    _Gen_FleshWound = 264, // BossP2->player, extra=0x0
    _Gen_Hysteria = 296, // BossP2->player, extra=0x0
    _Gen_Invincibility = 325, // none->_Gen_DiabolicGate, extra=0x0
    _Gen_VulnerabilityDown = 929, // BossP2->_Gen_Diabolos/BossP2, extra=0x0
    _Gen_Doom = 910, // BossP2->player, extra=0x0
    _Gen_ShadowLinks = 1147, // BossP2->player, extra=0x3C
    _Gen_KeenEdge = 1145, // BossP2->BossP2, extra=0x0
}

public enum IconID : uint
{
    _Gen_Icon_com_share0c = 62, // player->self
    _Gen_Icon_tracking_lockon01i = 197, // player->self
    _Gen_Icon_m0375trg_a0c = 91, // player->self
    _Gen_Icon_com_share1f = 93, // player->self
    _Gen_Icon_m0117_earth_shake_01s = 40, // player->self
}

class Cleave(BossModule module) : Components.Cleave(module, AID._AutoAttack_Attack, new AOEShapeCone(10.5f, 45.Degrees()), (uint)OID.Boss, activeWhileCasting: false);
class Nightmare(BossModule module) : Components.CastGaze(module, AID._Weaponskill_Nightmare);
class Deathgate(BossModule module) : Components.Adds(module, (uint)OID._Gen_Deathgate, 1, true);
class RuinousOmen(BossModule module) : Components.RaidwideCast(module, AID._Ability_RuinousOmen1);
class NightTerror(BossModule module) : Components.StackWithIcon(module, (uint)IconID._Gen_Icon_com_share0c, AID._Ability_NightTerror, 10, 5.1f);
class UltimateTerror(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_UltimateTerror, new AOEShapeDonut(9, 19.5f));
class Lifegate(BossModule module) : Components.Adds(module, (uint)OID._Gen_Lifegate);

class DreamShroud(BossModule module) : Components.RaidwideInstant(module, AID._Weaponskill_DreamShroud, 6.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);

        if ((AID)spell.Action.ID == AID._Ability_2)
            Activation = WorldState.FutureTime(Delay);
    }
}
class HollowCamisado(BossModule module) : Components.SingleTargetCast(module, AID._Weaponskill_HollowCamisado);
class Shadethrust(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Shadethrust, new AOEShapeRect(43, 2.5f));
class Nox(BossModule module) : Components.StandardChasingAOEs(module, new AOEShapeCircle(10), AID._Ability_Nox, AID._Ability_Nox1, 4.5f, 1.1f, 6);

class HollowNightGaze(BossModule module) : Components.GenericGaze(module, AID._Ability_HollowNight)
{
    DateTime _activation;
    readonly List<Actor> _targets = [];

    public override IEnumerable<Eye> ActiveEyes(int slot, Actor actor) => _targets.Select(t => new Eye(t.Position, _activation, Range: 8));

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID._Gen_Icon_m0375trg_a0c)
        {
            _activation = WorldState.FutureTime(5.5f);
            _targets.Add(actor);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            _targets.Clear();
            _activation = default;
        }
    }

    public override void Update()
    {
        _targets.RemoveAll(t => t.IsDead);
    }
}
class HollowNight(BossModule module) : Components.StackWithIcon(module, (uint)IconID._Gen_Icon_m0375trg_a0c, AID._Ability_HollowNight, 8, 5.5f)
{
    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        base.OnEventIcon(actor, iconID, targetID);

        foreach (ref var stack in Stacks.AsSpan())
            stack.ForbiddenPlayers |= Module.FindComponent<Nox>()?.ExcludedTargets ?? default;
    }
}

class DiabolicGate(BossModule module) : Components.Adds(module, (uint)OID._Gen_DiabolicGate);
class Invincibility(BossModule module) : Components.InvincibleStatus(module, (uint)SID._Gen_Invincibility);

class Doom(BossModule module) : Components.CleanseHint(module, (uint)SID._Gen_Doom, hint: "Cleanse dooms!");

class NightHound(BossModule module) : Components.Adds(module, (uint)OID._Gen_NightHound, forbidDots: true);
class PavorInanis(BossModule module) : Components.RaidwideCast(module, AID._Ability_PavorInanis);
class HollowNightmare(BossModule module) : Components.CastGaze(module, AID._Ability_HollowNightmare, range: 50);

class Shadowsphere(BossModule module) : Components.Voidzone(module, 2, OID._Gen_Shadowsphere, moveHintLength: 10)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID._Weaponskill_CriticalGravity)
            RemoveSource(caster);
    }
}

class ParticleBeam(BossModule module) : Components.GenericTowers(module, AID._Ability_ParticleBeam)
{
    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID is 0x1EA24E or 0x1EA24F)
            Towers.Add(new(actor.Position, 5, minSoakers: actor.OID == 0x1EA24E ? 1 : 4, maxSoakers: 8, activation: WorldState.FutureTime(9.8f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID._Ability_ParticleBeam or AID._Ability_ParticleBeam1)
            Towers.RemoveAll(p => p.Position.AlmostEqual(caster.Position, 1));
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if (actor.OID is 0x1EA24E or 0x1EA24F)
            Towers.RemoveAll(p => p.Position.AlmostEqual(actor.Position, 1));
    }
}

class HollowTerror(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_HollowTerror, new AOEShapeDonut(6, 20));
class HollowOmen(BossModule module) : Components.RaidwideCast(module, AID._Ability_HollowOmen1);
class Blindside(BossModule module) : Components.UntelegraphedBait(module, AID._Ability_Blindside)
{
    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID._Gen_Icon_com_share1f && Module.Enemies(OID.BossP2) is [var boss, ..])
            CurrentBaits.Add(new(boss.Position, BitMask.Build(Raid.FindSlot(actor.InstanceID)), new AOEShapeCone(11, 45.Degrees()), WorldState.FutureTime(4.8f), stackSize: 8, type: AIHints.PredictedDamageType.Shared));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
            CurrentBaits.Clear();
    }
}
class EarthShaker(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeCone(60, 15.Degrees()), (uint)IconID._Gen_Icon_m0117_earth_shake_01s, AID._Weaponskill_EarthShaker, 4.8f)
{
    public override Actor? BaitSource(Actor target) => Module.Enemies(OID.BossP2).FirstOrDefault();
}

class A35DiabolosStates : StateMachineBuilder
{
    public A35DiabolosStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Cleave>()
            .ActivateOnEnter<Nightmare>()
            .ActivateOnEnter<Deathgate>()
            .ActivateOnEnter<RuinousOmen>()
            .ActivateOnEnter<NightTerror>()
            .ActivateOnEnter<UltimateTerror>()
            .ActivateOnEnter<Lifegate>()
            .ActivateOnEnter<DreamShroud>()
            .ActivateOnEnter<HollowCamisado>()
            .ActivateOnEnter<Shadethrust>()
            .ActivateOnEnter<Nox>()
            .ActivateOnEnter<HollowNightGaze>()
            .ActivateOnEnter<HollowNight>()
            .ActivateOnEnter<DiabolicGate>()
            .ActivateOnEnter<Invincibility>()
            .ActivateOnEnter<NightHound>()
            .ActivateOnEnter<PavorInanis>()
            .ActivateOnEnter<HollowNightmare>()
            .ActivateOnEnter<Shadowsphere>()
            .ActivateOnEnter<ParticleBeam>()
            .ActivateOnEnter<Doom>()
            .ActivateOnEnter<HollowTerror>()
            .ActivateOnEnter<HollowOmen>()
            .ActivateOnEnter<Blindside>()
            .ActivateOnEnter<EarthShaker>()
            .Raw.Update = () => module.Enemies(OID.BossP2).Any(b => b.IsDead);
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 2564)]
public class A35Diabolos(ModuleInit init) : BossModule(init, new(-350, -445), new ArenaBoundsCircle(29.5f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        base.DrawEnemies(pcSlot, pc);

        Arena.Actors(Enemies(OID.BossP2), ArenaColor.Enemy);
    }
}

