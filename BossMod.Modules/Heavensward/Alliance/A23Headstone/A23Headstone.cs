namespace BossMod.Heavensward.Alliance.A23Headstone;

public enum OID : uint
{
    Boss = 0x166F,
    Helper = 0x233C,
}

class A23HeadstoneStates : StateMachineBuilder
{
    public A23HeadstoneStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 168, NameID = 4868)]
public class A23Headstone(ModuleInit init) : BossModule(init, new(-168.522f, 225), CustomBounds)
{
    public static readonly ArenaBounds CustomBounds = MakeBounds();

    static ArenaBoundsCustom MakeBounds()
    {
        var center = CurveApprox.Circle(19.5f, 1 / 90f);
        var left = CurveApprox.Circle(15.5f, 1 / 90f).Select(c => c + new WDir(16, 27.7128f));
        var right = CurveApprox.Circle(15.5f, 1 / 90f).Select(c => c - new WDir(16, 27.7128f));

        return new(31.5f, new PolygonClipper().UnionAll(new(center), new(left), new(right)));
    }
}
