using BossMod.Autorotation;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace BossMod.ActionTweaks.CustomCombos;

public sealed unsafe class CustomComboTab(WorldState ws, RotationDatabase? db, SlotComboService? slotCombos, ComboHotbarService? hotbars)
{
    public const string Name = "Custom Combos";

    private const uint ColorBound = 0xff50c050;
    private const uint ColorDisabled = 0xff3070a0;
    private const uint ColorSelected = 0xffffffff;
    private const uint ColorSlot = 0xff606060;
    private const uint ColorEmpty = 0x80303030;

    private readonly CustomComboConfig _config = Service.Config.Get<CustomComboConfig>();
    private (uint Bar, uint Slot)? _selected;
    private string _actionSearch = "";
    private readonly ComboHotbarsEditor? _hotbarsEditor = hotbars != null ? new(hotbars) : null;

    public bool Visible => slotCombos != null && _config.Enabled || _hotbarsEditor != null && _config.Hotbars.Enabled;

    public void Draw()
    {
        using var tabs = ImRaii.TabBar("combotabs");
        if (!tabs)
            return;
        if (slotCombos != null && _config.Enabled)
            using (var tab = ImRaii.TabItem("Slot combos"))
                if (tab)
                    DrawSlotCombos(slotCombos);
        if (_hotbarsEditor != null && _config.Hotbars.Enabled)
            using (var tab = ImRaii.TabItem("Combo hotbars"))
                if (tab)
                    _hotbarsEditor.Draw(_config);
    }

    private void DrawSlotCombos(SlotComboService slotCombos)
    {
        var m = RaptureHotbarModule.Instance();
        var player = ws.Party.Player();
        if (!ComboHotbarService.IsReady(m) || player == null)
        {
            ImGui.TextUnformatted("Log in to set up your hotbar slots.");
            return;
        }

        var modified = false;
        var iconSize = new Vector2(28 * ImGuiHelpers.GlobalScale);
        var gridWidth = 16 * (iconSize.X + 2 * ImGuiHelpers.GlobalScale) + 3 * 6 * ImGuiHelpers.GlobalScale + 110 * ImGuiHelpers.GlobalScale;
        using (var table = ImRaii.Table("slots", 2, ImGuiTableFlags.Resizable | ImGuiTableFlags.BordersInnerV))
        {
            if (table)
            {
                ImGui.TableSetupColumn("Hotbars", ImGuiTableColumnFlags.WidthFixed, gridWidth);
                ImGui.TableSetupColumn("Details");
                ImGui.TableNextColumn();
                DrawHotbars(m, slotCombos, iconSize);
                ImGui.TableNextColumn();
                modified |= DrawDetails(m, slotCombos, player);
            }
        }
        if (modified)
            _config.Modified.Fire();
    }

    private void DrawHotbars(RaptureHotbarModule* m, SlotComboService slotCombos, Vector2 iconSize)
    {
        using var child = ImRaii.Child("##hotbars", new(0, ImGui.GetContentRegionAvail().Y));
        if (!child)
            return;
        for (var bar = 0u; bar < m->Hotbars.Length; ++bar)
        {
            using var id = ImRaii.PushId((int)bar);
            ImGui.AlignTextToFramePadding();
            var cross = ComboHotbarService.IsCrossBar(m, bar);
            ImGui.TextUnformatted(cross ? $"Cross {bar - m->StandardHotbars.Length + 1}" : $"Hotbar {bar + 1}");
            ImGui.SameLine(110 * ImGuiHelpers.GlobalScale);
            var numSlots = ComboHotbarService.NumSlots(m, bar);
            for (var slot = 0u; slot < numSlots; ++slot)
            {
                if (slot > 0)
                    ImGui.SameLine(0, slot % 4 == 0 ? 6 * ImGuiHelpers.GlobalScale : 2 * ImGuiHelpers.GlobalScale);
                DrawSlot(m, slotCombos, bar, slot, iconSize);
            }
        }
    }

