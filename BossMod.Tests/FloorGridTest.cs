using BossMod.Pathfinding;
using System.Numerics;

namespace BossMod.Tests;

[TestClass]
public sealed class FloorGridTest
{
    private const int Size = 60; // 30x30m, centered at 0; larger than the map, so that rotated map is fully covered
    private const float Cell = 0.5f;
    private static readonly WPos _origin = new(-15, -15);

    private static float[] Heights(Func<float, float, float> height)
    {
        var res = new float[Size * Size];
        for (var z = 0; z < Size; ++z)
            for (var x = 0; x < Size; ++x)
                res[z * Size + x] = height(_origin.X + (x + 0.5f) * Cell, _origin.Z + (z + 0.5f) * Cell);
        return res;
    }

    private static FloorGrid? Create(Func<float, float, float> height, Vector3 player, float maxDrop = FloorGrid.DefaultMaxDrop) => FloorGrid.Create(_origin, Size, Cell, [Heights(height)], player, maxDrop);

    // everything east of x=0 is raised by 3m, there's a ramp along the southern edge
    private static float Platform(float x, float z) => z > 7 ? Math.Clamp((x + 5) * 0.6f, 0, 3) : x > 0 ? 3 : 0;

    // returns all positions along the path, starting from the goal
    private static List<WPos> FindPath(FloorGrid grid, WPos from, WPos to, Angle rotation = default)
    {
        var map = new Map(Cell, default, 10, 10, rotation);
        grid.Rasterize(map, false);
        var goal = map.GridToIndex(map.WorldToGrid(to));
        map.PixelPriority[goal] = map.MaxPriority = 1;
        var pf = new ThetaStar();
        pf.Start(map, from, 1f / 6);
        var cell = pf.Execute();
        List<WPos> path = [];
        if (cell != goal)
            return path;
        while (cell != pf.StartNodeIndex)
        {
            path.Add(pf.CellCenter(cell));
            cell = pf.NodeByIndex(cell).ParentIndex;
        }
        path.Add(from);
        return path;
    }

    private static float Length(List<WPos> path) => path.Zip(path.Skip(1)).Sum(p => (p.First - p.Second).Length());

    [TestMethod]
    public void ClimbUsesRamp()
    {
        var grid = Create(Platform, new(-4, 0, -4))!;
        Assert.IsTrue(grid.IsReachable(new(4, -4)));
        var path = FindPath(grid, new(-4, -4), new(4.25f, -4.25f));
        Assert.IsTrue(path.Any(p => p.Z > 6), string.Join(" ", path));
    }

    [TestMethod]
    [DataRow(FloorGrid.DefaultMaxDrop, false)]
    [DataRow(0, true)]
    public void DropIsOptional(float maxDrop, bool wantRamp)
    {
        var grid = Create(Platform, new(4, 3, -4), maxDrop)!;
        var path = FindPath(grid, new(4, -4), new(-4.25f, -4.25f));
        Assert.IsNotEmpty(path);
        Assert.AreEqual(wantRamp, Length(path) > 15, string.Join(" ", path));
    }

    [TestMethod]
    public void ClimbUsesRampWhenMapIsRotated()
    {
        var grid = Create(Platform, new(-4, 0, -4))!;
        var path = FindPath(grid, new(-4, -4), new(4, -4), 30.Degrees());
        Assert.IsGreaterThan(15, Length(path), string.Join(" ", path));
    }

    [TestMethod]
    public void OtherStoreyIsUnreachable()
    {
        // no floor of our own to the east, so the closest one is 8m below
        static float height(float x, float z) => x > 0 ? -8 : 0;
        var grid = Create(height, new(-4, 0, 0))!;
        Assert.IsTrue(grid.IsReachable(new(-1, 0)));
        Assert.IsFalse(grid.IsReachable(new(1, 0)));
        Assert.IsTrue(grid.Blocked[Size - 1, 0]);
        Assert.IsEmpty(FindPath(grid, new(-4, 0), new(4, 0)));
    }

