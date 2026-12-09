namespace BossMod.Heavensward.Alliance.A25Calofisteri;

public enum OID : uint
{
    Boss = 0x1661,
    Helper = 0x233C,
}

class A25CalofisteriStates : StateMachineBuilder
{
    public A25CalofisteriStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 168, NameID = 4897)]
public class A25Calofisteri(ModuleInit init) : BossModule(init, new(-300, -34), new ArenaBoundsCircle(29.5f));

