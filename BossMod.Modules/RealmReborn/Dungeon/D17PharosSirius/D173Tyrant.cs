namespace BossMod.RealmReborn.Dungeon.D17PharosSirius.D173Tyrant;

public enum OID : uint
{
    Boss = 0x918,
    ZombieSailor = 0x91A, // R0.750
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    AutoAttackSailor = 872, // ZombieSailor->player, no cast, single-target
    Wallop = 1670, // ZombieSailor->self, no cast, range 3+R width 3 rect
    AeroBlast = 1672, // Boss->self, 3.0s cast, range 40+R circle
    Whipcrack = 1673, // Boss->self, no cast, range 4+R width 3 rect
    Bombination = 1674, // Boss->self, 3.0s cast, range 6+R circle
}

public enum SID : uint
{
    Windburn = 269, // Boss->player, extra=0x0
}

class AeroBlast(BossModule module) : Components.RaidwideCast(module, AID.AeroBlast);
class Bombination(BossModule module) : Components.StandardAOEs(module, AID.Bombination, 10);
class ZombieSailor(BossModule module) : Components.Adds(module, (uint)OID.ZombieSailor, 1);

class D173TyrantStates : StateMachineBuilder
{
    public D173TyrantStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<AeroBlast>()
            .ActivateOnEnter<Bombination>()
            .ActivateOnEnter<ZombieSailor>();
    }
}

[ModuleInfo(Contributors = "wen & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 17, NameID = 2264)]
public class D173Tyrant(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsCircle(19.5f));
