using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace BossMod.ReplayVisualization;

// magnifying glass for the replay window: positions around the cursor are spread out, arrows keep their size, so actors close to each other come apart
// zooming can't separate actors standing on the same spot, so those get a count
static class ReplayMagnifier
{
    private const float Zoom = 4;

    public static float HalfSize => 90 * ImGuiHelpers.GlobalScale;

    public static void Draw(MiniArena arena, WorldState ws, int povSlot, WPos? nearest, WPos? rulerStart, WPos? rulerEnd)
    {
        var mouse = ImGui.GetMousePos();
        var half = new Vector2(HalfSize);
        Vector2 toLens(WPos p) => mouse + (arena.WorldPositionToScreenPosition(p) - mouse) * Zoom;

        ImGui.SetNextWindowPos(mouse - half);
        ImGui.SetNextWindowSize(2 * half);
        ImGui.SetNextWindowBgAlpha(1);
        ImGui.Begin("##replay_magnifier", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.Tooltip);
        var dl = ImGui.GetWindowDrawList();
        dl.PushClipRect(mouse - half, mouse + half);

        foreach (var part in arena.Bounds.ShapeSimplified.Parts)
        {
            DrawContour(dl, part.Exterior, arena.Center, toLens);
            foreach (var hole in part.Holes)
                DrawContour(dl, part.Interior(hole), arena.Center, toLens);
        }

        if (rulerStart is { } a)
            dl.AddLine(toLens(a), rulerEnd is { } b ? toLens(b) : mouse, 0xff00ffff, 2);

        var pov = ws.Party[povSlot];
        var limit = HalfSize + 20 * ImGuiHelpers.GlobalScale;
        foreach (var spot in ws.Actors.GroupBy(a => (MathF.Round(a.Position.X, 1), MathF.Round(a.Position.Z, 1))))
        {
            var center = toLens(spot.First().Position);
            if (Math.Abs(center.X - mouse.X) > limit || Math.Abs(center.Y - mouse.Y) > limit)
                continue;

            var count = 0;
            // players last, so they stay visible on top of helpers
            foreach (var actor in spot.OrderBy(a => a == pov ? 2 : a.Type == ActorType.Player ? 1 : 0))
            {
                var ahead = toLens(actor.Position + actor.Rotation.ToDirection()) - toLens(actor.Position);
                DrawArrow(dl, center, Vector2.Normalize(ahead), actor == pov ? ArenaColor.PC : actor.Type == ActorType.Player ? ArenaColor.PlayerGeneric : ArenaColor.Object);
                ++count;
            }
            if (count > 1)
            {
                var text = $"x{count}";
                var pos = center + new Vector2(9, -18) * ImGuiHelpers.GlobalScale;
                dl.AddRectFilled(pos - new Vector2(2, 0), pos + ImGui.CalcTextSize(text) + new Vector2(2, 0), 0xd0000000, 3);
                dl.AddText(pos, 0xffffffff, text);
            }
        }

        if (nearest is { } n)
            dl.AddCircle(toLens(n), 13 * ImGuiHelpers.GlobalScale, 0xffffffff, 0, 2);

        dl.AddRect(mouse - half, mouse + half, 0xffffffff, 0, ImDrawFlags.None, 2);
        dl.PopClipRect();
        ImGui.End();
    }

    private static void DrawContour(ImDrawListPtr dl, ReadOnlySpan<WDir> contour, WPos center, Func<WPos, Vector2> toLens)
    {
        foreach (var p in contour)
            dl.PathLineTo(toLens(center + p));
        dl.PathStroke(ArenaColor.Border, ImDrawFlags.Closed, 2);
    }

    private static void DrawArrow(ImDrawListPtr dl, Vector2 center, Vector2 dir, uint color)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var side = new Vector2(-dir.Y, dir.X) * 5 * scale;
        var front = center + dir * 9 * scale;
        var back = center - dir * 5 * scale;
        dl.AddTriangleFilled(front, back + side, back - side, color);
        dl.AddTriangle(front, back + side, back - side, 0xff000000, 1);
    }
}
