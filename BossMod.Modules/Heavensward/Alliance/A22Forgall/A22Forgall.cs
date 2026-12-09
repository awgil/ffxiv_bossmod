namespace BossMod.Heavensward.Alliance.A22Forgall;

public enum OID : uint
{
    Boss = 0x1627,
    Helper = 0x233C,
}

class A22ForgallStates : StateMachineBuilder
{
    public A22ForgallStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 168, NameID = 4878)]
public class A22Forgall(ModuleInit init) : BossModule(init, new(-300, -416.4948f), new ArenaBoundsCircle(29.5f));

