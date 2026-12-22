using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace BossMod;

// note on coordinate systems:
// - world coordinates - X points West to East, Z points North to South - so SE is corner with both maximal coords, NW is corner with both minimal coords
//                       rotation 0 corresponds to South, and increases counterclockwise (so East is +pi/2, North is pi, West is -pi/2)
// - camera azimuth 0 correpsonds to camera looking North and increases counterclockwise
// - screen coordinates - X points left to right, Y points top to bottom
public sealed class MiniArena(BossModuleConfig config, WPos center, ArenaBounds bounds)
{
    public readonly BossModuleConfig Config = config;
    private WPos _center = center;
    private readonly TriangulationCache _triCache = new();

    public WPos Center
    {
        get => _center;
        set
        {
            if (_center != value)
            {
                _center = value;
                _triCache.Invalidate();
            }
        }
    }

    public ArenaBounds Bounds
    {
        get;
        set
        {
            if (!ReferenceEquals(field, value))
            {
                field = value;
                _triCache.Invalidate();
            }
        }
    } = bounds;

    // replaces the configured radar scale, e.g. for the replay viewer's own arena scale
    public float? ScaleOverride;
    public float EffectiveScale => ScaleOverride is { } scale ? ImGuiHelpers.GlobalScale * scale : Config.EffectiveArenaScale;

    public float ScreenHalfSize => 150 * EffectiveScale;
    public float ScreenMarginSize => 20 * EffectiveScale;

    // these are set at the beginning of each draw
    public Vector2 ScreenCenter { get; private set; }
    public Angle CameraAzimuth { get; private set; }
    private float _cameraSinAzimuth;
    private float _cameraCosAzimuth = 1;

    public bool InBounds(WPos position) => Bounds.Contains(position - Center);
    public VBool InBounds(WVec position) => Bounds.Contains(position - Center);
    public WPos ClampToBounds(WPos position) => Center + Bounds.ClampToBounds(position - Center);
    public WVec ClampToBounds(WVec position) => new WVec(Center) + Bounds.ClampToBounds(position - Center);
    public float IntersectRayBounds(WPos rayOrigin, WDir rayDir) => Bounds.IntersectRay(rayOrigin - Center, rayDir);
    public VFloat IntersectRayBounds(WVec rayOrigin, WVec rayDir) => Bounds.IntersectRay(rayOrigin - Center, rayDir);

    public string DrawCacheStats() => _triCache.Stats();

    // prepare for drawing - set up internal state, clip rect etc.
    public void Begin(Angle cameraAzimuth)
    {
        var centerOffset = new Vector2(ScreenMarginSize + (Config.AddSlackForRotations ? 1.5f : 1.0f) * ScreenHalfSize);
        var fullSize = 2 * centerOffset;
        var cursor = ImGui.GetCursorScreenPos();
        ImGui.Dummy(fullSize);

        if (Bounds.ScreenHalfSize != ScreenHalfSize)
        {
            Bounds.ScreenHalfSize = ScreenHalfSize;
            _triCache.Invalidate();
        }
        else
        {
            _triCache.NextFrame();
        }
        ScreenCenter = cursor + centerOffset;
        CameraAzimuth = cameraAzimuth;
        _cameraSinAzimuth = cameraAzimuth.Sin();
        _cameraCosAzimuth = cameraAzimuth.Cos();
        //var camWorld = SharpDX.Matrix.RotationYawPitchRoll(azimuth, altitude, 0);
        //camWorld.Row4 = camWorld.Row3 * WorldHalfSize;
        //camWorld.M44 = 1;
        //CameraView = SharpDX.Matrix.Invert(camWorld);

        var wmin = ImGui.GetWindowPos();
        var wmax = wmin + ImGui.GetWindowSize();
        ImGui.GetWindowDrawList().PushClipRect(Vector2.Max(cursor, wmin), Vector2.Min(cursor + fullSize, wmax));
        if (Config.OpaqueArenaBackground)
        {
            Zone(Bounds.ShapeTriangulation, ArenaColor.Background);
        }
    }

    // if you are 100% sure your primitive does not need clipping, you can use drawlist api directly
    // this helper allows converting world-space coords to screen-space ones
    public Vector2 WorldPositionToScreenPosition(WPos p)
    {
        return ScreenCenter + WorldOffsetToScreenOffset(p - Center);
        //var viewPos = SharpDX.Vector3.Transform(new SharpDX.Vector3(worldOffset.X, 0, worldOffset.Z), CameraView);
        //return ScreenHalfSize * new Vector2(viewPos.X / viewPos.Z, viewPos.Y / viewPos.Z);
        //return ScreenHalfSize * new Vector2(viewPos.X, viewPos.Y) / WorldHalfSize;
    }

