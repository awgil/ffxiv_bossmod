namespace BossMod.Heavensward.Alliance.A21ArachneEve;

public enum OID : uint
{
    Boss = 0x1637,
    Helper = 0x233C,
}

class A21ArachneEveStates : StateMachineBuilder
{
    public A21ArachneEveStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 168, NameID = 4871)]
public class A21ArachneEve(ModuleInit init) : BossModule(init, new(16, -55), new ArenaBoundsCircle(29.5f))
{
    public static readonly RelSimplifiedComplexPolygon Web = Utils.LoadResource<RelSimplifiedComplexPolygon>("BossMod.Heavensward.Alliance.A21ArachneEve.Web.json");
}
