namespace BossMod;

// values are row ids in BaseParam sheet
public enum PlayerStat : uint
{
    None,
    Strength = 1,
    Dexterity = 2,
    // vitality = 3, useless
    Intelligence = 4,
    Mind = 5,
    // piety = 6, useless
    DirectHit = 22,
    CriticalHit = 27,
    Determination = 44,
    SkillSpeed = 45,
    SpellSpeed = 46,
}

public record struct BattleFood(uint ItemId, PlayerStat Major, PlayerStat Minor, int MaxNQ, int MaxHQ);

public static class Food
{
    public const uint StatusWellFed = 48;

    // indexed by ItemFood row, item id is 0 if food has different kind of bonuses
    private static readonly BattleFood[] BattleFoodsByFoodId = CollectBattleFoods();

    public static readonly BattleFood[] BattleFoods = [.. BattleFoodsByFoodId.Where(f => f.ItemId > 0)];

    public static readonly PlayerStat[] PotionTypesByFoodId = CollectPotionTypes();

    public static PlayerStat GetPotionType(ushort statusParam)
    {
        if (statusParam >= 10000) // hq
            statusParam -= 10000;

        return PotionTypesByFoodId.BoundSafeAt(statusParam);
    }

    public static BattleFood GetBattleFood(ushort statusParam) => BattleFoodsByFoodId.BoundSafeAt(statusParam >= 10000 ? statusParam - 10000 : statusParam);

    private static BattleFood[] CollectBattleFoods()
    {
        static bool isUseful(Lumina.Excel.Sheets.ItemFood.ParamsStruct p) => p.BaseParam.RowId > 0 && Enum.IsDefined((PlayerStat)p.BaseParam.RowId);

        var itemFoodSheet = Service.LuminaSheet<Lumina.Excel.Sheets.ItemFood>()!;
        var res = new BattleFood[itemFoodSheet.Count];
        foreach (var item in Service.LuminaSheet<Lumina.Excel.Sheets.Item>()!)
        {
            var data = item.ItemAction.Value.Data;
            if (data[0] != StatusWellFed || !itemFoodSheet.TryGetRow(data[1], out var food))
                continue;

            // params are always sorted: major substat, vitality, minor substat
            var major = food.Params[0];
            var minor = food.Params[2];
            // very low level food has flat bonuses, ignore it
            if (major.IsRelative && isUseful(major) && isUseful(minor))
                res[data[1]] = new(item.RowId, (PlayerStat)major.BaseParam.RowId, (PlayerStat)minor.BaseParam.RowId, major.Max, major.MaxHQ);
        }
        return res;
    }

    private static PlayerStat[] CollectPotionTypes()
    {
        var itemFoodSheet = Service.LuminaSheet<Lumina.Excel.Sheets.ItemFood>();
        var foodCount = itemFoodSheet.Count;

        var types = new PlayerStat[foodCount];
        for (var i = 0; i < foodCount; i++)
        {
            var primaryBaseParam = itemFoodSheet[(uint)i].Params[0].BaseParam.RowId;
            if (primaryBaseParam is 1 or 2 or 4 or 5)
                types[i] = (PlayerStat)primaryBaseParam;
        }

        return types;
    }
}
