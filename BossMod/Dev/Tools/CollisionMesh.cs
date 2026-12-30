#if DEBUG
using Lumina.Data;
using Lumina.Data.Files;
using Lumina.Data.Parsing.Layer;
using System.IO;

namespace BossMod.Dev.Tools;

// collision of a zone, read directly from game files; this is the same data that the game uses for player movement
// most of it is static, but some colliders belong to layout objects that are controlled by the server (barriers that appear during the fight, moving platforms, etc.)
// there's no way to know when these are active, so they are returned separately
public static class CollisionMesh
{
    // vertices are in clockwise order when looking against the normal, so floors have positive Y
    public readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, ulong Material)
    {
        public Vector3 Normal => Vector3.Normalize(Vector3.Cross(B - A, C - A));
        public Vector3 Min => Vector3.Min(A, Vector3.Min(B, C));
        public Vector3 Max => Vector3.Max(A, Vector3.Max(B, C));
        public bool IsDegenerate => Vector3.Cross(B - A, C - A).LengthSquared() < 1e-10f;
    }

    // id is the instance id of the top-level layout object, all colliders that belong to it are combined
    public sealed record class LayoutObject(uint ID, string Layer, string Asset, Vector3 Position, List<Triangle> Triangles, List<string> Unsupported);

    private static readonly string[] _layoutFiles = ["bg", "planmap", "planevent", "planlive"];
    private const int MaxLayoutDepth = 8;

    private const int ListEntrySize = 32;
    private const int FileHeaderSize = 16;
    private const int NodeHeaderSize = 48;
    private const int PrimitiveSize = 12;

    // returns all triangles from mesh files that are within radius of the point; bg is TerritoryType.Bg
    public static List<Triangle> Load(string bg, Vector3 center, float radius)
    {
        var dir = $"bg/{bg[..bg.IndexOf("/level/", StringComparison.Ordinal)]}/collision";
        var list = ReadFile($"{dir}/list.pcb");
        List<Triangle> res = [];

        // header has the same size as an entry: number of entries, then bounds of the whole zone
        var count = BitConverter.ToInt32(list, 0);
        for (var i = 1; i <= count; ++i)
        {
            var offset = i * ListEntrySize;
            var min = ReadVec3(list, offset + 4);
            var max = ReadVec3(list, offset + 16);
            if (min.X > center.X + radius || max.X < center.X - radius || min.Z > center.Z + radius || max.Z < center.Z - radius)
                continue;

            res.AddRange(ReadMesh($"{dir}/tr{BitConverter.ToInt32(list, offset):d4}.pcb"));
        }

        return res;
    }

    // returns objects that are not a part of static collision and have at least one collider within radius of the point
    public static List<LayoutObject> LoadLayout(string bg, Vector3 center, float radius)
    {
        List<LayoutObject> res = [];
        foreach (var name in _layoutFiles)
        {
            if (Service.LuminaGameData.GetFile<LgbFile>($"bg/{bg[..bg.LastIndexOf('/')]}/{name}.lgb") is not { } file)
                continue;
            foreach (var layer in file.Layers)
            {
                foreach (var obj in layer.InstanceObjects)
                {
                    // note: background parts that are placed directly in the zone are already included in static collision
                    if (obj.Object is not (LayerCommon.SharedGroupInstanceObject or LayerCommon.CollisionBoxInstanceObject))
                        continue;
                    var transform = Transform(obj);
                    var res1 = new LayoutObject(obj.InstanceId, $"{name}/{layer.Name}", obj.Object is LayerCommon.SharedGroupInstanceObject sg ? Path.GetFileName(sg.AssetPath) : "collision box", transform.Translation, [], []);
                    AddLayoutObject(res1, obj, transform, 0);
                    if (res1.Triangles.Any(t => InRange(t, center, radius)) || res1.Unsupported.Count > 0 && Vector3.Distance(res1.Position, center) < radius)
                        res.Add(res1);
                }
            }
        }
        return res;
    }

    private static bool InRange(in Triangle t, Vector3 center, float radius)
    {
        var closest = Vector3.Clamp(center, t.Min, t.Max);
        return new Vector2(closest.X - center.X, closest.Z - center.Z).LengthSquared() < radius * radius && Math.Abs(closest.Y - center.Y) < 5;
    }

    // rotation order doesn't matter in practice, objects with colliders are almost always rotated around a single axis
    private static Matrix4x4 Transform(in LayerCommon.InstanceObject obj)
    {
        var (t, r, s) = (obj.Transform.Translation, obj.Transform.Rotation, obj.Transform.Scale);
        return Matrix4x4.CreateScale(s.X, s.Y, s.Z) * Matrix4x4.CreateRotationX(r.X) * Matrix4x4.CreateRotationY(r.Y) * Matrix4x4.CreateRotationZ(r.Z) * Matrix4x4.CreateTranslation(t.X, t.Y, t.Z);
    }

    private static void AddLayoutObject(LayoutObject res, in LayerCommon.InstanceObject obj, Matrix4x4 world, int depth)
    {
        void add(IEnumerable<Triangle> triangles) => res.Triangles.AddRange(triangles.Select(t => new Triangle(Vector3.Transform(t.A, world), Vector3.Transform(t.B, world), Vector3.Transform(t.C, world), t.Material)));

        switch (obj.Object)
        {
            case LayerCommon.SharedGroupInstanceObject group:
                if (depth < MaxLayoutDepth && Service.LuminaGameData.GetFile<SgbFile>(group.AssetPath) is { } file)
                    foreach (var child in file.LayerGroups.SelectMany(g => g.Layers).SelectMany(l => l.InstanceObjects))
                        AddLayoutObject(res, child, Transform(child) * world, depth + 1);
                break;
            case LayerCommon.CollisionBoxInstanceObject box:
                if (box.ParentData.TriggerBoxShape == TriggerBoxShape.TriggerBoxShapeBox)
                    add(Box(box.Attribute));
                else
                    res.Unsupported.Add(box.ParentData.TriggerBoxShape.ToString()); // TODO: lumina doesn't seem to read mesh path correctly
                break;
            case LayerCommon.BGInstanceObject part:
                if (part.CollisionType == ModelCollisionType.Replace && part.CollisionAssetPath.Length > 0)
                    add(ReadMesh(part.CollisionAssetPath));
                else if (part.CollisionType != ModelCollisionType.None)
                    res.Unsupported.Add($"{part.CollisionType} {part.CollisionAssetPath}");
                break;
        }
    }

    // see ColliderBox in clientstructs, scale is half-extent
    private static IEnumerable<Triangle> Box(ulong material)
    {
        for (var axis = 0; axis < 3; ++axis)
        {
            foreach (var side in new[] { -1, 1 })
            {
                Vector3 corner(int u, int v)
                {
                    var res = Vector3.Zero;
                    res[axis] = side;
                    res[(axis + 1) % 3] = u * side; // keep normals pointing outside
                    res[(axis + 2) % 3] = v;
                    return res;
                }
                yield return new(corner(-1, -1), corner(1, -1), corner(1, 1), material);
                yield return new(corner(-1, -1), corner(1, 1), corner(-1, 1), material);
            }
        }
    }

    private static List<Triangle> ReadMesh(string path)
    {
        var data = ReadFile(path);
        var version = BitConverter.ToInt32(data, 4);
        if (version is not (1 or 4))
            throw new InvalidDataException($"{path}: unsupported version {version}");
        List<Triangle> res = [];
        ReadNode(data, FileHeaderSize, res);
        if (res.Count != BitConverter.ToInt32(data, 12))
            throw new InvalidDataException($"{path}: unexpected number of triangles");
        return res;
    }

    // see MeshPCB.FileNode in clientstructs
    private static void ReadNode(byte[] data, int node, List<Triangle> result)
    {
        var child1 = BitConverter.ToInt32(data, node + 0x08);
        var child2 = BitConverter.ToInt32(data, node + 0x0C);
        var min = ReadVec3(data, node + 0x10);
        var max = ReadVec3(data, node + 0x1C);
        var numCompressed = BitConverter.ToUInt16(data, node + 0x28);
        var numPrims = BitConverter.ToUInt16(data, node + 0x2A);
        var numRaw = BitConverter.ToUInt16(data, node + 0x2C);

        var raw = node + NodeHeaderSize;
        var compressed = raw + 12 * numRaw;
        var prims = compressed + 6 * numCompressed;
        var scale = (max - min) / 65535f;

        Vector3 vertex(int index)
        {
            if (index < numRaw)
                return ReadVec3(data, raw + 12 * index);
            var o = compressed + 6 * (index - numRaw);
            return min + scale * new Vector3(BitConverter.ToUInt16(data, o), BitConverter.ToUInt16(data, o + 2), BitConverter.ToUInt16(data, o + 4));
        }

        for (var i = 0; i < numPrims; ++i)
        {
            var p = prims + PrimitiveSize * i;
            result.Add(new(vertex(data[p]), vertex(data[p + 1]), vertex(data[p + 2]), BitConverter.ToUInt64(data, p + 4)));
        }

        if (child1 != 0)
            ReadNode(data, node + child1, result);
        if (child2 != 0)
            ReadNode(data, node + child2, result);
    }

    private static byte[] ReadFile(string path) => Service.LuminaGameData.GetFile<FileResource>(path)?.Data ?? throw new InvalidDataException($"{path} does not exist");
    private static Vector3 ReadVec3(byte[] data, int offset) => new(BitConverter.ToSingle(data, offset), BitConverter.ToSingle(data, offset + 4), BitConverter.ToSingle(data, offset + 8));
}
#endif
