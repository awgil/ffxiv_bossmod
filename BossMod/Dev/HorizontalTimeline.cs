using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.Dev;

class HorizontalTimeline : TestWindow
{
    readonly Timeline tl;

    public HorizontalTimeline() : base("Horizontal timeline", new(800, 600), ImGuiWindowFlags.None)
    {
        tl = new(-30, 240);

        foreach (var action in Enum.GetValues<MNK.AID>())
            if (action != MNK.AID.None)
                tl.Rows.Add(new ActionRow((uint)action));
    }

    public override void PreDraw()
    {
        //ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, default(Vector2));
    }

    public override void Draw()
    {
        //ImGui.PopStyleVar();

        ImGui.Checkbox("Highlight alternate rows", ref tl.HighlightRows);
        ImGui.SliderFloat("Row height", ref tl.LabelSizeRaw.Y, 10, 100);
        ImGui.SliderFloat("Label width", ref tl.LabelSizeRaw.X, tl.LabelSize.Y, 500);
        ImGui.SliderFloat("Pixels per second", ref tl.PixelsPerSecondRaw, 1, 100);
        ImGui.SliderFloat("Axis height", ref tl.AxisHeightRaw, 20, 200);
        ImGui.SliderFloat("Timeline min", ref tl.MinTime, -30, 0);
        ImGui.SliderFloat("Timeline max", ref tl.MaxTime, 60, 360);

        tl.Draw();
    }
}

public class Timeline(float minTime, float maxTime)
{
    public readonly List<TimelineRow> Rows = [];

    public float MinTime = minTime;
    public float MaxTime = maxTime;
    public float Duration => MaxTime - MinTime;
    public float RowHeight => LabelSize.Y;
    public float LabelWidth => LabelSize.X;
    public Vector2 LabelSize => LabelSizeRaw * ImGuiHelpers.GlobalScale;
    public Vector2 LabelSizeRaw = new(180, 36);
    public bool HighlightRows = true;

    public float PixelsPerSecondRaw = 20;
    public float PixelsPerSecond => PixelsPerSecondRaw * ImGuiHelpers.GlobalScale;
    public float AxisHeightRaw = 50;
    public float AxisHeight => AxisHeightRaw * ImGuiHelpers.GlobalScale;
    public float AxisLength => Duration * PixelsPerSecond;

    private float MinTimeVisible;
    private float MaxTimeVisible;
    private Rectangle ClipRect;

    float TimeToX(float time)
    {
        var proportion = Math.Clamp((time - MinTime) / Duration, 0, 1);
        return proportion * AxisLength;
    }

    public void Draw()
    {
        using var container = ImRaii.Child("timeline_container", new(-1, -1), false, ImGuiWindowFlags.HorizontalScrollbar);
        if (!container)
            return;

        var scrollX = ImGui.GetScrollX();
        var scrollY = ImGui.GetScrollY();

        var dl = ImGui.GetWindowDrawList();
        ClipRect = new Rectangle(ImGui.GetWindowPos(), dl.GetClipRectMax());
        MinTimeVisible = MinTime + scrollX / PixelsPerSecond;
        MaxTimeVisible = MinTimeVisible + ClipRect.Width / PixelsPerSecond;

        using var _ = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, default(Vector2));

        var ty = ImGui.GetColorU32(ImGuiCol.TableRowBgAlt);
        var trackCount = Rows.Count;

        var axisStart = ImGui.GetCursorPos() + new Vector2(LabelWidth, 0);
        var topLeftScreen = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new(0, AxisHeight));

        using (ImRaii.PushClipRect(ClipRect with { Minimum = ClipRect.Minimum + new Vector2(0, AxisHeight) }, true))
        {
            foreach (var (i, row) in Rows.Index())
            {
                using (ImRaii.PushId($"track{i}"))
                {
                    var cursor = ImGui.GetCursorPos();
                    var cscreen = ImGui.GetCursorScreenPos();

                    var labelOrigin = cursor + new Vector2(scrollX, 0);

                    if (HighlightRows && i % 2 == 0)
                        ImGui.GetWindowDrawList().AddRectFilled(cscreen, cscreen + new Vector2(float.MaxValue, LabelSize.Y), ty);

                    ImGui.Dummy(new(LabelSize.X, 0));
                    ImGui.SameLine();

                    using (ImRaii.PushClipRect(ClipRect with { Minimum = ClipRect.Minimum + new Vector2(LabelSize.X, 0) }, true))
                        row.DrawTrack(this);

                    ImGui.SetCursorPos(labelOrigin);
                    using (ImRaii.PushClipRect(ClipRect with { Maximum = new(ClipRect.Minimum.X + LabelSize.X, ClipRect.Maximum.Y) }, true))
                        row.DrawLabel(this);

                    ImGui.SetCursorPos(cursor + new Vector2(0, LabelSize.Y));
                }
            }
        }

        var axisRect = ClipRect with { Maximum = ClipRect.Minimum + new Vector2(AxisLength + LabelWidth, 10000) };

        using (ImRaii.PushClipRect(axisRect, true))
            DrawAxis(axisStart);

        var mouseTime = CoordinatesToTime(ImGui.GetMousePos());

        if (ClipRect.Contains(ImGui.GetMousePos()))
            ImGui.SetTooltip($"{mouseTime:f3}");

        if (ImGui.IsKeyPressed(ImGuiKey.Home))
            ImGui.SetScrollX(0);

        if (ImGui.IsKeyPressed(ImGuiKey.End))
            ImGui.SetScrollX(ImGui.GetScrollMaxX());
    }

    public float CoordinatesToTime(Vector2 pos)
    {
        var timelineScreenLeft = ClipRect.Minimum.X + LabelWidth;

        var mouseXRel = Math.Max(0, pos.X - timelineScreenLeft);

        return MinTimeVisible + mouseXRel / PixelsPerSecond;
    }

    void DrawAxis(Vector2 axisTopLeft)
    {
        var i = MinTime;
        while (i <= MaxTime)
        {
            DrawTick(axisTopLeft, i);
            i += 5;
        }
    }

    Vector2 PosInWindow(Vector2 relativePos) => relativePos + ImGui.GetWindowPos() - new Vector2(ImGui.GetScrollX(), 0);

    void DrawTick(Vector2 axisTopLeft, float time)
    {
        if (time > MaxTimeVisible)
            return;

        var label = time.ToString("f1");
        var size = ImGui.CalcTextSize(label);

        var timeX = TimeToX(time);

        var top = PosInWindow(axisTopLeft + new Vector2(timeX, 0));
        ImGui.GetWindowDrawList().AddLine(top + new Vector2(0, AxisHeight * 0.85f), top + new Vector2(0, timeX < ImGui.GetScrollX() ? AxisHeight : 10000), 0x30FFFFFF);
        ImGui.GetWindowDrawList().AddText(top + new Vector2(0, AxisHeight * 0.85f) - new Vector2(size.X * 0.5f, size.Y), 0xFFFFFFFF, label);
    }
}

