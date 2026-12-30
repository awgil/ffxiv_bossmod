namespace BossMod.Pathfinding;

// 'map' used for running pathfinding algorithms
// this is essentially a square grid representing an arena (or immediate neighbourhood of the player) where we rasterize forbidden/desired zones
// area covered by each pixel can be in one of the following states:
// - default: safe to traverse but non-goal
// - danger: unsafe to traverse after X seconds (X >= 0); instead of X, we store max 'g' value (distance travelled assuming constant speed) for which pixel is still considered unblocked
// - goal: destination with X priority (X > 0); 'default' is considered a goal with priority 0
// - goal and danger are mutually exclusive, 'danger' overriding 'goal' state
public class Map
{
    public float Resolution { get; private set; } // pixel size, in world units
    public int Width { get; private set; } // always even
    public int Height { get; private set; } // always even
    public float[] PixelMaxG = []; // == MaxValue if not dangerous (TODO: consider changing to a byte per pixel?), < 0 if impassable
    public float[] PixelPriority = [];
    public float[] PixelHeight = []; // floor height, NaN if unknown; only valid if HasHeights is set

    public bool HasHeights { get; private set; }
    private float _maxStep; // max height difference between neighbouring pixels that can be walked up
    private float _maxDrop; // same, but for moving down

    public Dictionary<int, List<int>> Portals = [];

    public WPos Center { get; private set; } // position of map center in world units
    public Angle Rotation { get; private set; } // rotation relative to world space (=> ToDirection() is equal to direction of local 'height' axis in world space)
    public WDir LocalZDivRes { get; private set; }

    public float MaxG; // maximal 'maxG' value of all blocked pixels
    public float MaxPriority; // maximal 'priority' value of all goal pixels

    // min-max bounds of 'interesting' area, default to (0,0) to (width-1,height-1)
    public int MinX;
    public int MinY;
    public int MaxX;
    public int MaxY;

    public Map() { }
    public Map(float resolution, WPos center, float worldHalfWidth, float worldHalfHeight, Angle rotation = default) => Init(resolution, center, worldHalfWidth, worldHalfHeight, rotation);

    public void Init(float resolution, WPos center, float worldHalfWidth, float worldHalfHeight, Angle rotation = default)
    {
        Resolution = resolution;
        Width = 2 * (int)MathF.Ceiling(worldHalfWidth / resolution);
        Height = 2 * (int)MathF.Ceiling(worldHalfHeight / resolution);

        var numPixels = Width * Height;
        if (PixelMaxG.Length < numPixels)
            PixelMaxG = new float[numPixels];
        Array.Fill(PixelMaxG, float.MaxValue, 0, numPixels); // fill is unconditional, can we avoid it by changing storage?..
        if (PixelPriority.Length < numPixels)
            PixelPriority = new float[numPixels];
        else
            Array.Fill(PixelPriority, 0, 0, numPixels);

        Center = center;
        Rotation = rotation;
        LocalZDivRes = rotation.ToDirection() / Resolution;

        MaxG = 0;
        MaxPriority = 0;
        HasHeights = false;
        Portals.Clear();

        MinX = MinY = 0;
        MaxX = Width - 1;
        MaxY = Height - 1;
    }

    public void Init(Map source, WPos center)
    {
        Resolution = source.Resolution;
        Width = source.Width;
        Height = source.Height;

        var numPixels = Width * Height;
        if (PixelMaxG.Length < numPixels)
            PixelMaxG = new float[numPixels];
        Array.Copy(source.PixelMaxG, PixelMaxG, numPixels);
        if (PixelPriority.Length < numPixels)
            PixelPriority = new float[numPixels];
        Array.Copy(source.PixelPriority, PixelPriority, numPixels);

        Center = center;
        Rotation = source.Rotation;
        LocalZDivRes = source.LocalZDivRes;

        MaxG = source.MaxG;
        MaxPriority = source.MaxPriority;
        HasHeights = false;
        Portals.Clear();

        MinX = source.MinX;
        MinY = source.MinY;
        MaxX = source.MaxX;
        MaxY = source.MaxY;
    }

    // start using floor heights to determine whether it's possible to move between neighbouring pixels; heights are initially unknown
    public void EnableHeights(float maxStep, float maxDrop)
    {
        var numPixels = Width * Height;
        if (PixelHeight.Length < numPixels)
            PixelHeight = new float[numPixels];
        Array.Fill(PixelHeight, float.NaN, 0, numPixels);
        _maxStep = maxStep;
        _maxDrop = maxDrop;
        HasHeights = true;
    }

