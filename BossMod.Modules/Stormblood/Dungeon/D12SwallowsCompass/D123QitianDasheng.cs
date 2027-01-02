namespace BossMod.Stormblood.Dungeon.D12SwallowsCompass.D123QitianDasheng;

public enum OID : uint
{
    Boss = 0x21D9, // R2.400, x1
    ShadowOfTheSage = 0x21DA, // R2.400, x0 (spawn during fight)
    ServantOfTheSage = 0x2232, // R1.050, x0 (spawn during fight)
    Helper = 0x18D6 // R0.500, x37, Helper type
}

public enum AID : uint
{
    AutoAttackAdd = 870, // ServantOfTheSage->player, no cast, single-target
    AutoAttack = 871, // Boss/ShadowOfTheSage->player, no cast, single-target
    TheShortEnd = 11174, // Boss->player, 3.0s cast, single-target
    TheLongEnd = 11175, // Boss->self, no cast, range 60+R width 6 rect, knockback 20
    BothEndsOut = 11176, // Boss->self, 6.0s cast, range 8 circle, knockback 30
    BothEndsIn = 11177, // Boss->self, 6.0s cast, range 6-30 donut
    MountHuaguo = 11178, // Boss->self, 3.0s cast, range 60+R circle
    FiveFingeredPunishment = 11179, // Boss->players, 5.0s cast, range 6 circle
    Teleport = 11180, // Boss/ShadowOfTheSage->location, no cast, single-target
    TheLongEndShadow = 11181, // ShadowOfTheSage->self, no cast, range 40+R width 6 rect
    BothEndsOutShadow = 11182, // ShadowOfTheSage->self, 7.0s cast, range 8 circle, knockback 30
    BothEndsInShadow = 11183, // ShadowOfTheSage->self, 7.0s cast, range 6-30 donut
    FiveFingeredPunishmentShadow = 11184, // ShadowOfTheSage->players, 5.0s cast, range 6 circle
    SecondHeaven = 11185, // Boss->self, 4.0s cast, range 40+R circle
    SplittingHairs = 11186, // Boss->self, 4.0s cast, single-target
    SplittingHairsShadow = 11187, // ShadowOfTheSage->self, 10.0s cast, single-target
    EqualOfHeaven = 11188, // Helper->location, 3.0s cast, range 4 circle
    SummonServants = 11463, // Boss->self, no cast, single-target
    TheShortEndShadow = 11527, // ShadowOfTheSage->player, 3.0s cast, single-target
    MountHuaguoShadow = 11528 // ShadowOfTheSage->self, 3.0s cast, range 60+R circle
}

public enum IconID : uint
{
    FiveFingeredPunishment = 62 // player
}

public enum TetherID : uint
{
    TheLongEnd = 41 // Boss/ShadowOfTheSage->player
}

class TheShortEnd(BossModule module) : Components.SingleTargetCast(module, AID.TheShortEnd);
class TheShortEndShadow(BossModule module) : Components.SingleTargetCast(module, AID.TheShortEndShadow);
class MountHuaguo(BossModule module) : Components.RaidwideCast(module, AID.MountHuaguo);
class MountHuaguoShadow(BossModule module) : Components.RaidwideCast(module, AID.MountHuaguoShadow);
class SecondHeaven(BossModule module) : Components.RaidwideCast(module, AID.SecondHeaven);
class BothEndsOut(BossModule module) : Components.GroupedAOEs(module, [AID.BothEndsOut, AID.BothEndsOutShadow], new AOEShapeCircle(8));
class BothEndsIn(BossModule module) : Components.GroupedAOEs(module, [AID.BothEndsIn, AID.BothEndsInShadow], new AOEShapeDonut(6, 30));
class FiveFingeredPunishment(BossModule module) : Components.StackWithCastTargets(module, AID.FiveFingeredPunishment, 6, 4);
class FiveFingeredPunishmentShadow(BossModule module) : Components.StackWithCastTargets(module, AID.FiveFingeredPunishmentShadow, 6, 4);
class EqualOfHeaven(BossModule module) : Components.StandardAOEs(module, AID.EqualOfHeaven, 4);
class ServantOfTheSage(BossModule module) : Components.Adds(module, (uint)OID.ServantOfTheSage, 1);
class ShadowOfTheSage(BossModule module) : Components.Adds(module, (uint)OID.ShadowOfTheSage);
class TheLongEnd(BossModule module) : Components.BaitAwayTethers(module, new AOEShapeRect(62.4f, 3), (uint)TetherID.TheLongEnd);

class TheLongEndKnockback(BossModule module) : Components.Knockback(module, AID.TheLongEnd)
{
    private Actor? _target;
    private DateTime _activation;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (_target != null)
            yield return new(Module.PrimaryActor.Position, 20, _activation, actor == _target ? null : new AOEShapeRect(62.4f, 3), Module.PrimaryActor.AngleTo(_target));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor == _target && !IsImmune(slot, _activation))
        {
            var toCenter = Module.Center - Module.PrimaryActor.Position;
            if (toCenter.LengthSq() > 4)
                hints.AddForbiddenZone(ShapeDistance.Cone(Module.PrimaryActor.Position, 60, Angle.FromDirection(toCenter), 45.Degrees()).Inverted(), _activation);
        }
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.TheLongEnd && source == Module.PrimaryActor)
        {
            _target = WorldState.Actors.Find(tether.Target);
            _activation = WorldState.FutureTime(5);
        }
    }

    public override void OnUntethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.TheLongEnd && source == Module.PrimaryActor)
            _target = null;
    }
}

class D123QitianDashengStates : StateMachineBuilder
{
    public D123QitianDashengStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TheShortEnd>()
            .ActivateOnEnter<TheShortEndShadow>()
            .ActivateOnEnter<MountHuaguo>()
            .ActivateOnEnter<MountHuaguoShadow>()
            .ActivateOnEnter<SecondHeaven>()
            .ActivateOnEnter<BothEndsOut>()
            .ActivateOnEnter<BothEndsIn>()
            .ActivateOnEnter<FiveFingeredPunishment>()
            .ActivateOnEnter<FiveFingeredPunishmentShadow>()
            .ActivateOnEnter<EqualOfHeaven>()
            .ActivateOnEnter<ServantOfTheSage>()
            .ActivateOnEnter<ShadowOfTheSage>()
            .ActivateOnEnter<TheLongEnd>()
            .ActivateOnEnter<TheLongEndKnockback>()
            .Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed && module.Enemies(OID.ShadowOfTheSage).All(a => a.IsDeadOrDestroyed);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 536, NameID = 7203)]
public class D123QitianDasheng(ModuleInit init) : BossModule(init, new(15, -245), new ArenaBoundsCircle(19.5f));
