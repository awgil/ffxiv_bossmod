namespace BossMod.Heavensward.Alliance.A24Ozma;

public enum OID : uint
{
    Boss = 0x1560,
    Helper = 0x233C,
}

class A24OzmaStates : StateMachineBuilder
{
    public A24OzmaStates(BossModule module) : base(module)
    {
        TrivialPhase().Raw.Update = () => module.PrimaryActor.IsDead;
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 168, NameID = 4896)]
public class A24Ozma(ModuleInit init) : BossModule(init, new(280, -410), CustomBounds)
{
    public static readonly ArenaBounds CustomBounds = MakeBounds();

    static ArenaBoundsCustom MakeBounds()
    {
        var clipper = new PolygonClipper();

        var ring = clipper.Difference(new(CurveApprox.Circle(25.5f, 1 / 90f)), new(CurveApprox.Circle(18.5f, 1 / 90f)));

        var rect = CurveApprox.Rect(new(5.5f, 0), new(0, 12.6f)).Select(d => d + new WDir(0, 23.955f));

        return new(36.555f, clipper.UnionAll(new(ring), new(rect), new(rect.Select(r => r.Rotate(120.Degrees()))), new(rect.Select(r => r.Rotate(-120.Degrees())))));
    }
}