    // note: this is directional, it might be possible to drop off a ledge but not to climb back
    public bool CanStep(int fromIndex, int toIndex) => !HasHeights || FloorGrid.CanStep(PixelHeight[fromIndex], PixelHeight[toIndex], _maxStep, _maxDrop);

    public Vector2 WorldToGridFrac(WPos world)
    {
        var offset = world - Center;
        var x = offset.Dot(LocalZDivRes.OrthoL());
        var y = offset.Dot(LocalZDivRes);
        return new(Width / 2 + x, Height / 2 + y);
    }

    public int GridToIndex(int x, int y) => y * Width + x;
    public int GridToIndex((int x, int y) p) => GridToIndex(p.x, p.y);
    public (int x, int y) IndexToGrid(int index) => (index % Width, index / Width);
    public (int x, int y) FracToGrid(Vector2 frac) => ((int)MathF.Floor(frac.X), (int)MathF.Floor(frac.Y));
    public (int x, int y) WorldToGrid(WPos world) => FracToGrid(WorldToGridFrac(world));
    public (int x, int y) ClampToGrid((int x, int y) pos) => (Math.Clamp(pos.x, 0, Width - 1), Math.Clamp(pos.y, 0, Height - 1));
    public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

    public WPos GridToWorld(int gx, int gy, float fx, float fy)
    {
        var rsq = Resolution * Resolution; // since we then multiply by _localZDivRes, end result is same as * res * rotation.ToDir()
        var ax = (gx - Width / 2 + fx) * rsq;
        var az = (gy - Height / 2 + fy) * rsq;
        return Center + ax * LocalZDivRes.OrthoL() + az * LocalZDivRes;
    }

#pragma warning disable IDE0060 // TODO: mark all pixels in radius as portal source
    public void AddPortal(WPos from, float radius, WPos to)
    {
        var a = GridToIndex(WorldToGrid(from));
        var b = GridToIndex(WorldToGrid(to));
        Portals.TryAdd(a, []);
        Portals[a].Add(b);
    }
#pragma warning restore IDE0060

    public IEnumerable<(int iCell, int x, int y, WPos point)> EnumerateGrid()
    {
        var dy = LocalZDivRes * Resolution * Resolution;
        var dx = dy.OrthoL();
        var cy = Center - Width / 2 * dx - Height / 2 * dy;

        for (var y = 0; y <= Height; y++)
            for (var x = 0; x <= Width; x++)
                yield return (y * (Width + 1) + x, x, y, cy + x * dx + y * dy);
    }

    // enumerate pixels along line starting from (x1, y1) to (x2, y2); first is not returned, last is returned
    public IEnumerable<(int x, int y)> EnumeratePixelsInLine(int x1, int y1, int x2, int y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var sx = dx > 0 ? 1 : -1;
        var sy = dy > 0 ? 1 : -1;
        dx = Math.Abs(dx);
        dy = Math.Abs(dy);
        if (dx >= dy)
        {
            var err = 2 * dy - dx;
            do
            {
                x1 += sx;
                yield return (x1, y1);
                if (err > 0)
                {
                    y1 += sy;
                    yield return (x1, y1);
                    err -= 2 * dx;
                }
                err += 2 * dy;
            }
            while (x1 != x2);
        }
        else
        {
            var err = 2 * dx - dy;
            do
            {
                y1 += sy;
                yield return (x1, y1);
                if (err > 0)
                {
                    x1 += sx;
                    yield return (x1, y1);
                    err -= 2 * dy;
                }
                err += 2 * dx;
            }
            while (y1 != y2);
        }
    }

    public void Diff(Map other)
    {
        static bool Compare<T>(string label, T a, T b)
        {
            if (!EqualityComparer<T>.Default.Equals(a, b))
            {
                Service.Log($"{label} mismatch: {a} != {b}");
                return true;
            }
            return false;
        }

        if (Compare("Resolution", Resolution, other.Resolution))
            return;
        if (Compare("Width", Width, other.Width))
            return;
        if (Compare("Height", Height, other.Height))
            return;
        if (Compare("Center", Center, other.Center))
            return;
        if (Compare("Rotation", Rotation, other.Rotation))
            return;
        if (Compare("MaxG", MaxG, other.MaxG))
            return;
        if (Compare("MaxPriority", MaxPriority, other.MaxPriority))
            return;

        for (var i = 0; i < Width * Height; i++)
        {
            var grid = IndexToGrid(i);
            var world = GridToWorld(grid.x, grid.y, 0.5f, 0.5f);
            if (Compare($"PixelMaxG({world})", PixelMaxG[i], other.PixelMaxG[i]))
                return;
            if (Compare($"PixelPriority({world})", PixelPriority[i], other.PixelPriority[i]))
                return;
        }
    }
}
