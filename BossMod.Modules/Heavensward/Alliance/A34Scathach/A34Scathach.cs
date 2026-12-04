namespace BossMod.Heavensward.Alliance.A34Scathach;

public enum OID : uint
{
    Boss = 0x194F,
    Helper = 0x233C,
}

class A34ScathachStates : StateMachineBuilder
{
    public A34ScathachStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 5515)]
public class A34Scathach(ModuleInit init) : BossModule(init, new(0, -50), new ArenaBoundsCircle(29.5f));

