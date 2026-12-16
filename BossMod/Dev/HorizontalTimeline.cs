using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.Dev;

class HorizontalTimeline : TestWindow
{
    readonly Timeline tl;

    public HorizontalTimeline() : base("Horizontal timeline", new(800, 600), ImGuiWindowFlags.None)
    {
        tl = new(0, 240);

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

        tl.Draw();
    }
}

public class Timeline(float minTime, float maxTime)
{
    public readonly List<TimelineRow> Rows = [];

    public float TrackHeight => LabelSize.Y;
    public float LabelWidth => LabelSize.X;
    public Vector2 LabelSize => LabelSizeRaw * ImGuiHelpers.GlobalScale;
    public Vector2 LabelSizeRaw = new(180, 36);
    public bool HighlightRows = true;

    public void Draw()
    {
        using var container = ImRaii.Child("timeline_container", new(-1, -1), false, ImGuiWindowFlags.AlwaysHorizontalScrollbar);
        if (!container)
            return;

        var ty = ImGui.GetColorU32(ImGuiCol.TableRowBgAlt);
        var trackCount = Rows.Count;

        var dl = ImGui.GetWindowDrawList();
        var clipRect = new Rectangle(dl.GetClipRectMin(), dl.GetClipRectMax());

        ImGui.Dummy(new(LabelWidth, 0));
        ImGui.SameLine();
        ImGui.Text($"Top of timeline goes here");

        foreach (var (i, row) in Rows.Index())
        {
            var cursor = ImGui.GetCursorPos();
            var scrollOffset = ImGui.GetScrollX();
            var cscreen = ImGui.GetCursorScreenPos();

            var labelOrigin = cursor + new Vector2(scrollOffset, 0);

            if (HighlightRows && i % 2 == 0)
                ImGui.GetWindowDrawList().AddRectFilled(cscreen, cscreen + new Vector2(float.MaxValue, LabelSize.Y), ty);

            ImGui.Dummy(new(LabelSize.X, 0));
            ImGui.SameLine();

            var lineCl = clipRect with { Minimum = clipRect.Minimum + new Vector2(LabelSize.X, 0) };

            using (ImRaii.PushClipRect(lineCl))
                row.DrawTrack(this);

            ImGui.SetCursorPos(labelOrigin);
            using (ImRaii.PushClipRect(clipRect with { Maximum = new(clipRect.Minimum.X + LabelSize.X, clipRect.Maximum.Y) }))
                row.DrawLabel(this);

            ImGui.SetCursorPos(cursor + new Vector2(0, LabelSize.Y));
        }

        if (ImGui.IsKeyPressed(ImGuiKey.Home))
            ImGui.SetScrollX(0);

        if (ImGui.IsKeyPressed(ImGuiKey.End))
            ImGui.SetScrollX(ImGui.GetScrollMaxX());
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
    readonly string _longString = string.Join(" ", Enumerable.Repeat("timeline", 200));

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
            var trackHeight = timeline.TrackHeight;
            var textHeight = ImGui.CalcTextSize("A").Y;
            var start = ImGui.GetCursorPos();

            ImGui.Dummy(new(100_000, timeline.TrackHeight));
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
            using (ImRaii.PushClipRect(available with { Maximum = available.Maximum + new Vector2(totalLen - allowedLen, 0) }, condition: totalLen > allowedLen && isHovered))
                ImGui.Text(label);
        }
    }

    public override void DrawTrack(Timeline timeline)
    {
        ImGui.Text(_longString);
    }
}
