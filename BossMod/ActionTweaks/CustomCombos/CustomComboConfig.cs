using BossMod.Autorotation;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;

namespace BossMod.ActionTweaks.CustomCombos;

public sealed class SlotCombo
{
    public uint Job; // saved hotbar index (0 for shared hotbars, class/job id otherwise, pvp hotbars have their own)
    public uint Bar; // 0-9 normal hotbars, 10-17 cross hotbars
    public uint Slot;
    public bool Enabled = true;
    public string Preset = ""; // autorotation preset name
    public bool UseActivePresets; // follow whatever presets autorot has active instead
    public List<uint> Actions = []; // allowed base actions; empty = any

    public const string ActivePresetsLabel = "<active presets>";
    public string PresetLabel => UseActivePresets ? ActivePresetsLabel : Preset;
}

[ConfigDisplay(Name = "Custom combos", Parent = typeof(ActionTweaksConfig), Order = -5)]
public sealed class CustomComboConfig : ConfigNode
{
    [PropertyDisplay("Enable custom combos", since: "7.5.8.20")]
    public bool Enabled = false;

    public List<SlotCombo> Slots = [];
    public ComboHotbarsConfig Hotbars = new();

    public SlotCombo? Find(uint job, uint bar, uint slot) => Slots.Find(s => s.Job == job && s.Bar == bar && s.Slot == slot);

    public override void DrawCustom(string? page, UITree tree, WorldState ws, RotationDatabase? db)
    {
        UIMisc.SectionHeader("Combo hotbars");
        if (ImGui.Checkbox("Enable combo hotbars", ref Hotbars.Enabled))
            Modified.Fire();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Saves your hotbar layout on top of the normal ones while vbm is loaded.");
        using (ImRaii.Disabled(!Hotbars.Enabled))
        using (ImRaii.PushIndent())
        {
            if (ImGui.Checkbox("Show vanilla layout", ref Hotbars.ShowVanilla))
                Modified.Fire();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("Hide the combo layout. Use this to edit your vanilla hotbars.");
        }
    }
}
