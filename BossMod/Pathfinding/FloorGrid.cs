namespace BossMod.Pathfinding;

// immutable square grid of floor heights around the player; cells without floor and cells that can't be reached from player's position are not walkable
// grid can be rotated in the same way as pathfinding map, so that their cells match exactly
public sealed class FloorGrid
{
    public const float StepHeight = 0.51f; // max height of a stair that character can walk up
    public const float MaxSlopeTan = 1.43f; // ~55 degrees, steeper slopes are not walkable
    public const float DefaultMaxDrop = 5; // larger height differences are usually walls with a different storey behind them rather than ledges
    private const float MaxSeedDistance = 2; // if player is further than this from the closest floor, grid is useless

    public readonly WPos Origin; // corner of the first cell
    public readonly Angle Rotation; // ToDirection() is the direction of local z axis
    public readonly int Size;
    public readonly float CellSize;
    public readonly float PlayerHeight; // height of the player at the moment grid was requested
    public readonly float MaxDrop; // how far we can fall when moving to adjacent cell, 0 if we can't walk off ledges
    public readonly Bitmap Blocked; // set if cell is not walkable; note that bitmap is never rotated, but has same center, size and resolution
    private readonly float[] _heights; // NaN if there is no floor
    private readonly bool[] _reachable;
    private readonly WDir _dx; // local axes, length is equal to cell size
    private readonly WDir _dz;

    // max height difference that can be walked up when moving by specified distance
    public static float MaxStep(float distance) => StepHeight + MaxSlopeTan * distance;

    private WPos Center => Origin + Size * 0.5f * (_dx + _dz);

    private FloorGrid(WPos origin, Angle rotation, int size, float cellSize, float[] heights, bool[] reachable, float playerHeight, float maxDrop)
    {
        Origin = origin;
        Rotation = rotation;
        Size = size;
        CellSize = cellSize;
        PlayerHeight = playerHeight;
        MaxDrop = maxDrop;
        _heights = heights;
        _reachable = reachable;
        (_dx, _dz) = Axes(rotation, cellSize);

        Blocked = new(size, size, cellSize);
        var corner = Center - new WDir(size, size) * (0.5f * cellSize);
        for (var z = 0; z < size; ++z)
            for (var x = 0; x < size; ++x)
                if (CellIndex(corner + new WDir(x + 0.5f, z + 0.5f) * cellSize) is var cell && cell >= 0 && !reachable[cell])
                    Blocked[x, z] = true;
    }

    private static (WDir dx, WDir dz) Axes(Angle rotation, float cellSize)
    {
        var dz = rotation.ToDirection() * cellSize;
        return (dz.OrthoL(), dz);
    }

    // each layer contains heights for the same cells, but sampled at different elevation: if there are multiple floors above each other, different layers can contain different floors
    // since the resulting grid has only one height per cell, we use the floor that is connected to the cell we came from, rather than the one that is closest to the player
    // if several overlapping floors are reachable, the closest one (in terms of walking distance) is used
    // returns null if there is no floor near the player
    public static FloorGrid? Create(WPos origin, Angle rotation, int size, float cellSize, IReadOnlyList<float[]> layers, Vector3 player, float maxDrop)
    {
        var (start, startHeight) = FindStart(origin, rotation, size, cellSize, layers, player);
        if (start < 0)
            return null;

        var maxStep = MaxStep(cellSize);
        var heights = new float[size * size]; // for unreachable cells, this is the floor closest to the player's height
        for (var i = 0; i < heights.Length; ++i)
            heights[i] = ClosestFloor(layers, i, player.Y);

        var reachable = new bool[size * size];
        var walks = new Queue<int>();
        var drops = new Queue<(int cell, float height)>(); // walking is preferred, so only consider drops after visiting everything that can be reached without them
        Reach(start, startHeight);
        while (true)
        {
            if (walks.TryDequeue(out var cell))
            {
                var x = cell % size;
                if (x > 0)
                    Visit(heights[cell], cell - 1);
                if (x < size - 1)
                    Visit(heights[cell], cell + 1);
                if (cell >= size)
                    Visit(heights[cell], cell - size);
                if (cell < size * (size - 1))
                    Visit(heights[cell], cell + size);
            }
            else if (drops.TryDequeue(out var drop))
            {
                if (!reachable[drop.cell])
                    Reach(drop.cell, drop.height);
            }
            else
            {
                break;
            }
        }
        return new(origin, rotation, size, cellSize, heights, reachable, player.Y, maxDrop);

        void Reach(int cell, float height)
        {
            reachable[cell] = true;
            heights[cell] = height;
            walks.Enqueue(cell);
        }

        void Visit(float from, int to)
        {
            if (reachable[to])
                return;

            var walk = ClosestFloor(layers, to, from);
            if (MathF.Abs(walk - from) <= maxStep) // note: always false for NaN
            {
                Reach(to, walk);
                return;
            }

            // we'd land on the highest floor below us
            var landing = float.NaN;
            foreach (var layer in layers)
                if (layer[to] < from && !(layer[to] <= landing))
                    landing = layer[to];
            if (from - landing <= maxDrop)
                drops.Enqueue((to, landing));
        }
    }

