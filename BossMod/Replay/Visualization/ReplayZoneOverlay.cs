using BossMod.Pathfinding;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.ReplayVisualization;

// AI zone overlay for the replay window: draws the AI's forbidden and goal zones on the arena and lists which component added each
class ReplayZoneOverlay(ReplayViewerConfig config)
{
    private readonly record struct Zone(bool Goal, string Source, float ActivatesIn, List<(WPos, WPos, WPos, WPos)> Quads);

    private readonly Map _map = new();
    private readonly List<float> _scratch = [];
    private readonly List<Zone> _zones = [];
    private DateTime _builtAt;
    private int _hovered = -1;

    // call before the hints are rebuilt, so the sources get recorded
    public void PrepareHints(AIHints hints)
    {
        if (config.ShowAIZones)
        {
            hints.ForbiddenZoneSources ??= [];
            hints.GoalZoneSources ??= [];
        }
        else
        {
            hints.ForbiddenZoneSources = null;
            hints.GoalZoneSources = null;
        }
    }

    // call after the hints are rebuilt; rasterizes every zone, cached while the replay time doesn't change
    public void Update(AIHints hints, DateTime now)
    {
        if (!config.ShowAIZones)
        {
            _zones.Clear();
            return;
        }
        if (now == _builtAt && _zones.Count == hints.ForbiddenZones.Count + hints.GoalZones.Count)
            return;
        _builtAt = now;
        _zones.Clear();

        for (var i = 0; i < hints.ForbiddenZones.Count; ++i)
        {
            var (shape, activation, _) = hints.ForbiddenZones[i];
            hints.InitPathfindMap(_map);
            NavigationDecision.RasterizeRaw(_map, [(shape, 0f)], 0, _scratch);
            var quads = Runs(cell => _map.PixelMaxG[cell] is >= 0 and < float.MaxValue);
            _zones.Add(new(false, Source(hints.ForbiddenZoneSources, i), (float)(activation - now).TotalSeconds, quads));
        }
        for (var i = 0; i < hints.GoalZones.Count; ++i)
        {
            hints.InitPathfindMap(_map);
            NavigationDecision.RasterizeGoalZones(_map, [hints.GoalZones[i].Item1]);
            var quads = Runs(cell => _map.PixelMaxG[cell] >= 0 && _map.PixelPriority[cell] > 0);
            _zones.Add(new(true, Source(hints.GoalZoneSources, i), 0, quads));
        }
    }

    public void DrawOverlay(MiniArena arena)
    {
        for (var i = 0; i < _zones.Count; ++i)
        {
            var zone = _zones[i];
            var alpha = i == _hovered ? 0xa0u : _hovered >= 0 ? 0x14u : 0x38u;
            var color = (alpha << 24) | (zone.Goal ? 0x00ff00u : 0x0000ffu);
            foreach (var (a, b, c, d) in zone.Quads)
                arena.AddQuadFilled(a, b, c, d, color);
        }
    }

    public void DrawControls()
    {
        if (ImGui.Checkbox("AI zones", ref config.ShowAIZones))
            config.Modified.Fire();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Draw the AI's forbidden zones (red) and goal zones (green) for the POV player, and list which component added each. Hover a row to highlight it.");

        _hovered = -1;
        if (!config.ShowAIZones)
            return;
        if (_zones.Count == 0)
        {
            ImGui.TextUnformatted("No AI zones right now.");
            return;
        }

        using var table = ImRaii.Table("aizones", 3, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit);
        if (!table)
            return;
        ImGui.TableSetupColumn("Kind");
        ImGui.TableSetupColumn("Source", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Activates");
        ImGui.TableHeadersRow();
        for (var i = 0; i < _zones.Count; ++i)
        {
            var zone = _zones[i];
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            using (ImRaii.PushColor(ImGuiCol.Text, zone.Goal ? 0xff60ff60 : 0xff6060ff))
                ImGui.Selectable($"{(zone.Goal ? "Goal" : "Forbidden")}###zone{i}", i == _hovered, ImGuiSelectableFlags.SpanAllColumns);
            if (ImGui.IsItemHovered())
                _hovered = i;
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(zone.Source);
            ImGui.TableNextColumn();
            ImGui.TextUnformatted(zone.Goal ? "" : zone.ActivatesIn > 0 ? $"in {zone.ActivatesIn:f1}s" : "now");
        }
    }

    private static string Source(List<string>? sources, int index) => sources != null && index < sources.Count ? sources[index] : "added later (rotation, AI)";

    // merges each row's covered cells into runs, one quad per run
    private List<(WPos, WPos, WPos, WPos)> Runs(Func<int, bool> covered)
    {
        List<(WPos, WPos, WPos, WPos)> quads = [];
        for (var y = 0; y < _map.Height; ++y)
        {
            var x = 0;
            while (x < _map.Width)
            {
                if (!covered(_map.GridToIndex(x, y)))
                {
                    ++x;
                    continue;
                }
                var start = x;
                while (x < _map.Width && covered(_map.GridToIndex(x, y)))
                    ++x;
                quads.Add((_map.GridToWorld(start, y, 0, 0), _map.GridToWorld(x, y, 0, 0), _map.GridToWorld(x, y, 0, 1), _map.GridToWorld(start, y, 0, 1)));
            }
        }
        return quads;
    }
}
