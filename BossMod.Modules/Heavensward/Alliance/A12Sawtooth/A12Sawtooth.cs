namespace BossMod.Heavensward.Alliance.A12Sawtooth;

public enum OID : uint
{
    Boss = 0x13EF,
    Helper = 0x233C,
}

class A12SawtoothStates : StateMachineBuilder
{
    public A12SawtoothStates(BossModule module) : base(module)
    {
        TrivialPhase();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4624, BitmapType = BossModuleInfo.BitmapType.Enabled)]
public class A12Sawtooth(ModuleInit init) : BossModule(init, new(0, 130), CustomBounds)
{
    public static readonly ArenaBounds CustomBounds = MakeBounds();

    static ArenaBoundsCustom MakeBounds()
    {
        var outside = CurveApprox.Circle(39.5f, 1 / 90f);
        var inside = CurveApprox.Circle(8, 1 / 90f);
        return new(39.5f, new PolygonClipper().Difference(new(outside), new(inside)));
    }
}