public abstract class TimelineRow
{
    public abstract void DrawLabel(Timeline timeline);
    public abstract void DrawTrack(Timeline timeline);
}

class ActionRow(uint actionId) : TimelineRow
{
    readonly Lumina.Excel.Sheets.Action? Action = Service.LuminaRow<Lumina.Excel.Sheets.Action>(actionId);
    public override void DrawLabel(Timeline timeline)
    {
        if (Action == null)
        {
            ImGui.Text("???");
            return;
        }

        var dl = ImGui.GetWindowDrawList();
        var available = new Rectangle(dl.GetClipRectMin(), dl.GetClipRectMax());

        var label = Action.Value.Name.ToString();
        var labelSize = ImGui.CalcTextSize(label);

        var pad = ImGui.GetStyle().FramePadding;
        using (ImRaii.PushStyle(ImGuiStyleVar.FramePadding, default(Vector2)))
        {
            var trackHeight = timeline.RowHeight;
            var textHeight = ImGui.CalcTextSize("A").Y;
            var start = ImGui.GetCursorPos();

            ImGui.Dummy(new(timeline.LabelWidth, timeline.RowHeight));
            var isHovered = ImGui.IsItemHovered();

            if (Service.Texture.TryGetFromGameIcon(new(Action.Value.Icon) { HiRes = true }, out var tex))
            {
                if (tex.TryGetWrap(out var wrap, out _))
                {
                    ImGui.SetCursorPos(start + pad);
                    ImGui.Image(wrap.Handle, new(trackHeight - pad.Y * 2));
                }
            }

            ImGui.SetCursorPos(start + new Vector2(trackHeight + pad.X, (trackHeight - textHeight) * 0.5f));

            var cs = ImGui.GetCursorScreenPos();

            var totalLen = labelSize.X;
            var allowedLen = available.Maximum.X - cs.X;

            // disable text cutoff if this label is hovered
            // TODO: add a colored background as well, so the text is visible over whatever part of the timeline it intersects
            using (ImRaii.PushClipRect(available with { Maximum = available.Maximum + new Vector2(totalLen - allowedLen, 0) }, false, totalLen > allowedLen && isHovered))
                ImGui.Text(label);
        }
    }

    float? dragTimeStart;
    float dragTimeEnd;

    public override void DrawTrack(Timeline timeline)
    {
        var indicatorHeight = 4 * ImGuiHelpers.GlobalScale;

        var orig = ImGui.GetCursorScreenPos() + new Vector2(0, (timeline.RowHeight - indicatorHeight) * 0.5f);
        ImGui.GetWindowDrawList().AddRectFilled(orig, orig + new Vector2(timeline.AxisLength + indicatorHeight, indicatorHeight), 0x80808080);

        var cur = ImGui.GetCursorPos();
        var cscreen = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("canvas", new(timeline.AxisLength + timeline.RowHeight * 0.5f, timeline.RowHeight));
        if (ImGui.IsMouseDragging(ImGuiMouseButton.Left))
        {
            if (ImGui.IsItemActive())
            {
                var started = ImGui.GetIO().MouseClickedPos[0];
                dragTimeStart ??= timeline.CoordinatesToTime(started);

                var delta = ImGui.GetMouseDragDelta();
                ImGui.GetWindowDrawList().AddRect(started with { Y = cscreen.Y }, started with { X = started.X + delta.X, Y = cscreen.Y + timeline.RowHeight }, 0xFF0000FF);
                ImGui.GetWindowDrawList().AddText(started, 0xFFFFFFFF, $"Started: {dragTimeStart}");
            }
        }
        else
        {
            dragTimeStart = null;
        }
        ImGui.SetCursorPos(cur);
    }
}
