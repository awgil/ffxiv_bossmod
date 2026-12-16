using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace BossMod.Dev;

class FoodBrowser : TestWindow
{
    readonly List<(Item, ItemFood)> Foods = [];

    public FoodBrowser() : base("Food browser", new(600, 400), ImGuiWindowFlags.None)
    {
        foreach (var item in Service.LuminaSheet<Item>())
        {
            if (item.ItemAction.Value.Data is [48 or 49, var id and > 0, ..])
                Foods.Add((item, Service.LuminaRow<ItemFood>(id)!.Value));
        }
    }

    static string ShortName(BaseParam bp) => bp.RowId switch
    {
        1 => "STR",
        2 => "DEX",
        3 => "VIT",
        4 => "INT",
        5 => "MND",
        6 => "PIE",
        10 => "GP",
        11 => "CP",
        19 => "TEN",
        22 => "DH",
        27 => "CRT",
        44 => "DET",
        45 => "SKS",
        46 => "SPS",
        70 => "CRF",
        71 => "CNT",
        72 => "GAT",
        73 => "PERC",
        _ => $"{bp.RowId}?"
    };

    static string ParamReadable(ItemFood.ParamsStruct p) => $"{ShortName(p.BaseParam.Value)} +{p.Value}/{p.ValueHQ}% (max {p.Max}/{p.MaxHQ})";

    public override void Draw()
    {
        using var table = ImRaii.Table("food", 4);
        if (!table)
            return;

        ImGui.TableSetupColumn("Icon", ImGuiTableColumnFlags.WidthFixed, 32 * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn("ID", ImGuiTableColumnFlags.WidthFixed, 40 * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthFixed, 300 * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn("Stats");

        var c = new ImGuiListClipper();
        c.Begin(Foods.Count);

        while (c.Step())
        {
            for (var i = c.DisplayStart; i < c.DisplayEnd; i++)
            {
                var (item, food) = Foods[i];

                var prms = string.Join(", ", food.Params.Where(p => p.BaseParam.RowId > 0).Select(p => ParamReadable(p)));

                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                if (Service.Texture.TryGetFromGameIcon(new(item.Icon) { HiRes = true }, out var tex))
                {
                    if (tex.TryGetWrap(out var wrap, out _))
                    {
                        ImGui.Image(wrap.Handle, new(32 * ImGuiHelpers.GlobalScale));
                    }
                }
                ImGui.TableNextColumn();
                ImGui.Text(item.RowId.ToString());
                ImGui.TableNextColumn();
                ImGui.Text(item.Name.ToString());
                ImGui.TableNextColumn();
                ImGui.Text(prms.Length > 0 ? prms : "-");
            }
        }

        c.End();
    }
}
