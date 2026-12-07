using BossMod.Autorotation;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace BossMod.ActionTweaks.CustomCombos;

public sealed unsafe class CustomComboTab(WorldState ws, RotationDatabase db, SlotComboService slotCombos, ComboHotbarService hotbars)
{
    public const string Name = "Custom Combos";

    private const uint ColorBound = 0xff50c050;
    private const uint ColorDisabled = 0xff3070a0;
    private const uint ColorCovered = 0xffe0a040;
    private const uint ColorSelected = 0xffffffff;
    private const uint ColorSlot = 0xff606060;
    private const uint ColorEmpty = 0x80303030;
    private const uint ColorWarning = 0xff40a0ff;

    private static readonly string[] BarAddons = ["_ActionBar", "_ActionBar01", "_ActionBar02", "_ActionBar03", "_ActionBar04", "_ActionBar05", "_ActionBar06", "_ActionBar07", "_ActionBar08", "_ActionBar09"];

    private readonly CustomComboConfig _config = Service.Config.Get<CustomComboConfig>();
    private uint _bar;
    private uint? _slot;
    private string _actionSearch = "";

    private bool SlotCombosOn => slotCombos != null && _config.Enabled;
    private bool HotbarsOn => hotbars != null && _config.Hotbars.Enabled;
    public bool Visible => SlotCombosOn || HotbarsOn;

    public void Draw()
    {
        var m = RaptureHotbarModule.Instance();
        var player = ws.Party.Player();
        if (!ComboHotbarService.IsReady(m) || player == null)
        {
            ImGui.TextUnformatted("Log in to set up your hotbars.");
            return;
        }
        if (_bar >= m->Hotbars.Length)
            _bar = 0;

        UIMisc.HelpMarker(HelpText());
        ImGui.SameLine();
        ImGui.TextUnformatted(m->PvPHotbarsActive ? "Showing your PvP hotbars" : "Showing your hotbars for the current job");
        if (HotbarsOn)
            DrawPending();

        using (var bars = ImRaii.Child("##bars", new(608 * ImGuiHelpers.GlobalScale, -1)))
        {
            if (bars)
            {
                DrawBarPicker(m);
                ImGui.Separator();
                DrawBarHeader(m);
                DrawBar(m);
            }
        }
        ImGui.SameLine();
        var divider = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddLine(divider, divider + new Vector2(0, ImGui.GetContentRegionAvail().Y), ImGui.GetColorU32(ImGuiCol.Separator));
        ImGui.SetCursorScreenPos(divider + new Vector2(ImGui.GetStyle().ItemSpacing.X, 0));
        using var details = ImRaii.Child("##details", new(-1, -1));
        if (!details)
            return;
        if (_slot is { } slot && slot < ComboHotbarService.NumSlots(m, _bar))
        {
            if (DrawDetails(m, slot, player))
                _config.Modified.Fire();
        }
        else
        {
            ImGui.TextDisabled("Click a slot to set it up.");
        }
    }

    private static float SlotSize => 40 * ImGuiHelpers.GlobalScale;
    private static float SlotSpacing => 4 * ImGuiHelpers.GlobalScale;
    private static float PickerLabelWidth => 70 * ImGuiHelpers.GlobalScale;
    private static float PickerButtonWidth => 40 * ImGuiHelpers.GlobalScale;
    private static float CrossHalfWidth => 2 * 3 * (SlotSize + SlotSpacing) + SlotSpacing;

    private string HelpText()
    {
        List<string> lines = [];
        if (HotbarsOn)
            lines.Add("Combo hotbars: covered slots keep their own content, saved by vbm, on top of your normal hotbars. Use \"Show vanilla layout\" in the settings to edit the normal ones.");
        if (SlotCombosOn)
            lines.Add("Preset binding: the slot turns into whatever the autorotation preset wants to use, out of the actions you allow for it.");
        return string.Join("\n\n", lines);
    }

    private void DrawPending()
    {
        var config = _config.Hotbars;
        if (config.Pending.Count > 0)
        {
            ImGui.TextColored(ColorWarning, $"{config.Pending.Count} action(s) waiting to be added to your combo hotbars when you unlock them:");
            using (ImRaii.PushIndent())
                foreach (var p in config.Pending)
                    ImGui.TextUnformatted(ComboHotbarService.SlotName(p.Type, p.Id));
            if (ImGui.Button("Discard waiting actions"))
            {
                config.Pending.Clear();
                _config.Modified.Fire();
            }
        }
        if (hotbars!.Messages.Count > 0)
        {
            foreach (var msg in hotbars.Messages)
                ImGui.TextColored(0xff4c4cff, msg);
            if (ImGui.Button("Dismiss"))
                hotbars.Messages.Clear();
        }
    }

