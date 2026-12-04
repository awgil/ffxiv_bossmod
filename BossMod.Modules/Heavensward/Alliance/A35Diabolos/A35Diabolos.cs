namespace BossMod.Heavensward.Alliance.A35Diabolos;

public enum OID : uint
{
    Boss = 0x1907,
    BossP2 = 0x1908,
    Helper = 0x233C,
}

class A35DiabolosStates : StateMachineBuilder
{
    public A35DiabolosStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .Raw.Update = () => module.Enemies(OID.BossP2) is [{ IsDead: true }, ..];
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 2564)]
public class A35Diabolos(ModuleInit init) : BossModule(init, new(-350, -445), new ArenaBoundsCircle(29.5f));

