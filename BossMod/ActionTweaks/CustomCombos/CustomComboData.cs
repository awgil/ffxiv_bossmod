namespace BossMod.ActionTweaks.CustomCombos;

public static class CustomComboData
{
    public readonly record struct ActionEntry(uint ID, string Name, int Level, uint Icon, string Upgrades);

    private const int ReplaceTypeTrait = 3; // permanent trait upgrades
    private static readonly Dictionary<(Class, bool), List<ActionEntry>> _actionsPerClass = [];
    private static Dictionary<uint, List<uint>>? _upgradesOfBase;

    private static Dictionary<uint, uint> UpgradeToBase => field ??= BuildUpgradeMap();
    private static Dictionary<uint, (uint Start, string Name)> PvPRoutes => field ??= BuildPvPRoutes(); // any step of a pvp combo button -> its first action

    public static uint Canonical(uint action)
    {
        for (var i = 0; i < 8 && UpgradeToBase.TryGetValue(action, out var b); ++i)
            action = b;
        return PvPRoutes.TryGetValue(action, out var route) ? route.Start : action;
    }

    public static bool IsPvPRouteStart(uint action) => PvPRoutes.TryGetValue(action, out var route) && route.Start == action;
    public static bool IsUpgrade(uint action) => UpgradeToBase.ContainsKey(action);

    // highest trait upgrade of a base action available at given level
    public static uint DisplayAction(uint baseAction, int level)
    {
        _upgradesOfBase ??= UpgradeToBase.Keys.GroupBy(Canonical).ToDictionary(g => g.Key, g => g.OrderBy(ActionLevel).ToList());
        var res = baseAction;
        if (level > 0 && _upgradesOfBase.TryGetValue(baseAction, out var upgrades))
            foreach (var u in upgrades)
                if (ActionLevel(u) <= level)
                    res = u;
        return res;
    }

    public static List<ActionEntry> ActionsForClass(Class job, bool pvp = false)
    {
        if (_actionsPerClass.TryGetValue((job, pvp), out var list))
            return list;

        Dictionary<uint, List<string>> upgradeNames = [];
        foreach (var (upgrade, b) in UpgradeToBase)
            if (Service.LuminaRow<Lumina.Excel.Sheets.Action>(upgrade) is { } u)
                upgradeNames.GetOrAdd(Canonical(b)).Add(u.Name.ToString());

        list = [];
        foreach (var row in Service.LuminaSheet<Lumina.Excel.Sheets.Action>())
        {
            if (!(row.IsPlayerAction || pvp && IsPvPRouteStart(row.RowId)) || row.IsPvP != pvp || !pvp && row.ClassJobLevel == 0 || row.Name.IsEmpty || IsUpgrade(row.RowId))
                continue;
            var allowed = ActionDefinitions.Instance.SpellAllowedClasses(row);
            if (job != Class.None ? !allowed[(int)job] : allowed.Raw == 0)
                continue;
            var upgrades = upgradeNames.TryGetValue(row.RowId, out var names) ? string.Join(" / ", names) : "";
            list.Add(new(row.RowId, ActionName(row.RowId), row.ClassJobLevel, row.Icon, upgrades));
        }
        list.Sort((a, b) => a.Level != b.Level ? a.Level.CompareTo(b.Level) : a.ID.CompareTo(b.ID));
        _actionsPerClass[(job, pvp)] = list;
        return list;
    }

    public static bool ContinuesCombo(uint prev, uint next)
        => Canonical(Service.LuminaRow<Lumina.Excel.Sheets.Action>(Canonical(next))?.ActionCombo.RowId ?? 0) == Canonical(prev);

    public static string ActionName(uint id) => IsPvPRouteStart(id) ? PvPRoutes[id].Name : Service.LuminaRow<Lumina.Excel.Sheets.Action>(id)?.Name.ToString() ?? $"#{id}";
    public static uint ActionIcon(uint id) => Service.LuminaRow<Lumina.Excel.Sheets.Action>(id)?.Icon ?? 0;
    public static int ActionLevel(uint id) => Service.LuminaRow<Lumina.Excel.Sheets.Action>(id)?.ClassJobLevel ?? 0;

    private static Dictionary<uint, (uint Start, string Name)> BuildPvPRoutes()
    {
        Dictionary<uint, (uint, string)> res = [];
        foreach (var row in Service.LuminaSheet<Lumina.Excel.Sheets.ActionComboRoute>())
        {
            var actions = row.Action.Select(a => a.RowId).Where(id => id != 0).ToList();
            if (actions.Count < 2 || !(Service.LuminaRow<Lumina.Excel.Sheets.Action>(actions[0])?.IsPvP ?? false))
                continue;
            foreach (var a in actions)
                res.TryAdd(a, (actions[0], row.Name.ToString()));
        }
        return res;
    }

    private static Dictionary<uint, uint> BuildUpgradeMap()
    {
        Dictionary<uint, uint> res = [];
        foreach (var rows in Service.LuminaGameData!.GetSubrowExcelSheet<Lumina.Excel.Sheets.ReplaceAction>()!)
        {
            foreach (var row in rows)
            {
                var from = row.Action.RowId;
                if (from == 0)
                    continue;
                ReadOnlySpan<sbyte> types = [row.Type1, row.Type2, row.Type3, row.Type4];
                for (var i = 0; i < row.ReplaceActions.Count && i < types.Length; ++i)
                {
                    var to = row.ReplaceActions[i].RowId;
                    if (types[i] == ReplaceTypeTrait && to != 0 && to != from)
                        res.TryAdd(to, from);
                }
            }
        }
        return res;
    }
}