    private void DrawSlot(RaptureHotbarModule* m, SlotComboService slotCombos, uint bar, uint slot, Vector2 size)
    {
        var s = m->Hotbars[(int)bar].GetHotbarSlot(slot);
        var combo = slotCombos.Find(m, bar, slot);
        var pos = ImGui.GetCursorScreenPos();
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos, pos + size, ColorEmpty);
        UIMisc.Image(s->IconId != 0 ? Service.Texture?.GetFromGameIcon(s->IconId) : null, size);
        if (ImGui.IsItemClicked())
            _selected = (bar, slot);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(combo != null ? $"{ComboHotbarService.SlotName(s->CommandType, s->CommandId)}\nBound to {combo.Preset}" : ComboHotbarService.SlotName(s->CommandType, s->CommandId));
        var selected = _selected == (bar, slot);
        var color = selected ? ColorSelected : combo == null ? ColorSlot : combo.Enabled ? ColorBound : ColorDisabled;
        dl.AddRect(pos, pos + size, color, 0, ImDrawFlags.None, selected || combo != null ? 3 : 1);
    }

    private bool DrawDetails(RaptureHotbarModule* m, SlotComboService slotCombos, Actor player)
    {
        using var child = ImRaii.Child("##details", new(0, ImGui.GetContentRegionAvail().Y));
        if (!child)
            return false;
        if (_selected is not var (bar, slot) || bar >= m->Hotbars.Length || slot >= ComboHotbarService.NumSlots(m, bar))
        {
            ImGui.TextUnformatted("Click a hotbar slot to set it up.");
            return false;
        }

        var s = m->Hotbars[(int)bar].GetHotbarSlot(slot);
        var job = ComboHotbarService.EffectiveJob(m, bar);
        var combo = _config.Find(job, bar, slot);
        var pvp = m->PvPHotbarsActive;
        var modified = false;

        ImGui.TextUnformatted($"{(ComboHotbarService.IsCrossBar(m, bar) ? $"Cross hotbar {bar - m->StandardHotbars.Length + 1}" : $"Hotbar {bar + 1}")}, slot {slot + 1}{(m->IsHotbarShared(bar) ? " (shared)" : "")}: {ComboHotbarService.SlotName(s->CommandType, s->CommandId)}");

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Preset:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(250 * ImGuiHelpers.GlobalScale);
        using (var presets = ImRaii.Combo("##preset", combo?.Preset ?? "<not bound>"))
        {
            if (presets)
            {
                if (ImGui.Selectable("<not bound>", combo == null) && combo != null)
                {
                    _config.Slots.Remove(combo);
                    combo = null;
                    modified = true;
                }
                foreach (var p in db != null ? AutorotationSuggestions.PresetsForClass(db, player.Class, pvp) : [])
                {
                    if (!ImGui.Selectable(p.Name, p.Name == combo?.Preset))
                        continue;
                    if (combo == null)
                    {
                        combo = new() { Job = job, Bar = bar, Slot = slot };
                        if (s->CommandType == RaptureHotbarModule.HotbarSlotType.Action && s->CommandId != 0)
                            combo.Actions.Add(CustomComboData.Canonical(s->CommandId)); // start with the slot's own action
                        _config.Slots.Add(combo);
                    }
                    combo.Preset = p.Name;
                    modified = true;
                }
            }
        }
        if (combo == null)
            return modified;

        ImGui.SameLine();
        modified |= ImGui.Checkbox("Enabled", ref combo.Enabled);

        var res = slotCombos.Resolve(combo);
        UIMisc.Image(res.Action != 0 ? Service.Texture?.GetFromGameIcon(CustomComboData.ActionIcon(res.Action)) : null, new(ImGui.GetFrameHeight()));
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(res.Action != 0 ? $"Right now: {CustomComboData.ActionName(res.Action)}{(res.Target != null && res.Target.InstanceID != player.TargetID ? $" on {res.Target.Name}" : "")}" : "Right now: works as usual");

        UIMisc.SectionHeader("Allowed actions");
        ImGui.TextDisabled(combo.Actions.Count == 0 ? "Nothing ticked: anything the preset wants" : $"{combo.Actions.Count} ticked");
        ImGui.SetNextItemWidth(250 * ImGuiHelpers.GlobalScale);
        ImGui.InputTextWithHint("##search", "Search...", ref _actionSearch, 100);
        if (combo.Actions.Count > 0)
        {
            ImGui.SameLine();
            if (ImGui.Button("Untick all"))
            {
                combo.Actions.Clear();
                modified = true;
            }
        }

        var level = ws.Client.ClassJobLevel(player.Class);
        var iconSize = new Vector2(ImGui.GetFrameHeight());
        using var list = ImRaii.Child("##actions");
        if (!list)
            return modified;

        foreach (var a in CustomComboData.ActionsForClass(player.Class, pvp).OrderBy(a => !combo.Actions.Contains(a.ID)))
        {
            var shown = CustomComboData.DisplayAction(a.ID, level);
            var name = shown == a.ID ? a.Name : CustomComboData.ActionName(shown);
            if (_actionSearch.Length > 0 && !name.Contains(_actionSearch, StringComparison.OrdinalIgnoreCase))
                continue;
            using var id = ImRaii.PushId((int)a.ID);
            var ticked = combo.Actions.Contains(a.ID);
            if (ImGui.Checkbox("##allowed", ref ticked))
            {
                if (ticked)
                    combo.Actions.Add(a.ID);
                else
                    combo.Actions.Remove(a.ID);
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
