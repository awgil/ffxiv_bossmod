#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A12Sawtooth;

public enum OID : uint
{
    Boss = 0x13EF, // R6.000, x1
    _Gen_Sawtooth1 = 0x13F0, // R7.500, x0 (spawn during fight), Helper type
    _Gen_Irminsul = 0x13F1, // R9.000, x1
    _Gen_ArkKed = 0x13F2, // R1.500, x0 (spawn during fight)
    _Gen_Sawtooth = 0x1B2, // R0.500, x6 (spawn during fight), mixed types
}

public enum AID : uint
{
    _AutoAttack_Attack = 5207, // Boss->players, no cast, range 6+R ?-degree cone
    _AutoAttack_Attack1 = 5210, // 13F1->player, no cast, single-target
    _Ability_MeanThrash = 5209, // Boss->self, 2.5s cast, range 6+R 120-degree cone
    _Ability_VoidWard = 5204, // 1B2->Boss, no cast, single-target
    _Ability_VoidWall = 5203, // 1B2->13F1, no cast, single-target
    _Ability_ = 5173, // Boss->13F1, no cast, single-target
    _Ability_1 = 5339, // Boss->self, no cast, single-target
    _Ability_MucusBomb = 5205, // 1B2->players, no cast, range 12 ???
    _Ability_MucusSpray = 5206, // Boss->self, 3.0s cast, single-target
    _Ability_MucusSpray1 = 5472, // 1B2->self, no cast, range 6-20 donut
    _Ability_ShockwaveStomp = 5213, // Boss->self, 15.0s cast, range 100 ???
    _AutoAttack_Attack2 = 878, // 13F2->player, no cast, single-target
    _Ability_Ambush = 5172, // 13F0->self, 3.5s cast, range 9 circle
    _Ability_2 = 5332, // Boss->self, no cast, single-target
    _Ability_PulseOfTheVoid = 5211, // 13F1->self, no cast, range 18 circle
    _Ability_3 = 5368, // 1B2->self, no cast, single-target
}

public enum SID : uint
{
    _Gen_MagicResistance = 942, // none->1B2/Boss/13F0, extra=0x0
    _Gen_RangedResistance = 941, // none->13F1, extra=0x0
    _Gen_Seized = 961, // 1B2->player, extra=0x0
    _Gen_Invincibility = 325, // 13F1->13F1, extra=0x0
    _Gen_Weakness = 43, // none->player, extra=0x0
    _Gen_Transcendent = 418, // none->player, extra=0x0
    _Gen_Devoured = 421, // 13F0->player, extra=0x0
    _Gen_Poison = 18, // 13F1->player, extra=0x0
    _Gen_UnwillingHost = 937, // none->player, extra=0xA
    _Gen_VulnerabilityUp = 806, // none->1B2/Boss, extra=0x1
}

public enum IconID : uint
{
    _Gen_Icon_m0070_c_t0c = 60, // player->self
}

public enum TetherID : uint
{
    _Gen_Tether_chn_m0070_1c = 44, // player->player
}

class SawtoothAuto(BossModule module) : Components.Cleave(module, AID._AutoAttack_Attack, new AOEShapeCone(12, 45.Degrees()), (uint)OID.Boss, activeWhileCasting: false);
class MeanThrash(BossModule module) : Components.StandardAOEs(module, AID._Ability_MeanThrash, new AOEShapeCone(12, 60.Degrees()));
class Invincibility(BossModule module) : Components.InvincibleStatus(module, (uint)SID._Gen_Invincibility);
class MagicResistance(BossModule module) : Components.InvincibleStatus(module, (uint)SID._Gen_MagicResistance)
{
    protected override IEnumerable<Actor> ForbiddenTargets(int slot, Actor actor) => actor.Class.GetClassCategory() is ClassCategory.Healer or ClassCategory.Caster ? base.ForbiddenTargets(slot, actor) : [];
}
class RangedResistance(BossModule module) : Components.InvincibleStatus(module, (uint)SID._Gen_RangedResistance)
{
    protected override IEnumerable<Actor> ForbiddenTargets(int slot, Actor actor) => actor.Class.GetClassCategory() == ClassCategory.PhysRanged ? base.ForbiddenTargets(slot, actor) : [];
}

class MucusBomb(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID._Gen_Icon_m0070_c_t0c, AID._Ability_MucusBomb, 12, 5.1f);

class MucusSpray(BossModule module) : Components.GenericAOEs(module, AID._Ability_MucusSpray1)
{
    AOEInstance? _predicted;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_predicted);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID._Ability_MucusSpray)
            _predicted = new(new AOEShapeDonut(6, 20), caster.Position, default, Module.CastFinishAt(spell, 2.3f));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
            _predicted = null;
    }
}

class Seized(BossModule module) : BossComponent(module)
{
    readonly List<(Actor From, Actor To)> Tethers = [];

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID == TetherID._Gen_Tether_chn_m0070_1c && WorldState.Actors.Find(tether.Target) is { } target)
            Tethers.Add((source, target));
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID == TetherID._Gen_Tether_chn_m0070_1c)
        {
            var t0 = tether.Target;
            Tethers.RemoveAll(t => t.From.InstanceID == source.InstanceID && t.To.InstanceID == t0);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (from, to) in Tethers)
        {
            if (Arena.Config.ShowOutlinesAndShadows)
                Arena.AddLine(from.Position, to.Position, 0xFF000000, 2);
            Arena.AddLine(from.Position, to.Position, ArenaColor.Danger);
        }
    }
}

class ShockwaveStomp(BossModule module) : Components.CastLineOfSightAOE(module, AID._Ability_ShockwaveStomp, 100, false)
{
    public override IEnumerable<Actor> BlockerActors() => Module.Enemies(OID._Gen_Irminsul);
}

class ArkKed(BossModule module) : Components.Adds(module, (uint)OID._Gen_ArkKed, forbidDots: true);
class Ambush(BossModule module) : Components.StandardAOEs(module, AID._Ability_Ambush, 9);

class A12SawtoothStates : StateMachineBuilder
{
    public A12SawtoothStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SawtoothAuto>()
            .ActivateOnEnter<MeanThrash>()
            .ActivateOnEnter<Invincibility>()
            .ActivateOnEnter<MagicResistance>()
            .ActivateOnEnter<RangedResistance>()
            .ActivateOnEnter<MucusBomb>()
            .ActivateOnEnter<MucusSpray>()
            .ActivateOnEnter<Seized>()
            .ActivateOnEnter<ShockwaveStomp>()
            .ActivateOnEnter<ArkKed>()
            .ActivateOnEnter<Ambush>()
            .Raw.Update = () => module.PrimaryActor.IsDead && module.Enemies(OID._Gen_Irminsul).Any(i => i.IsDead);
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4624, BitmapType = BossModuleInfo.BitmapType.Enabled)]
public class A12Sawtooth(ModuleInit init) : BossModule(init, new(0, 130), CustomBounds)
{
    public static readonly ArenaBounds CustomBounds = MakeBounds();

    static ArenaBoundsCustom MakeBounds()
    {
        var outside = CurveApprox.Circle(39.5f, 1 / 90f);
        var inside = CurveApprox.Circle(8, 1 / 90f);
        return new(39.5f, new PolygonClipper().Difference(new(outside), new(inside)));
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        base.DrawEnemies(pcSlot, pc);

        foreach (var en in Enemies(OID._Gen_Irminsul))
            if (!en.IsDead)
                Arena.ActorInsideBounds(en.Position, en.Rotation, ArenaColor.Enemy);
    }
}

