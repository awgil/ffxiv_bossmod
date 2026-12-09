namespace BossMod.Heavensward.Alliance.A13Cuchulainn;

public enum OID : uint
{
    Boss = 0x1413,
    Helper = 0x233C,
}

class A13CuchulainnStates : StateMachineBuilder
{
    public A13CuchulainnStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4626)]
public class A13Cuchulainn(ModuleInit init) : BossModule(init, new(288, 138.69191f), new ArenaBoundsCircle(29.5f));