    // inverse of WorldPositionToScreenPosition, e.g. for picking a point on the arena with the mouse
    public WPos ScreenPositionToWorldPosition(Vector2 p)
    {
        var off = (p - ScreenCenter) * Bounds.Radius / ScreenHalfSize;
        var x = off.X * _cameraCosAzimuth + off.Y * _cameraSinAzimuth;
        var z = off.Y * _cameraCosAzimuth - off.X * _cameraSinAzimuth;
        return Center + new WDir(x, z);
    }

    // this is useful for drawing on margins (TODO better api)
    public Vector2 RotatedCoords(Vector2 coords)
    {
        var x = coords.X * _cameraCosAzimuth - coords.Y * _cameraSinAzimuth;
        var y = coords.Y * _cameraCosAzimuth + coords.X * _cameraSinAzimuth;
        return new(x, y);
    }

    private Vector2 WorldOffsetToScreenOffset(WDir worldOffset)
    {
        return ScreenHalfSize * RotatedCoords(worldOffset.ToVec2()) / Bounds.Radius;
    }

    // unclipped primitive rendering that accept world-space positions; thin convenience wrappers around drawlist api
    public void AddLine(WPos a, WPos b, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        ImGui.GetWindowDrawList().AddLine(WorldPositionToScreenPosition(a), WorldPositionToScreenPosition(b), color != 0 ? color : ArenaColor.Danger, thickness);
    }

    public void AddLineWithShadow(WPos a, WPos b, uint color, float thickness = 1)
    {
        if (Config.ShowOutlinesAndShadows)
            AddLine(a, b, 0xFF000000, thickness + 1);
        AddLine(a, b, color, thickness);
    }

    public void AddTriangle(WPos p1, WPos p2, WPos p3, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        ImGui.GetWindowDrawList().AddTriangle(WorldPositionToScreenPosition(p1), WorldPositionToScreenPosition(p2), WorldPositionToScreenPosition(p3), color != 0 ? color : ArenaColor.Danger, thickness);
    }

    public void AddTriangleFilled(WPos p1, WPos p2, WPos p3, uint color)
    {
        ImGui.GetWindowDrawList().AddTriangleFilled(WorldPositionToScreenPosition(p1), WorldPositionToScreenPosition(p2), WorldPositionToScreenPosition(p3), color != 0 ? color : ArenaColor.Danger);
    }

    public void AddQuad(WPos p1, WPos p2, WPos p3, WPos p4, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        ImGui.GetWindowDrawList().AddQuad(WorldPositionToScreenPosition(p1), WorldPositionToScreenPosition(p2), WorldPositionToScreenPosition(p3), WorldPositionToScreenPosition(p4), color != 0 ? color : ArenaColor.Danger, thickness);
    }

    public void AddQuadFilled(WPos p1, WPos p2, WPos p3, WPos p4, uint color)
    {
        ImGui.GetWindowDrawList().AddQuadFilled(WorldPositionToScreenPosition(p1), WorldPositionToScreenPosition(p2), WorldPositionToScreenPosition(p3), WorldPositionToScreenPosition(p4), color != 0 ? color : ArenaColor.Danger);
    }

    public void AddRect(WPos origin, WDir direction, float lenFront, float lenBack, float halfWidth, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        var side = halfWidth * direction.OrthoR();
        var front = origin + lenFront * direction;
        var back = origin - lenBack * direction;
        AddQuad(front + side, front - side, back - side, back + side, color, thickness);
    }

    public void AddCircle(WPos center, float radius, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        ImGui.GetWindowDrawList().AddCircle(WorldPositionToScreenPosition(center), radius / Bounds.Radius * ScreenHalfSize, color != 0 ? color : ArenaColor.Danger, 0, thickness);
    }

    public void AddCircleWithShadow(WPos center, float radius, uint color, float thickness = 1)
    {
        if (Config.ShowOutlinesAndShadows)
            AddCircle(center, radius, 0xFF000000, thickness + 1);
        AddCircle(center, radius, color, thickness);
    }

    public void AddCircleFilled(WPos center, float radius, uint color)
    {
        ImGui.GetWindowDrawList().AddCircleFilled(WorldPositionToScreenPosition(center), radius / Bounds.Radius * ScreenHalfSize, color != 0 ? color : ArenaColor.Danger);
    }

