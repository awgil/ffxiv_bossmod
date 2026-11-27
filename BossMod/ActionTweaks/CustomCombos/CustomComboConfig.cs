using BossMod.Autorotation;
using System.Text.Json.Serialization;

namespace BossMod.ActionTweaks.CustomCombos;

public sealed class SlotCombo
{
    public uint Job; // saved hotbar index (0 for shared hotbars, class/job id otherwise, pvp hotbars have their own)
    public uint Bar; // 0-9 normal hotbars, 10-17 cross hotbars
    public uint Slot;
    public bool Enabled = true;
    public string Preset = ""; // autorotation preset name
    public List<uint> Actions = []; // allowed base actions; empty = any
}

[ConfigDisplay(Name = "Custom combos", Parent = typeof(ActionTweaksConfig), Order = -5)]
public sealed class CustomComboConfig : ConfigNode
{
    [PropertyDisplay("Enable custom combos")]
    public bool Enabled = false;

    public List<SlotCombo> Slots = [];
    public ComboHotbarsConfig Hotbars = new();

    [JsonIgnore]
    private readonly ComboHotbarsEditor _hotbarsEditor = new();

    public SlotCombo? Find(uint job, uint bar, uint slot) => Slots.Find(s => s.Job == job && s.Bar == bar && s.Slot == slot);

    public override void DrawCustom(string? page, UITree tree, WorldState ws, RotationDatabase? db)
    {
        _hotbarsEditor.Draw(this);
    }
}
