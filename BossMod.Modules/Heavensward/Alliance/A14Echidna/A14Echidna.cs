#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A14Echidna;

public enum OID : uint
{
    Boss = 0x13F3, // R5.000, x1
    _Gen_Echidna = 0x1B2, // R0.500, x14, mixed types
    _Gen_Echidna1 = 0x13F4, // R2.400, x0 (spawn during fight)
    _Gen_Sinister = 0x13F5, // R2.400, x0 (spawn during fight)
    _Gen_Dexter = 0x1464, // R2.400, x0 (spawn during fight)
    _Gen_Bloodguard = 0x13F6, // R2.000, x0 (spawn during fight)
}

public enum AID : uint
{
    _AutoAttack_Attack = 870, // Boss/13F6->player, no cast, single-target
    _Ability_SickleStrike = 5153, // Boss->player, 3.5s cast, single-target
    _Ability_NemesisBurst = 5145, // Boss->self, no cast, range 6+R circle
    _Ability_DemonicDescent = 5146, // Boss->self, no cast, range 10 circle
    _Ability_AbyssalReaper = 5144, // Boss->self, 4.0s cast, range 14 circle
    _AutoAttack_Attack1 = 5148, // 13F4->player, no cast, range 8+R 90?-degree cone
    _AutoAttack_Attack2 = 1207, // 13F5/1464->self, no cast, range 6+R 90?-degree cone
    _Ability_SerpentineStrike = 5150, // 13F5/1464->self, 3.0s cast, range 20 circle
    _Ability_ = 5151, // 1B2->1B2, no cast, single-target
    _Ability_Gehenna = 5152, // Boss->self, no cast, range 100 circle
    _Ability_Petrifaction = 5154, // Boss->self, 3.0s cast, range 100 circle
    _Ability_BloodyHarvest = 5147, // 1B2->location, 4.0s cast, range 12 circle
    _Ability_SickleSlash = 5142, // Boss->self, 4.0s cast, single-target
    _Ability_SickleSlash1 = 5341, // _Gen_Echidna->self, 4.0s cast, range 18+R width 60 rect
    _Ability_SickleSlash2 = 5143, // _Gen_Echidna->self, 4.0s cast, range 18+R width 60 rect
    _Weaponskill_Deathstrike = 5195, // _Gen_Bloodguard->self, 3.0s cast, range 60+R width 6 rect
}

public enum SID : uint
{
    _Gen_VulnerabilityUp = 202, // Boss/1B2->player, extra=0x1/0x2/0x3/0x4
    _Gen_VulnerabilityDown = 406, // none->13F5/1464, extra=0x2/0x1
    _Gen_MagicVulnerabilityUp = 60, // 13F5/1464->player, extra=0x0
    _Gen_Petrification = 610, // Boss->player, extra=0x0
}

public enum IconID : uint
{
    _Gen_Icon_m0284trg0m = 63, // player->self
}

class SickleStrike(BossModule module) : Components.SingleTargetCast(module, AID._Ability_SickleStrike);
class AbyssalReaper(BossModule module) : Components.StandardAOEs(module, AID._Ability_AbyssalReaper, 14);
class Petrifaction(BossModule module) : Components.CastGaze(module, AID._Ability_Petrifaction);
class BloodyHarvest(BossModule module) : Components.StandardAOEs(module, AID._Ability_BloodyHarvest, 12);
class SickleSlash(BossModule module) : Components.GroupedAOEs(module, [AID._Ability_SickleSlash1, AID._Ability_SickleSlash2], new AOEShapeRect(18.5f, 30));
class Adds(BossModule module) : Components.AddsMulti(module, [OID._Gen_Echidna1, OID._Gen_Sinister, OID._Gen_Dexter]);
class SmallAuto1(BossModule module) : Components.Cleave(module, AID._AutoAttack_Attack1, new AOEShapeCone(10.4f, 45.Degrees()), (uint)OID._Gen_Echidna1);
class SmallAuto2(BossModule module) : Components.Cleave(module, AID._AutoAttack_Attack2, new AOEShapeCone(8.4f, 45.Degrees()), (uint)OID._Gen_Sinister);
class SmallAuto3(BossModule module) : Components.Cleave(module, AID._AutoAttack_Attack2, new AOEShapeCone(8.4f, 45.Degrees()), (uint)OID._Gen_Dexter);

class A14EchidnaStates : StateMachineBuilder
{
    public A14EchidnaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SickleStrike>()
            .ActivateOnEnter<AbyssalReaper>()
            .ActivateOnEnter<Petrifaction>()
            .ActivateOnEnter<BloodyHarvest>()
            .ActivateOnEnter<SickleSlash>()
            .ActivateOnEnter<Adds>()
            .ActivateOnEnter<SmallAuto1>()
            .ActivateOnEnter<SmallAuto2>()
            .ActivateOnEnter<SmallAuto3>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4631)]
public class A14Echidna(ModuleInit init) : BossModule(init, new(288, -126), new ArenaBoundsCircle(29.5f));