    [TestMethod]
    public void LedgeCanNotBeClimbedBack()
    {
        static float height(float x, float z) => x > 0 ? 3 : 0;
        Assert.IsTrue(Create(height, new(4, 3, 0))!.IsReachable(new(-4, 0)));
        Assert.IsFalse(Create(height, new(4, 3, 0), 0)!.IsReachable(new(-4, 0)));
        Assert.IsFalse(Create(height, new(-4, 0, 0))!.IsReachable(new(4, 0)));
    }

    [TestMethod]
    public void HoleIsBlocked()
    {
        static float height(float x, float z) => MathF.Abs(x) < 1 && z < 5 ? float.NaN : 0;
        var grid = Create(height, new(-4, 0, 0))!;
        Assert.IsFalse(grid.IsReachable(new(0, 0)));
        var path = FindPath(grid, new(-4, 0), new(4, 0));
        Assert.IsTrue(path.Any(p => p.Z > 4), string.Join(" ", path));
    }

    // stairs going up from basement (-6) at x=-6 to the landing (0) at x=4; basement also continues below the landing, but not below the stairs
    private static float Basement(float x, float z) => MathF.Abs(z) < 2 && x is > -6 and < 4 ? float.NaN : -6;
    private static float Upstairs(float x, float z) => x > 4 ? 0 : MathF.Abs(z) < 2 && x > -6 ? (x - 4) * 0.6f : float.NaN;

    [TestMethod]
    [DataRow(-1f, -3f)]
    [DataRow(2f, -1.2f)]
    [DataRow(8f, 0f)]
    public void StairsLeadToLandingAboveBasement(float x, float y)
    {
        var player = new Vector3(x, y, 0);
        foreach (var layers in new float[][][] { [Heights(Basement), Heights(Upstairs)], [Heights(Upstairs), Heights(Basement)] })
        {
            var grid = FloorGrid.Create(_origin, Size, Cell, layers, player, FloorGrid.DefaultMaxDrop)!;
            var map = new Map(Cell, default, 10, 10);
            grid.Rasterize(map, false);
            Assert.AreEqual(0, map.PixelHeight[map.GridToIndex(map.WorldToGrid(new WPos(6, 0)))]);
            Assert.IsNotEmpty(FindPath(grid, new(x, 0), new(6.25f, 0.25f)));
            Assert.IsNotEmpty(FindPath(grid, new(x, 0), new(-8, 5)));
        }
    }

    [TestMethod]
    public void DropLandsOnHighestFloor()
    {
        var platform = Heights((x, _) => x > 0 ? 0 : float.NaN);
        var middle = Heights((x, _) => x < 0 ? -2 : float.NaN);
        var bottom = Heights((_, _) => -4);
        var grid = FloorGrid.Create(_origin, Size, Cell, [bottom, middle, platform], new(4, 0, 0), FloorGrid.DefaultMaxDrop)!;
        var map = new Map(Cell, default, 10, 10);
        grid.Rasterize(map, false);
        Assert.AreEqual(-2, map.PixelHeight[map.GridToIndex(map.WorldToGrid(new WPos(-4, 0)))]);
    }

    [TestMethod]
    public void NoFloorNearPlayer()
    {
        Assert.IsNull(Create((_, _) => 0, new(0, 10, 0)));
        Assert.IsNull(Create((_, _) => float.NaN, default));
        // standing right next to a wall is fine
        Assert.IsNotNull(Create((x, _) => x > 0 ? float.NaN : 0, new(0.4f, 0, 0)));
    }

    [TestMethod]
    public void PortalIgnoresHeight()
    {
        static float height(float x, float z) => x > 0 ? 8 : 0;
        var grid = Create(height, new(-4, 0, 0))!;
        var map = new Map(Cell, default, 10, 10);
        grid.Rasterize(map, true);
        map.AddPortal(new(-6, 0), 1, new(6, 0));
        var goal = map.GridToIndex(map.WorldToGrid(new WPos(8, 0)));
        map.PixelPriority[goal] = map.MaxPriority = 1;
        var pf = new ThetaStar();
        pf.Start(map, new(-4, 0), 1f / 6);
        Assert.AreEqual(goal, pf.Execute());
    }
}