    public void AddCone(WPos center, float radius, Angle centerDirection, Angle halfAngle, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        var sCenter = WorldPositionToScreenPosition(center);
        var sDir = MathF.PI / 2 - centerDirection.Rad + CameraAzimuth.Rad;
        var drawlist = ImGui.GetWindowDrawList();
        drawlist.PathLineTo(sCenter);
        drawlist.PathArcTo(sCenter, radius / Bounds.Radius * ScreenHalfSize, sDir - halfAngle.Rad, sDir + halfAngle.Rad);
        drawlist.PathStroke(color != 0 ? color : ArenaColor.Danger, ImDrawFlags.Closed, thickness);
    }

    public void AddDonutCone(WPos center, float innerRadius, float outerRadius, Angle centerDirection, Angle halfAngle, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        var sCenter = WorldPositionToScreenPosition(center);
        var sDir = MathF.PI / 2 - centerDirection.Rad + CameraAzimuth.Rad;
        var drawlist = ImGui.GetWindowDrawList();
        drawlist.PathArcTo(sCenter, innerRadius / Bounds.Radius * ScreenHalfSize, sDir + halfAngle.Rad, sDir - halfAngle.Rad);
        drawlist.PathArcTo(sCenter, outerRadius / Bounds.Radius * ScreenHalfSize, sDir - halfAngle.Rad, sDir + halfAngle.Rad);
        drawlist.PathStroke(color != 0 ? color : ArenaColor.Danger, ImDrawFlags.Closed, thickness);
    }

    public void AddPolygon(ReadOnlySpan<WPos> vertices, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        foreach (var p in vertices)
            PathLineTo(p);
        PathStroke(true, color != 0 ? color : ArenaColor.Danger, thickness);
    }

    public void AddPolygon(IEnumerable<WPos> vertices, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        foreach (var p in vertices)
            PathLineTo(p);
        PathStroke(true, color != 0 ? color : ArenaColor.Danger, thickness);
    }

    public void AddPolygonTransformed(WPos center, WDir rotation, ReadOnlySpan<WDir> vertices, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        foreach (var p in vertices)
            PathLineTo(center + p.Rotate(rotation));
        PathStroke(true, color != 0 ? color : ArenaColor.Danger, thickness);
    }

    public void AddComplexPolygon(WPos center, WDir rotation, RelSimplifiedComplexPolygon poly, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;

        foreach (var part in poly.Parts)
        {
            AddPolygonTransformed(center, rotation, part.Exterior, color, thickness);
            foreach (var h in part.Holes)
                AddPolygonTransformed(center, rotation, part.Interior(h), color, thickness);
        }
    }

    // path api: add new point to path; this adds new edge from last added point, or defines first vertex if path is empty
    public void PathLineTo(WPos p)
    {
        ImGui.GetWindowDrawList().PathLineToMergeDuplicate(WorldPositionToScreenPosition(p));
    }

    // adds a bunch of points corresponding to arc - if path is non empty, this adds an edge from last point to first arc point
    public void PathArcTo(WPos center, float radius, float amin, float amax)
    {
        ImGui.GetWindowDrawList().PathArcTo(WorldPositionToScreenPosition(center), radius / Bounds.Radius * ScreenHalfSize, MathF.PI / 2 - amin + CameraAzimuth.Rad, MathF.PI / 2 - amax + CameraAzimuth.Rad);
    }

    public void PathStroke(bool closed, uint color, float thickness = 1)
    {
        thickness *= Config.ThicknessScale;
        ImGui.GetWindowDrawList().PathStroke(color != 0 ? color : ArenaColor.Danger, closed ? ImDrawFlags.Closed : ImDrawFlags.None, thickness);
    }

    public void PathFillConvex(uint color)
    {
        ImGui.GetWindowDrawList().PathFillConvex(color != 0 ? color : ArenaColor.Danger);
    }

    // draw clipped & triangulated zone
    public void Zone(List<RelTriangle> triangulation, uint color)
    {
        var drawlist = ImGui.GetWindowDrawList();
        var restoreFlags = drawlist.Flags;
        drawlist.Flags &= ~ImDrawListFlags.AntiAliasedFill;
        foreach (var tri in triangulation)
            drawlist.AddTriangleFilled(ScreenCenter + WorldOffsetToScreenOffset(tri.A), ScreenCenter + WorldOffsetToScreenOffset(tri.B), ScreenCenter + WorldOffsetToScreenOffset(tri.C), color != 0 ? color : ArenaColor.AOE);
        drawlist.Flags = restoreFlags;
    }