    // note: if either height is unknown, we don't restrict movement
    public static bool CanStep(float from, float to, float maxStep, float maxDrop)
    {
        var delta = to - from;
        return !(delta > maxStep || -delta > MathF.Max(maxStep, maxDrop));
    }

    // check whether grid contains the whole map, and whether their cells are the same
    public bool Matches(WPos mapCenter, Angle mapRotation, float mapResolution, float mapHalfSize)
    {
        if (Rotation != mapRotation || CellSize != mapResolution)
            return false;
        var offset = ToCells(mapCenter - Center);
        var max = Size / 2 - mapHalfSize / CellSize;
        return MathF.Abs(offset.X) <= max && MathF.Abs(offset.Y) <= max && MathF.Abs(offset.X - MathF.Round(offset.X)) < 0.01f && MathF.Abs(offset.Y - MathF.Round(offset.Y)) < 0.01f;
    }

    public bool IsReachable(WPos pos) => CellIndex(pos) is var cell && cell >= 0 && _reachable[cell];

    // mark non-walkable cells as impassable and fill in height of everything else; parts of the map that are not covered by the grid are left as is
    // note: some places can only be reached through portals or by jumping, which grid doesn't know about
    public void Rasterize(Map map, bool ignoreReachability, IReadOnlyList<JumpEdge>? jumpEdges = null)
    {
        ignoreReachability |= jumpEdges?.Count > 0;
        map.EnableHeights(MaxStep(map.Resolution), MaxDrop);

        var dy = map.LocalZDivRes * map.Resolution * map.Resolution;
        var dx = dy.OrthoL();
        var row = map.Center + (0.5f - map.Width / 2) * dx + (0.5f - map.Height / 2) * dy;
        var pixel = 0;
        for (var y = 0; y < map.Height; ++y, row += dy)
        {
            for (var x = 0; x < map.Width; ++x, ++pixel)
            {
                var center = row + x * dx;
                var cell = CellIndex(center);
                if (cell < 0 || jumpEdges?.Any(e => e.IsNear(center)) == true) // unknown height doesn't restrict movement
                    continue;
                var height = map.PixelHeight[pixel] = _heights[cell];
                if (ignoreReachability ? float.IsNaN(height) : !_reachable[cell])
                    map.PixelMaxG[pixel] = -900;
            }
        }
    }

    public Bitmap.Region BlockedRegion(WPos center, float halfWidth, float halfHeight)
    {
        var offset = (center - Center) / CellSize;
        var x = Size / 2 + (int)MathF.Round(offset.X);
        var z = Size / 2 + (int)MathF.Round(offset.Z);
        var w = (int)(halfWidth / CellSize);
        var h = (int)(halfHeight / CellSize);
        return new(Blocked, new(x - w, z - h, x + w, z + h));
    }

    public override string ToString() => $"{Center} +- {Size}x{Size} * {CellSize}, rotation={Rotation}, height={PlayerHeight:f2}, max drop={MaxDrop}, walkable={_reachable.Count(r => r)}, unreachable={_heights.Count(h => !float.IsNaN(h)) - _reachable.Count(r => r)}";

    private Vector2 ToCells(WDir offset) => new Vector2(offset.Dot(_dx), offset.Dot(_dz)) / (CellSize * CellSize);

    private int CellIndex(WPos pos)
    {
        var offset = ToCells(pos - Origin);
        var x = (int)MathF.Floor(offset.X);
        var z = (int)MathF.Floor(offset.Y);
        return x >= 0 && z >= 0 && x < Size && z < Size ? z * Size + x : -1;
    }

    // returns NaN if there are no floors
    private static float ClosestFloor(IReadOnlyList<float[]> layers, int cell, float height)
    {
        var best = float.NaN;
        foreach (var layer in layers)
            if (!float.IsNaN(layer[cell]) && !(MathF.Abs(layer[cell] - height) >= MathF.Abs(best - height)))
                best = layer[cell];
        return best;
    }

    // player can stand slightly outside of walkable area (eg right next to a wall or on top of a small object), so look for the closest floor
    private static (int cell, float height) FindStart(WPos origin, Angle rotation, int size, float cellSize, IReadOnlyList<float[]> layers, Vector3 player)
    {
        var best = (-1, float.NaN);
        var bestDistance = float.MaxValue;
        var (dx, dz) = Axes(rotation, cellSize);
        var offset = new WPos(player.X, player.Z) - origin;
        var (px, pz) = (offset.Dot(dx) / (cellSize * cellSize), offset.Dot(dz) / (cellSize * cellSize));
        var radius = MaxSeedDistance / cellSize;
        for (var z = Math.Max(0, (int)(pz - radius)); z <= Math.Min(size - 1, (int)(pz + radius)); ++z)
        {
            for (var x = Math.Max(0, (int)(px - radius)); x <= Math.Min(size - 1, (int)(px + radius)); ++x)
            {
                var cell = z * size + x;
                var height = ClosestFloor(layers, cell, player.Y);
                var center = origin + (x + 0.5f) * dx + (z + 0.5f) * dz;
                var distance = (center.ToVec3(height) - player).LengthSquared();
                if (distance < bestDistance && distance <= MaxSeedDistance * MaxSeedDistance) // note: always false for NaN
                {
                    best = (cell, height);
                    bestDistance = distance;
                }
            }
        }
        return best;
    }
}