    private void DrawBarPicker(RaptureHotbarModule* m)
    {
        var normal = (uint)m->StandardHotbars.Length;
        DrawBarButtons(m, "Hotbars", 0, normal);
        DrawBarButtons(m, "Cross", normal, (uint)m->Hotbars.Length);
    }

    private void DrawBarButtons(RaptureHotbarModule* m, string label, uint from, uint to)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        for (var bar = from; bar < to; ++bar)
        {
            ImGui.SameLine(bar == from ? PickerLabelWidth : 0);
            var (bound, covered) = Counts(m, bar);
            var used = bound + covered > 0;
            using var color = ImRaii.PushColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive), bar == _bar)
                .Push(ImGuiCol.Text, ColorBound, used && bar != _bar);
            if (ImGui.Button($"{bar - from + 1}{(used ? $" ({bound + covered})" : "")}###bar{bar}", new(PickerButtonWidth, 0)) && bar != _bar)
            {
                _bar = bar;
                _slot = null;
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"{BarName(m, bar)}{(m->IsHotbarShared(bar) ? " (shared)" : "")}\n{BarSummary(bound, covered)}");
        }
    }

    private (int Bound, int Covered) Counts(RaptureHotbarModule* m, uint bar)
    {
        var job = ComboHotbarService.EffectiveJob(m, bar);
        var bound = SlotCombosOn ? _config.Slots.Count(s => s.Job == job && s.Bar == bar) : 0;
        var covered = HotbarsOn ? _config.Hotbars.BarSlots(job, bar).Count() : 0;
        return (bound, covered);
    }

    private string BarSummary(int bound, int covered)
    {
        List<string> parts = [];
        if (SlotCombosOn)
            parts.Add($"{bound} bound to presets");
        if (HotbarsOn)
            parts.Add($"{covered} combo hotbar slots");
        return string.Join(", ", parts);
    }

    private static string BarName(RaptureHotbarModule* m, uint bar)
        => ComboHotbarService.IsCrossBar(m, bar) ? $"Cross hotbar {bar - m->StandardHotbars.Length + 1}" : $"Hotbar {bar + 1}";

    private void DrawBarHeader(RaptureHotbarModule* m)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(BarName(m, _bar));
        if (m->IsHotbarShared(_bar))
        {
            ImGui.SameLine();
            ImGui.TextDisabled("(shared)");
        }
        if (!HotbarsOn)
            return;
        var (_, covered) = Counts(m, _bar);
        if (covered < ComboHotbarService.NumSlots(m, _bar))
        {
            ImGui.SameLine();
            if (ImGui.Button("Cover all"))
                hotbars!.CoverBar(_bar);
        }
        if (covered > 0)
        {
            ImGui.SameLine();
            if (ImGui.Button("Uncover all"))
                hotbars!.UncoverBar(_bar);
        }
    }

    private void DrawBar(RaptureHotbarModule* m)
    {
        var size = SlotSize;
        var spacing = SlotSpacing;
        var origin = ImGui.GetCursorScreenPos() + new Vector2(0, spacing);
        Vector2 extent;
        if (ComboHotbarService.IsCrossBar(m, _bar))
        {
            // two halves (LT, RT), each a dpad diamond and a face button diamond; slots within a diamond are left, up, down, right
            ReadOnlySpan<Vector2> diamond = [new(0, 1), new(1, 0), new(1, 2), new(2, 1)];
            var cell = size + spacing;
            var diamondWidth = 3 * cell;
            var halfWidth = CrossHalfWidth;
            var halfGap = cell;
            var labelHeight = ImGui.GetTextLineHeightWithSpacing();
            for (var half = 0; half < 2; ++half)
            {
                var halfOrigin = origin + new Vector2(half * (halfWidth + halfGap), 0);
                ImGui.GetWindowDrawList().AddText(halfOrigin + new Vector2((halfWidth - ImGui.CalcTextSize("LT").X) / 2, 0), ImGui.GetColorU32(ImGuiCol.TextDisabled), half == 0 ? "LT" : "RT");
                for (var group = 0; group < 2; ++group)
                    for (var i = 0; i < 4; ++i)
                        DrawSlot(m, (uint)(half * 8 + group * 4 + i), halfOrigin + new Vector2(group * (diamondWidth + spacing), labelHeight) + diamond[i] * cell, size);
            }
            extent = new(2 * halfWidth + halfGap, labelHeight + 3 * cell);
        }
        else
        {
            var columns = BarColumns(_bar);
            var numSlots = ComboHotbarService.NumSlots(m, _bar);
            var rows = (numSlots + columns - 1) / columns;
            for (var slot = 0u; slot < numSlots; ++slot)
                DrawSlot(m, slot, origin + new Vector2(slot % columns, slot / columns) * (size + spacing), size);
            extent = new(columns * (size + spacing), rows * (size + spacing));
        }
        ImGui.SetCursorScreenPos(origin);
        ImGui.Dummy(extent);
    }

    // columns of the bar as set up in hud layout, from the addon showing it
    private static int BarColumns(uint bar)
    {
        AddonActionBarX* fallback = null;
        for (var i = 0; i < BarAddons.Length; ++i)
        {
            var addon = (AddonActionBarX*)Service.GameGui.GetAddonByName(BarAddons[i]).Address;
            if (addon == null)
                continue;
            if (addon->AddonActionBarBase.RaptureHotbarId == bar)
                return Columns(addon->ActionBarLayout);
            if (i == bar)
                fallback = addon;
        }
        return fallback != null ? Columns(fallback->ActionBarLayout) : 12;
    }

    private static int Columns(ActionBarLayout layout) => layout switch
    {
        ActionBarLayout.Layout6X2 => 6,
        ActionBarLayout.Layout4X3 => 4,
        ActionBarLayout.Layout3X4 => 3,
        ActionBarLayout.Layout2X6 => 2,
        ActionBarLayout.Layout1X12 => 1,
        _ => 12,
    };

    private void DrawSlot(RaptureHotbarModule* m, uint slot, Vector2 pos, float size)
    {
        var s = m->Hotbars[(int)_bar].GetHotbarSlot(slot);
        var job = ComboHotbarService.EffectiveJob(m, _bar);
        var combo = SlotCombosOn ? _config.Find(job, _bar, slot) : null;
        var covered = HotbarsOn && _config.Hotbars.Find(job, _bar, slot) != null;
        var corner = pos + new Vector2(size);

        ImGui.SetCursorScreenPos(pos);
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos, corner, ColorEmpty);
        var icon = s->IconId != 0 ? s->IconId : s->CommandType == RaptureHotbarModule.HotbarSlotType.Action ? CustomComboData.ActionIcon(s->CommandId) : 0;
        ISharedImmediateTexture? tex = null;
        if (icon != 0)
            Service.Texture?.TryGetFromGameIcon(new GameIconLookup(icon % 1_000_000, itemHq: icon >= 1_000_000), out tex);
        UIMisc.Image(tex, new(size));
        if (ImGui.IsItemClicked())
            _slot = slot;
        if (ImGui.IsItemHovered())
        {
            var tooltip = ComboHotbarService.SlotName(s->CommandType, s->CommandId);
            if (covered)
                tooltip += "\nCombo hotbar slot";
            if (combo != null)
                tooltip += $"\nBound to {combo.PresetLabel}{(combo.Enabled ? "" : " (disabled)")}";
            ImGui.SetTooltip(tooltip);
        }

        if (covered)
            dl.AddTriangleFilled(pos, pos + new Vector2(size * 0.35f, 0), pos + new Vector2(0, size * 0.35f), ColorCovered);
        var selected = _slot == slot;
        var color = selected ? ColorSelected : combo == null ? ColorSlot : combo.Enabled ? ColorBound : ColorDisabled;
        dl.AddRect(pos, corner, color, 0, ImDrawFlags.None, selected || combo != null ? 3 : 1);
    }

    private bool DrawDetails(RaptureHotbarModule* m, uint slot, Actor player)
    {
        var s = m->Hotbars[(int)_bar].GetHotbarSlot(slot);
        ImGui.TextUnformatted($"{BarName(m, _bar)}, slot {slot + 1}: {ComboHotbarService.SlotName(s->CommandType, s->CommandId)}");

        if (HotbarsOn)
            DrawCoverage(m, slot);

        return SlotCombosOn && DrawBinding(m, slot, s, player);
    }

    private void DrawCoverage(RaptureHotbarModule* m, uint slot)
    {
        UIMisc.SectionHeader("Combo hotbar");
        var entry = _config.Hotbars.Find(ComboHotbarService.EffectiveJob(m, _bar), _bar, slot);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(entry != null ? $"Covered: {ComboHotbarService.SlotName(entry.Type, entry.Id)}" : "Not covered, shows your normal hotbar");
        ImGui.SameLine();
        if (ImGui.Button(entry != null ? "Uncover" : "Cover"))
        {
            if (entry != null)
                hotbars!.UncoverSlot(_bar, slot);
            else
                hotbars!.CoverSlot(_bar, slot);
        }
    }

    private SlotCombo AddBinding(uint job, uint slot, RaptureHotbarModule.HotbarSlot* s)
    {
        var combo = new SlotCombo() { Job = job, Bar = _bar, Slot = slot };
        if (s->CommandType == RaptureHotbarModule.HotbarSlotType.Action && s->CommandId != 0)
            combo.Actions.Add(CustomComboData.Canonical(s->CommandId)); // start with the slot's own action
        _config.Slots.Add(combo);
        return combo;
    }

    private bool DrawBinding(RaptureHotbarModule* m, uint slot, RaptureHotbarModule.HotbarSlot* s, Actor player)
    {
        UIMisc.SectionHeader("Preset binding");
        var job = ComboHotbarService.EffectiveJob(m, _bar);
        var combo = _config.Find(job, _bar, slot);
        var pvp = m->PvPHotbarsActive;
        var modified = false;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Preset:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(250 * ImGuiHelpers.GlobalScale);
        using (var presets = ImRaii.Combo("##preset", combo?.PresetLabel ?? "<not bound>"))
        {
            if (presets)
            {
                if (ImGui.Selectable("<not bound>", combo == null) && combo != null)
                {
                    _config.Slots.Remove(combo);
                    combo = null;
                    modified = true;
                }
                if (ImGui.Selectable(SlotCombo.ActivePresetsLabel, combo?.UseActivePresets ?? false))
                {
                    combo ??= AddBinding(job, slot, s);
                    combo.UseActivePresets = true;
                    modified = true;
                }
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip("Whatever presets autorotation is running right now, if any. Unlike a specific preset, this does nothing while autorotation is off.");
                foreach (var p in AutorotationSuggestions.PresetsForClass(db, player.Class, pvp))
                {
                    if (!ImGui.Selectable(p.Name, combo is { UseActivePresets: false } && p.Name == combo.Preset))
                        continue;
                    combo ??= AddBinding(job, slot, s);
                    combo.UseActivePresets = false;
                    combo.Preset = p.Name;
                    modified = true;
                }
            }
        }
        if (combo == null)
            return modified;

        ImGui.SameLine();
        modified |= ImGui.Checkbox("Enabled", ref combo.Enabled);

        var res = slotCombos!.Resolve(combo);
        UIMisc.Image(res.Action != 0 ? Service.Texture?.GetFromGameIcon(CustomComboData.ActionIcon(res.Action)) : null, new(ImGui.GetFrameHeight()));
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(res.Action != 0 ? $"Right now: {CustomComboData.ActionName(res.Action)}{(res.Target != null && res.Target.InstanceID != player.TargetID ? $" on {res.Target.Name}" : "")}" : "Right now: works as usual");

        UIMisc.SectionHeader("Allowed actions");
        ImGui.SetNextItemWidth(250 * ImGuiHelpers.GlobalScale);
        ImGui.InputTextWithHint("##search", "Search...", ref _actionSearch, 100);

        // both buttons only affect the actions matching the search
        var level = ws.Client.ClassJobLevel(player.Class);
        var actions = CustomComboData.ActionsForClass(player.Class, pvp)
            .Select(a => (a.ID, Shown: CustomComboData.DisplayAction(a.ID, level), a.Name))
            .Select(a => (a.ID, a.Shown, Name: a.Shown == a.ID ? a.Name : CustomComboData.ActionName(a.Shown)))
            .Where(a => _actionSearch.Length == 0 || a.Name.Contains(_actionSearch, StringComparison.OrdinalIgnoreCase))
            .ToList();
        ImGui.SameLine();
        using (ImRaii.Disabled(actions.All(a => combo.Actions.Contains(a.ID))))
        {
            if (ImGui.Button("Tick all"))
            {
                combo.Actions.AddRange(actions.Where(a => !combo.Actions.Contains(a.ID)).Select(a => a.ID));
                modified = true;
            }
        }
        ImGui.SameLine();
        using (ImRaii.Disabled(!actions.Any(a => combo.Actions.Contains(a.ID))))
        {
            if (ImGui.Button("Untick all"))
            {
                combo.Actions.RemoveAll(id => actions.Any(a => a.ID == id));
                modified = true;
            }
        }

        var iconSize = new Vector2(ImGui.GetFrameHeight());
        using var list = ImRaii.Child("##actions");
        if (!list)
            return modified;

        foreach (var (aid, shown, name) in actions.OrderBy(a => !combo.Actions.Contains(a.ID)))
        {
            using var id = ImRaii.PushId((int)aid);
            var ticked = combo.Actions.Contains(aid);
            if (ImGui.Checkbox("##allowed", ref ticked))
            {
                if (ticked)
                    combo.Actions.Add(aid);
                else
                    combo.Actions.Remove(aid);
                modified = true;
            }
            ImGui.SameLine();
            if (ImGui.IsRectVisible(iconSize))
                UIMisc.Image(Service.Texture?.GetFromGameIcon(CustomComboData.ActionIcon(shown)), iconSize);
            else
                ImGui.Dummy(iconSize);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(name);
            if (!pvp)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"lv{CustomComboData.ActionLevel(shown)}");
            }
        }
        return modified;
    }
}