    // draw zones - these are filled primitives clipped to arena border; note that triangulation is cached
    public void ZoneCone(WPos center, float innerRadius, float outerRadius, Angle centerDirection, Angle halfAngle, uint color)
        => Zone(_triCache[(1, center, innerRadius, outerRadius, centerDirection, halfAngle)] ??= Bounds.ClipAndTriangulateCone(center - Center, innerRadius, outerRadius, centerDirection, halfAngle), color);
    public void ZoneCircle(WPos center, float radius, uint color)
        => Zone(_triCache[(2, center, radius)] ??= Bounds.ClipAndTriangulateCircle(center - Center, radius), color);
    public void ZoneDonut(WPos center, float innerRadius, float outerRadius, uint color)
        => Zone(_triCache[(3, center, innerRadius, outerRadius)] ??= Bounds.ClipAndTriangulateDonut(center - Center, innerRadius, outerRadius), color);
    public void ZoneTri(WPos a, WPos b, WPos c, uint color)
        => Zone(_triCache[(4, a, b, c)] ??= Bounds.ClipAndTriangulateTri(a - Center, b - Center, c - Center), color);
    public void ZoneIsoscelesTri(WPos apex, WDir height, WDir halfBase, uint color)
        => Zone(_triCache[(5, apex, height, halfBase)] ??= Bounds.ClipAndTriangulateIsoscelesTri(apex - Center, height, halfBase), color);
    public void ZoneIsoscelesTri(WPos apex, Angle direction, Angle halfAngle, float height, uint color)
        => Zone(_triCache[(6, apex, direction, halfAngle, height)] ??= Bounds.ClipAndTriangulateIsoscelesTri(apex - Center, direction, halfAngle, height), color);
    public void ZoneRect(WPos origin, WDir direction, float lenFront, float lenBack, float halfWidth, uint color)
        => Zone(_triCache[(7, origin, direction, lenFront, lenBack, halfWidth)] ??= Bounds.ClipAndTriangulateRect(origin - Center, direction, lenFront, lenBack, halfWidth), color);
    public void ZoneRect(WPos origin, Angle direction, float lenFront, float lenBack, float halfWidth, uint color)
        => Zone(_triCache[(8, origin, direction, lenFront, lenBack, halfWidth)] ??= Bounds.ClipAndTriangulateRect(origin - Center, direction, lenFront, lenBack, halfWidth), color);
    public void ZoneRect(WPos start, WPos end, float halfWidth, uint color)
        => Zone(_triCache[(9, start, end, halfWidth)] ??= Bounds.ClipAndTriangulateRect(start - Center, end - Center, halfWidth), color);
    public void ZoneComplex(WPos origin, Angle direction, RelSimplifiedComplexPolygon poly, uint color)
        => Zone(_triCache[(10, origin, direction, poly)] ?? Bounds.ClipAndTriangulate(poly.Transform(origin - Center, direction.ToDirection())), color);
    public void ZonePoly(object key, IEnumerable<WPos> contour, uint color)
        => Zone(_triCache[(11, key)] ??= Bounds.ClipAndTriangulate(contour.Select(p => p - Center)), color);
    public void ZoneRelPoly(object key, IEnumerable<WDir> relContour, uint color)
        => Zone(_triCache[(12, key)] ??= Bounds.ClipAndTriangulate(relContour), color);

    public void TextScreen(Vector2 center, string text, uint color, float fontSize = 17)
    {
        var size = ImGui.CalcTextSizeA(ImGui.GetFont(), fontSize, 1000, -1, text, out _) * Config.EffectiveArenaScale;
        ImGui.GetWindowDrawList().AddText(ImGui.GetFont(), fontSize * Config.EffectiveArenaScale, center - size / 2, color, $"{text}");
    }

    public void TextWorld(WPos center, string text, uint color, float fontSize = 17)
    {
        TextScreen(WorldPositionToScreenPosition(center), text, color, fontSize);
    }

    public void TextWorldWithShadow(WPos center, string text, uint color, float fontSize = 17)
    {
        if (Config.ShowOutlinesAndShadows)
            TextWorld(center, text, 0xFF000000, fontSize + 3);
        TextWorld(center, text, color, fontSize);
    }

    public void IconScreen(Vector2 center, FontAwesomeIcon icon, uint color, float fontSize = 17)
    {
        var size = ImGui.CalcTextSizeA(Service.UiBuilder.FontIcon, fontSize, float.MaxValue, float.MaxValue, icon.ToIconString(), out var i);
        size.X -= i * 0.5f;
        ImGui.GetWindowDrawList().AddText(Service.UiBuilder.FontIcon, fontSize, center - size / 2, color, icon.ToIconString());
    }

