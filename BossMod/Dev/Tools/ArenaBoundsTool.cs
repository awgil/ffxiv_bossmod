#if DEBUG
using Clipper2Lib;
using System.Globalization;
using System.IO;
using Triangle = BossMod.Dev.Tools.CollisionMesh.Triangle;

namespace BossMod.Dev.Tools;

// calculates arena bounds from zone collision: everything that can be reached on foot from the starting point
// - floor is flood filled over mesh triangles that share an edge, or are separated by a small enough step
// - anything that would block a player standing on the floor is a wall: it is expanded by player's hitbox radius and removed from the floor
// - floor edges without a wall (ledges) are kept as is, since player's center can be anywhere on the floor
public sealed class ArenaBoundsTool
{
    private const string Usage = """
        Usage: BossMod.exe arena-bounds (--cfc <id> | --zone <id>) --point <x,y,z> [options]
        Prints shape of the area reachable from a point on the ground as JSON, relative to arena center. Everything else is printed to stderr.
        Save it next to the module, and load it with Utils.LoadResource<RelSimplifiedComplexPolygon>.

          --cfc <id>          ContentFinderCondition row, same as GroupID in module info
          --zone <id>         TerritoryType row
          --point <x,y,z>     any point on the ground inside the arena, height should be within 2 units
          --center <x,z>      arena center (default: middle of the area's bounding box, rounded to 0.5)
          --radius <n>        ignore everything further than this from the point (default 100)
          --include <list>    comma-separated IDs of layout objects (barriers, platforms) that are active during the fight; ones that are nearby are always listed
          --hitbox <n>        player hitbox radius (default 0.5)
          --step <n>          max height difference that can be walked over (default 0.3)
          --height <n>        obstacles higher than this above the floor are ignored (default 1.5)
          --slope <deg>       max walkable slope (default 50)
          --tolerance <n>     max error allowed when simplifying the outline (default 0.001)
          --replay <files>    comma-separated replays; compares calculated and current module bounds to recorded positions of the player who made it
          --oid <hex>         with --replay, only use encounters with this boss
          --from, --to <sec>  with --replay, only use this part of each encounter
        """;

    private const double Scale = 1 << 20; // same as PolygonClipper
    private const float WeldDistance = 0.001f;

    private sealed class UsageException(string message) : Exception(message);

    private uint _cfc;
    private uint _zone;
    private Vector3 _point;
    private Vector2? _center;
    private float _radius = 100;
    private uint[] _include = [];
    private float _hitbox = 0.5f;
    private float _step = 0.3f;
    private float _height = 1.5f;
    private float _slope = 50;
    private float _tolerance = 0.001f;
    private string[] _replays = [];
    private uint _oid;
    private float _from;
    private float _to = float.MaxValue;

    private List<Triangle> _mesh = [];
    private float _minFloorNormal;

