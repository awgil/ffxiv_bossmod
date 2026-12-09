namespace BossMod.Heavensward.Alliance.A14Echidna;

public enum OID : uint
{
    Boss = 0x13F3,
    Helper = 0x233C,
}

class A14EchidnaStates : StateMachineBuilder
{
    public A14EchidnaStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4631)]
public class A14Echidna(ModuleInit init) : BossModule(init, new(288, -126), new ArenaBoundsCircle(29.5f));