    public void IconWorld(WPos center, FontAwesomeIcon icon, uint color, float fontSize = 17)
    {
        IconScreen(WorldPositionToScreenPosition(center), icon, color, fontSize);
    }

    // high level utilities
    // draw arena border
    public void Border(uint color)
    {
        var dl = ImGui.GetWindowDrawList();
        foreach (var p in Bounds.ShapeSimplified.Parts)
        {
            foreach (var off in p.Exterior)
                dl.PathLineTo(ScreenCenter + WorldOffsetToScreenOffset(off));
            dl.PathStroke(color, ImDrawFlags.Closed, 2);

            foreach (var i in p.Holes)
            {
                foreach (var off in p.Interior(i))
                    dl.PathLineTo(ScreenCenter + WorldOffsetToScreenOffset(off));
                dl.PathStroke(color, ImDrawFlags.Closed, 2);
            }
        }
    }

    public void CardinalNames()
    {
        var offCenter = ScreenHalfSize + ScreenMarginSize / 2;
        var offS = RotatedCoords(new(0, offCenter));
        var offE = RotatedCoords(new(offCenter, 0));
        var nColor = Config.HighlightN ? ArenaColor.HighlightN : ArenaColor.Border;
        TextScreen(ScreenCenter - offS, "N", nColor, Config.CardinalsFontSize);
        TextScreen(ScreenCenter + offS, "S", ArenaColor.Border, Config.CardinalsFontSize);
        TextScreen(ScreenCenter + offE, "E", ArenaColor.Border, Config.CardinalsFontSize);
        TextScreen(ScreenCenter - offE, "W", ArenaColor.Border, Config.CardinalsFontSize);
    }

    const float ActorLenFront = 0.7f;
    const float ActorLenBack = 0.35f;
    const float ActorLenSide = 0.433f;

    (WPos, WPos, WPos) ActorTri(WPos position, Angle rotation)
    {
        var dir = rotation.ToDirection();
        var normal = dir.OrthoR();

        var lenFront = ActorLenFront;
        var lenBack = ActorLenBack;
        var lenSide = ActorLenSide;

        var scale = Config.ActorScale;

        if (!Config.ActorDynamicScale)
            // draw actor as if we're in an arena of radius 20 (feels like the most common arena size)
            scale *= Bounds.Radius / 20f;

        lenFront *= scale;
        lenBack *= scale;
        lenSide *= scale;

        return (position + lenFront * dir, position - lenBack * dir + lenSide * normal, position - lenBack * dir - lenSide * normal);
    }

    // draw actor representation
    public void ActorInsideBounds(WPos position, Angle rotation, uint color)
    {
        var (x, y, z) = ActorTri(position, rotation);

        if (Config.ShowOutlinesAndShadows)
            AddTriangle(x, y, z, 0xFF000000, 2);
        AddTriangleFilled(x, y, z, color);
    }

    public void ActorOutsideBounds(WPos position, Angle rotation, uint color)
    {
        var (x, y, z) = ActorTri(position, rotation);
        AddTriangle(x, y, z, color);
    }

    public void ActorProjected(WPos from, WPos to, Angle rotation, uint color)
    {
        if (InBounds(to))
        {
            // projected position is inside bounds
            ActorInsideBounds(to, rotation, color);
            return;
        }

        var dir = to - from;
        var l = dir.Length();
        if (l == 0)
            return; // can't determine projection direction

        dir /= l;
        var t = IntersectRayBounds(from, dir);
        if (t < l)
            ActorOutsideBounds(from + t * dir, rotation, color);
    }

    public void Actor(WPos position, Angle rotation, uint color)
    {
        if (InBounds(position))
            ActorInsideBounds(position, rotation, color);
        else
            ActorOutsideBounds(ClampToBounds(position), rotation, color);
    }

    public void Actor(Actor? actor, uint color, bool allowDeadAndUntargetable = false)
    {
        if (actor != null && !actor.IsDestroyed && (allowDeadAndUntargetable || actor.IsTargetable && !actor.IsDead))
            Actor(actor.Position, actor.Rotation, color);
    }

    public void Actors(IEnumerable<Actor> actors, uint color, bool allowDeadAndUntargetable = false)
    {
        foreach (var a in actors)
            Actor(a, color, allowDeadAndUntargetable);
    }

    public void End()
    {
        ImGui.GetWindowDrawList().PopClipRect();
    }
}