    public static int Run(string[] args, Stream output)
    {
        if (args.Length == 0 || args.Any(a => a is "--help" or "-h"))
        {
            Console.Error.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        try
        {
            var tool = new ArenaBoundsTool(args);
            if (tool._replays.Length > 0)
                HeadlessHost.LoadDevModules();
            else
                HeadlessHost.Start();
            using var writer = new StreamWriter(output);
            tool.Execute(writer);
            return 0;
        }
        catch (UsageException e)
        {
            Console.Error.WriteLine($"{e.Message}; use --help for the list of options");
            return 2;
        }
        catch (InvalidDataException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    private ArenaBoundsTool(string[] args)
    {
        var havePoint = false;
        for (var i = 0; i < args.Length; ++i)
        {
            var opt = args[i];
            string value() => ++i < args.Length ? args[i] : throw new UsageException($"{opt} needs a value");
            float number(string s) => float.TryParse(s, CultureInfo.InvariantCulture, out var v) ? v : throw new UsageException($"{opt}: '{s}' is not a number");
            float[] numbers(int count) => value().Split(',') is var parts && parts.Length == count ? [.. parts.Select(number)] : throw new UsageException($"{opt} needs {count} numbers");
            uint id(NumberStyles style = NumberStyles.None) => uint.TryParse(value(), style, null, out var v) ? v : throw new UsageException($"{opt} needs an ID");

            switch (opt)
            {
                case "--cfc":
                    _cfc = id();
                    break;
                case "--zone":
                    _zone = id();
                    break;
                case "--point":
                    var p = numbers(3);
                    _point = new(p[0], p[1], p[2]);
                    havePoint = true;
                    break;
                case "--center":
                    var c = numbers(2);
                    _center = new(c[0], c[1]);
                    break;
                case "--radius":
                    _radius = number(value());
                    break;
                case "--include":
                    _include = [.. value().Split(',').Select(v => uint.TryParse(v, NumberStyles.HexNumber, null, out var layoutID) ? layoutID : throw new UsageException($"{opt}: '{v}' is not an ID"))];
                    break;
                case "--hitbox":
                    _hitbox = number(value());
                    break;
                case "--step":
                    _step = number(value());
                    break;
                case "--height":
                    _height = number(value());
                    break;
                case "--slope":
                    _slope = number(value());
                    break;
                case "--tolerance":
                    _tolerance = number(value());
                    break;
                case "--replay":
                    _replays = value().Split(',', StringSplitOptions.RemoveEmptyEntries);
                    break;
                case "--oid":
                    _oid = id(NumberStyles.HexNumber);
                    break;
                case "--from":
                    _from = number(value());
                    break;
                case "--to":
                    _to = number(value());
                    break;
                default:
                    throw new UsageException($"Unknown option {opt}");
            }
        }

        if (!havePoint)
            throw new UsageException("--point is required");
        if ((_cfc == 0) == (_zone == 0))
            throw new UsageException("Either --cfc or --zone is required");
    }

    private void Execute(StreamWriter output)
    {
        var zone = _zone != 0 ? _zone : Service.LuminaRow<Lumina.Excel.Sheets.ContentFinderCondition>(_cfc)?.TerritoryType.RowId ?? 0;
        var bg = Service.LuminaRow<Lumina.Excel.Sheets.TerritoryType>(zone)?.Bg.ToString();
        if (string.IsNullOrEmpty(bg))
            throw new InvalidDataException($"Zone {zone} not found");

        _minFloorNormal = _slope.Degrees().Cos();
        _mesh = [.. CollisionMesh.Load(bg, _point, _radius).Where(t => !t.IsDegenerate)];
        Console.Error.WriteLine($"Zone {zone} ({bg}): {_mesh.Count} triangles");

        var layout = CollisionMesh.LoadLayout(bg, _point, _radius);
        foreach (var id in _include)
            _mesh.AddRange(layout.Find(o => o.ID == id)?.Triangles.Where(t => !t.IsDegenerate) ?? throw new InvalidDataException($"There is no layout object {id:X} with collision nearby"));

        var floor = FloodFill();
        var min = floor.Aggregate(new Vector3(float.MaxValue), (v, t) => Vector3.Min(v, t.Min));
        var max = floor.Aggregate(new Vector3(float.MinValue), (v, t) => Vector3.Max(v, t.Max));
        Console.Error.WriteLine($"Floor: {floor.Count} triangles, from {Utils.Vec3String(min)} to {Utils.Vec3String(max)}, steepest slope {floor.Max(t => MathF.Acos(Math.Min(1, t.Normal.Y))).Radians().Deg:f1} degrees");
        if (new Vector2(Math.Max(max.X - _point.X, _point.X - min.X), Math.Max(max.Z - _point.Z, _point.Z - min.Z)) is var extent && Math.Max(extent.X, extent.Y) >= _radius)
            Console.Error.WriteLine("WARNING: floor continues outside of search radius");

        // these could affect the result, but we have no idea when they are active
        foreach (var o in layout)
        {
            var (omin, omax) = o.Triangles.Aggregate((o.Position, o.Position), (v, t) => (Vector3.Min(v.Item1, t.Min), Vector3.Max(v.Item2, t.Max)));
            if (omin.X <= max.X && omax.X >= min.X && omin.Z <= max.Z && omax.Z >= min.Z && omin.Y <= max.Y + 5 && omax.Y >= min.Y - 5)
                Console.Error.WriteLine($"  {(_include.Contains(o.ID) ? "included" : "ignored")} layout object {o.ID:X} ({o.Layer}, {o.Asset}): from {Utils.Vec3String(omin)} to {Utils.Vec3String(omax)}{(o.Unsupported.Count > 0 ? $"; can't read {string.Join(", ", o.Unsupported)}" : "")}");
        }

        var center = _center ?? new(RoundToHalf((min.X + max.X) / 2), RoundToHalf((min.Z + max.Z) / 2));
        var paths = CalculateBounds(floor, center);

        var poly = Convert(paths);
        var radius = poly.Vertices.Max(v => Math.Max(Math.Abs(v.X), Math.Abs(v.Z)));
        Console.Error.WriteLine($"Bounds: {poly.Exterior.Length} vertices, {poly.HoleStarts.Count} holes with {poly.Vertices.Count - poly.Exterior.Length} vertices, area {Clipper.Area(paths) / Scale / Scale:f2}");

        Console.Error.WriteLine($"Module: center = new({Format(center.X)}f, {Format(center.Y)}f), radius = {Format(MathF.Ceiling(radius * 2) / 2)}f");
        var rounded = new RelPolygonWithHoles([.. poly.Vertices.Select(v => new WDir(MathF.Round(v.X, 4), MathF.Round(v.Z, 4)))], poly.HoleStarts);
        output.WriteLine(Newtonsoft.Json.JsonConvert.SerializeObject(new RelSimplifiedComplexPolygon([rounded])));

        if (_replays.Length > 0)
            CompareToReplays(poly, center);
    }

    private static string Format(float v) => (MathF.Round(v, 4) + 0f).ToString("0.####", CultureInfo.InvariantCulture); // + 0 gets rid of negative zero
    private static float RoundToHalf(float v) => MathF.Round(v * 2) / 2;

    #region floor

    private bool IsFloor(in Triangle t) => t.Normal.Y >= _minFloorNormal;

    private static float HeightAt(in Triangle t, float x, float z)
    {
        var n = t.Normal;
        return t.A.Y - (n.X * (x - t.A.X) + n.Z * (z - t.A.Z)) / n.Y;
    }

    private static bool ContainsXZ(in Triangle t, float x, float z)
    {
        double side(Vector3 p, Vector3 q) => ((double)q.X - p.X) * ((double)z - p.Z) - ((double)q.Z - p.Z) * ((double)x - p.X);
        var (a, b, c) = (side(t.A, t.B), side(t.B, t.C), side(t.C, t.A));
        return a >= 0 && b >= 0 && c >= 0 || a <= 0 && b <= 0 && c <= 0;
    }

    private static (Vector3, Vector3)[] Edges(Triangle t) => [(t.A, t.B), (t.B, t.C), (t.C, t.A)];

    private List<Triangle> FloodFill()
    {
        // vertices of adjacent triangles are not always exactly the same, since they could be stored in different compressed blocks
        Dictionary<(int, int, int), List<(Vector3 Pos, int ID)>> vertices = [];
        var numVertices = 0;
        int weld(Vector3 v)
        {
            var (x, y, z) = ((int)MathF.Floor(v.X / WeldDistance), (int)MathF.Floor(v.Y / WeldDistance), (int)MathF.Floor(v.Z / WeldDistance));
            for (var dx = -1; dx <= 1; ++dx)
                for (var dy = -1; dy <= 1; ++dy)
                    for (var dz = -1; dz <= 1; ++dz)
                        foreach (var (pos, id) in vertices.GetValueOrDefault((x + dx, y + dy, z + dz), []))
                            if (Vector3.Distance(pos, v) <= WeldDistance)
                                return id;
            vertices.GetOrAdd((x, y, z)).Add((v, numVertices));
            return numVertices++;
        }

        var floors = _mesh.Where(t => IsFloor(t)).ToList();
        Dictionary<(int, int), List<int>> byEdge = [];
        var edges = new (int, int)[floors.Count][];
        const float cellSize = 2;
        Dictionary<(int, int), List<int>> grid = []; // for finding floor at a specific point
        static int cell(float v) => (int)MathF.Floor(v / cellSize);
        for (var i = 0; i < floors.Count; ++i)
        {
            edges[i] = [.. Edges(floors[i]).Select(e => (weld(e.Item1), weld(e.Item2))).Select(e => e.Item1 < e.Item2 ? e : (e.Item2, e.Item1))];
            foreach (var e in edges[i])
                byEdge.GetOrAdd(e).Add(i);
            var (min, max) = (floors[i].Min, floors[i].Max);
            for (var x = cell(min.X); x <= cell(max.X); ++x)
                for (var z = cell(min.Z); z <= cell(max.Z); ++z)
                    grid.GetOrAdd((x, z)).Add(i);
        }

        IEnumerable<int> floorAt(Vector3 p, float maxDistance) => grid.GetValueOrDefault((cell(p.X), cell(p.Z)), []).Where(i => ContainsXZ(floors[i], p.X, p.Z) && Math.Abs(HeightAt(floors[i], p.X, p.Z) - p.Y) <= maxDistance);

        var starting = floorAt(_point, 2).OrderBy(i => Math.Abs(HeightAt(floors[i], _point.X, _point.Z) - _point.Y)).Take(1).ToList();
        if (starting.Count == 0)
            throw new InvalidDataException($"There is no floor within 2 units of {Utils.Vec3String(_point)}");

        var startingHeight = HeightAt(floors[starting[0]], _point.X, _point.Z);
        if (Math.Abs(startingHeight - _point.Y) > 0.1f)
            Console.Error.WriteLine($"WARNING: point is not on the ground, using floor at height {startingHeight:f3}");

        HashSet<int> visited = [.. starting];
        Queue<int> queue = new(starting);
        while (queue.TryDequeue(out var i))
        {
            var sides = Edges(floors[i]);
            for (var e = 0; e < 3; ++e)
            {
                foreach (var next in byEdge[edges[i][e]])
                    if (visited.Add(next))
                        queue.Enqueue(next);

                // look for floor right across the edge: it could be a small step, or triangulation could be different on the other side
                var (a, b) = sides[e];
                var outward = new Vector3(b.Z - a.Z, 0, a.X - b.X);
                if (outward.LengthSquared() == 0)
                    continue;
                outward = Vector3.Normalize(outward) * 0.01f;
                if (Vector3.Dot(outward, floors[i].A + floors[i].B + floors[i].C - 3 * a) > 0)
                    outward = -outward;
                var numSamples = Math.Max(1, (int)(Vector3.Distance(a, b) / 0.5f));
                for (var s = 0; s < numSamples; ++s)
                    foreach (var next in floorAt(Vector3.Lerp(a, b, (s + 0.5f) / numSamples) + outward, _step))
                        if (visited.Add(next))
                            queue.Enqueue(next);
            }
        }
        return [.. visited.Select(i => floors[i])];
    }

    #endregion

    #region walls

    private Paths64 CalculateBounds(List<Triangle> floor, Vector2 center)
    {
        Point64 convert(Vector3 v) => new((v.X - (double)center.X) * Scale, (v.Z - (double)center.Y) * Scale);
        // positive area
        Path64 outline(IEnumerable<Vector3> v)
        {
            Path64 res = [.. v.Select(convert)];
            return Clipper.IsPositive(res) ? res : Clipper.ReversePath(res);
        }

        var obstacles = _mesh.Where(t => !IsFloor(t)).ToList();
        Dictionary<ulong, HashSet<Triangle>> used = [];
        Paths64 all = [];
        foreach (var f in floor)
        {
            Paths64 blocked = [];
            var (min, max) = (f.Min - new Vector3(_hitbox), f.Max + new Vector3(_hitbox));
            foreach (var o in obstacles)
            {
                var (omin, omax) = (o.Min, o.Max);
                if (omin.X > max.X || omax.X < min.X || omin.Z > max.Z || omax.Z < min.Z)
                    continue;

                // part of the obstacle that is at player's height; note that floor might not be flat
                var slice = Clip([o.A, o.B, o.C], v => v.Y - HeightAt(f, v.X, v.Z) - _step);
                slice = Clip(slice, v => HeightAt(f, v.X, v.Z) + _height - v.Y);
                if (slice.Count < 2)
                    continue;

                // vertical walls are just a line when looking from above, so expand the outline rather than the polygon
                var shape = outline(slice);
                Path64 closed = [.. shape, shape[0]];
                Paths64 expanded = [];
                var offset = new ClipperOffset(2, _tolerance * Scale);
                offset.AddPath(closed, JoinType.Round, EndType.Round);
                offset.Execute(_hitbox * Scale, expanded);
                expanded.Add(shape);
                blocked.AddRange(expanded);
                used.GetOrAdd(o.Material).Add(o);
            }

            Paths64 piece = [outline([f.A, f.B, f.C])];
            all.AddRange(blocked.Count > 0 ? Clipper.Difference(piece, Clipper.Union(blocked, FillRule.NonZero), FillRule.NonZero) : piece);
        }
        Console.Error.WriteLine(used.Count > 0 ? $"Walls: {string.Join(", ", used.Select(kv => $"{kv.Value.Count} triangles with material {kv.Key:X}"))}" : "Walls: none");

        // get rid of cracks caused by rounding, then find the part that we've started from - rest can't be reached because of walls
        const double crack = 0.0005 * Scale;
        var merged = Clipper.Union(all, FillRule.NonZero);
        merged = Clipper.InflatePaths(merged, crack, JoinType.Miter, EndType.Polygon);
        merged = Clipper.InflatePaths(merged, -crack, JoinType.Miter, EndType.Polygon);

        var tree = new PolyTree64();
        var clipper = new Clipper64();
        clipper.AddSubject(merged);
        clipper.Execute(ClipType.Union, FillRule.NonZero, tree);
        var start = convert(_point);
        if (FindReachable(tree, start) is not { } reachable)
            throw new InvalidDataException("Starting point is too close to a wall");

        Paths64 res = [reachable.Polygon!];
        for (var i = 0; i < reachable.Count; ++i)
            res.Add(reachable[i].Polygon!);
        res = Clipper.SimplifyPaths(res, _tolerance * Scale);
        res.RemoveAll(p => p.Count < 3);
        return res;
    }

    private static PolyPath64? FindReachable(PolyPath64 parent, Point64 start)
    {
        for (var i = 0; i < parent.Count; ++i)
        {
            var exterior = parent[i];
            if (Clipper.PointInPolygon(start, exterior.Polygon!) == PointInPolygonResult.IsOutside)
                continue;
            for (var j = 0; j < exterior.Count; ++j)
                if (Clipper.PointInPolygon(start, exterior[j].Polygon!) == PointInPolygonResult.IsInside)
                    return FindReachable(exterior[j], start); // could be an island inside the hole
            return exterior;
        }
        return null;
    }

    // keep part of the convex polygon where distance is positive
    private static List<Vector3> Clip(List<Vector3> polygon, Func<Vector3, float> distance)
    {
        List<Vector3> res = [];
        for (var i = 0; i < polygon.Count; ++i)
        {
            var (a, b) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (da, db) = (distance(a), distance(b));
            if (da >= 0)
                res.Add(a);
            if (da >= 0 != db >= 0)
                res.Add(Vector3.Lerp(a, b, da / (da - db)));
        }
        return res;
    }

    private static RelPolygonWithHoles Convert(Paths64 paths)
    {
        static IEnumerable<WDir> contour(Path64 p) => p.Select(v => new WDir((float)(v.X / Scale), (float)(v.Y / Scale)));
        var res = new RelPolygonWithHoles([.. contour(paths[0])]);
        foreach (var hole in paths.Skip(1))
            res.AddHole(contour(hole));
        return res;
    }

    #endregion

    #region validation

    private void CompareToReplays(RelPolygonWithHoles poly, Vector2 center)
    {
        var calculated = new RelSimplifiedComplexPolygon([poly]);
        List<WPos> positions = [];
        BossModule? module = null;
        foreach (var path in _replays)
        {
            var replay = HeadlessHost.ParseReplay(path);
            foreach (var e in replay.Encounters.Where(e => _oid == 0 || e.OID == _oid))
            {
                module ??= BossModuleRegistry.CreateModuleForTimeline(e.OID);
                var (start, end) = (e.Time.Start.AddSeconds(_from), _to < e.Time.Duration ? e.Time.Start.AddSeconds(_to) : e.Time.End);
                // everyone else's movement is interpolated, so they can appear to clip through walls
                var id = replay.Ops.OfType<PartyState.OpModify>().LastOrDefault(op => op.Slot == PartyState.PlayerSlot && op.Member.InstanceId != 0 && op.Timestamp <= e.Time.Start)?.Member.InstanceId ?? 0;
                if (replay.FindParticipant(id, e.Time.Start) is { } p)
                    positions.AddRange(p.PosRotHistory.Where(kv => kv.Key >= start && kv.Key <= end && !p.DeadAt(kv.Key) && Math.Abs(kv.Value.Y - _point.Y) < 1).Select(kv => new WPos(kv.Value.X, kv.Value.Z)));
            }
        }
        Console.Error.WriteLine($"Recorded player positions: {positions.Count}");
        if (positions.Count == 0)
            return;

        Report("calculated", calculated, new(center));
        if (module?.Bounds is ArenaBoundsCustom custom)
            Report("module", custom.Poly, module.Center);

        void Report(string name, RelSimplifiedComplexPolygon shape, WPos origin)
        {
            var outside = positions.Select(p => p - origin).Where(p => !shape.Contains(p)).Select(p => DistanceToEdge(shape, p)).Order().ToList();
            var area = shape.Triangulate().Sum(t => Math.Abs((t.B - t.A).Cross(t.C - t.A)) / 2);
            Console.Error.WriteLine($"  {name}: area {area:f2}, {outside.Count} positions outside ({100.0 * outside.Count / positions.Count:f3}%); more than 0.01: {outside.Count(d => d > 0.01f)}, 0.05: {outside.Count(d => d > 0.05f)}, 0.1: {outside.Count(d => d > 0.1f)}, 0.5: {outside.Count(d => d > 0.5f)}; max {(outside.Count > 0 ? outside[^1] : 0):f3}");
            // if player was running along the walls, there should be a lot of positions right at the edge
            var inside = positions.Select(p => p - origin).Where(shape.Contains).Select(p => DistanceToEdge(shape, p)).Order().ToList();
            Console.Error.WriteLine($"    inside, closest to the edge: {(inside.Count > 0 ? inside[0] : 0):f4}; within 0.005: {inside.Count(d => d < 0.005f)}, 0.02: {inside.Count(d => d < 0.02f)}, 0.1: {inside.Count(d => d < 0.1f)}, 0.2: {inside.Count(d => d < 0.2f)}");
        }
    }

    private static float DistanceToEdge(RelSimplifiedComplexPolygon shape, WDir p)
    {
        var res = float.MaxValue;
        void contour(ReadOnlySpan<WDir> c)
        {
            for (var i = 0; i < c.Length; ++i)
            {
                var (a, b) = (c[i], c[(i + 1) % c.Length]);
                var ab = b - a;
                var t = ab.LengthSq() > 0 ? Math.Clamp((p - a).Dot(ab) / ab.LengthSq(), 0, 1) : 0;
                res = Math.Min(res, (p - (a + ab * t)).Length());
            }
        }
        foreach (var part in shape.Parts)
        {
            contour(part.Exterior);
            foreach (var h in part.Holes)
                contour(part.Interior(h));
        }
        return res;
    }

    #endregion
}
#endif
