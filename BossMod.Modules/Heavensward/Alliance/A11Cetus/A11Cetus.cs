namespace BossMod.Heavensward.Alliance.A11Cetus;

public enum OID : uint
{
    Boss = 0x13F7,
    Helper = 0x233C,
}

class A11CetusStates : StateMachineBuilder
{
    public A11CetusStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

// electric whorl inner is exactly boss hitbox
[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4613)]
public class A11Cetus(ModuleInit init) : BossModule(init, new(-288, 0), new ArenaBoundsCircle(29.5f));

