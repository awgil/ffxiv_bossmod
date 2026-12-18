#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A33ProtoUltima;

public enum OID : uint
{
    _Gen_ProtoUltima = 0x196A, // R0.500, x15 (spawn during fight), mixed types
    Boss = 0x1967, // R6.000, x1
    _Gen_ProtoUltima1 = 0x196C, // R1.500, x0 (spawn during fight)
    _Gen_AllaganDreadnaught = 0x196B, // R3.000, x0 (spawn during fight)
    _Gen_ProtoBit = 0x1968, // R0.600, x0 (spawn during fight)
    _Gen_AetherCollector = 0x1969, // R1.000, x0 (spawn during fight)
}

public enum AID : uint
{
    _AutoAttack_Attack = 7573, // Boss->players, no cast, range 2 circle
    _Weaponskill_AetherBend = 7577, // Boss->self, no cast, range 8+R circle
    _Weaponskill_AetherochemicalLaser = 7574, // Boss->self, 3.3s cast, range 65+R width 8 rect
    _Weaponskill_AetherochemicalLaser1 = 7576, // Boss->self, 3.0s cast, range 65+R width 8 rect
    _Weaponskill_AetherochemicalLaser2 = 7575, // Boss->self, 3.0s cast, range 65+R width 8 rect
    _Weaponskill_AetherochemicalFlare = 7762, // Boss->self, 5.0s cast, range 40+R circle
    _Weaponskill_DiffractiveLaser = 7594, // Boss->self, no cast, range 12+R ?-degree cone
    _Weaponskill_ = 7584, // Boss->self, no cast, single-target
    _Weaponskill_1 = 7596, // 196C->self, no cast, range 8 circle
    _Weaponskill_Eikonizer = 7597, // 196A->self, no cast, range 40 circle
    _Weaponskill_AetherialPool = 7587, // 196A->self, 3.5s cast, range 32 circle
    _Weaponskill_FlareStar = 7588, // 196A->self, 7.0s cast, range 31+R circle
    _Weaponskill_2 = 7586, // Boss->self, no cast, single-target
    _Weaponskill_CitadelBuster = 7579, // Boss->self, no cast, range 65+R width 10 rect
    _Weaponskill_CitadelBuster1 = 7595, // 196A->self, 2.5s cast, range 65+R width 10 rect
    _AutoAttack_Attack1 = 872, // 196B->player, no cast, single-target
    _Weaponskill_Touchdown = 7580, // Boss->self, no cast, range 6+R circle
    _Weaponskill_Rotoswipe = 4556, // 196B->self, 3.0s cast, range 8+R 120-degree cone
    _Weaponskill_WreckingBall = 4557, // 196B->location, 4.0s cast, range 8 circle
    _Weaponskill_Supernova = 7581, // Boss->self, 6.0s cast, range 40+R circle
    _Weaponskill_LightPillar = 7578, // Boss->self, no cast, single-target
    _Weaponskill_3 = 7585, // Boss->self, no cast, single-target
    _Weaponskill_AetherialAbsorbption = 7590, // 1969->Boss, no cast, single-target
    _Weaponskill_Supernova1 = 7593, // Boss->self, 60.0s cast, range 40+R circle
}

public enum SID : uint
{
    _Gen_Slow = 9, // Boss->player, extra=0x0
    _Gen_Weakness = 43, // none->player, extra=0x0
    _Gen_Transcendent = 418, // none->player, extra=0x0
}

public enum IconID : uint
{
    _Gen_Icon_tracking_lockon01i = 197, // player->self
    _Gen_Icon_com_share0c = 62, // 196C->self
}

public enum TetherID : uint
{
    _Gen_Tether_chn_nomal01f = 12, // 1969->Boss
}

class AetherochemicalLaser(BossModule module) : Components.GroupedAOEs(module, [AID._Weaponskill_AetherochemicalLaser, AID._Weaponskill_AetherochemicalLaser1, AID._Weaponskill_AetherochemicalLaser2], new AOEShapeRect(65, 4));
class AetherochemicalFlare(BossModule module) : Components.RaidwideCast(module, AID._Weaponskill_AetherochemicalFlare);

class Eikonizer(BossModule module) : Components.StackWithIcon(module, (uint)IconID._Gen_Icon_com_share0c, AID._Weaponskill_Eikonizer, 8, 5.7f);

class AetherialPool(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_AetherialPool, new AOEShapeDonut(21.9f, 40));
class FlareStar(BossModule module) : Components.ProximityAOEs(module, AID._Weaponskill_FlareStar, 20);

class CitadelBuster(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_CitadelBuster1, new AOEShapeRect(65, 5));

class AllaganDreadnaught(BossModule module) : Components.Adds(module, (uint)OID._Gen_AllaganDreadnaught, forbidDots: true);
class ProtoBit(BossModule module) : Components.Adds(module, (uint)OID._Gen_ProtoBit, forbidDots: true);
class AetherCollector(BossModule module) : Components.Adds(module, (uint)OID._Gen_AetherCollector, forbidDots: true);
class Rotoswipe(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Rotoswipe, new AOEShapeCone(11, 60.Degrees()));
class WreckingBall(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_WreckingBall, 8);
class Supernova(BossModule module) : Components.RaidwideCast(module, AID._Weaponskill_Supernova);
class SupernovaEnrage(BossModule module) : Components.CastHint(module, AID._Weaponskill_Supernova1, "Enrage!", true);

class A33ProtoUltimaStates : StateMachineBuilder
{
    public A33ProtoUltimaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<AetherochemicalLaser>()
            .ActivateOnEnter<AetherochemicalFlare>()
            .ActivateOnEnter<Eikonizer>()
            .ActivateOnEnter<AetherialPool>()
            .ActivateOnEnter<FlareStar>()
            .ActivateOnEnter<CitadelBuster>()
            .ActivateOnEnter<AllaganDreadnaught>()
            .ActivateOnEnter<ProtoBit>()
            .ActivateOnEnter<AetherCollector>()
            .ActivateOnEnter<Rotoswipe>()
            .ActivateOnEnter<WreckingBall>()
            .ActivateOnEnter<Supernova>()
            .ActivateOnEnter<SupernovaEnrage>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 3780)]
public class A33ProtoUltima(ModuleInit init) : BossModule(init, new(-350, -50), new ArenaBoundsCircle(29.5f));

