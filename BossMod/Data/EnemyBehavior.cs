using System.Globalization;

namespace BossMod.Data;

public static class EnemyBehavior
{
    public const float DefaultTankDistance = 2f;

    public record struct Record(uint OID, string Name, float? TankDistance, float? AggroDistance)
    {
        public readonly bool CanMove => TankDistance.HasValue;
    }

    private static readonly Dictionary<uint, Record> AllRecords = [];

    static EnemyBehavior()
    {
        using var s = Utils.LoadResource("BossMod.Data.EnemyBehavior.tsv");
        string? line;
        while ((line = s.ReadLine()) != null)
        {
            if (line.StartsWith('#'))
                continue;

            if (line.Split('\t') is not [var oidText, var name, var distanceText, .. var rest] || rest.Length > 1)
            {
                Service.PluginLog.Warning($"Error parsing EnemyBehavior: malformed line {line}, expected 3 or 4 fields");
                continue;
            }

            var aggroText = rest.Length == 1 ? rest[0] : null;

            var start = 0;
            if (oidText.StartsWith("0x", StringComparison.Ordinal))
                start = 2;

            if (!uint.TryParse(oidText[start..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var oid))
            {
                Service.PluginLog.Warning($"invalid OID value: {oidText}");
                continue;
            }

            float? tankDistance = null;

            if (distanceText != "-")
            {
                if (float.TryParse(distanceText, out var td))
                {
                    tankDistance = td;
                }
                else
                {
                    Service.PluginLog.Warning($"invalid TankDistance value: {distanceText}");
                    continue;
                }
            }

            float? aggroDistance = null;

            if (aggroText is { } t)
            {
                if (float.TryParse(t, out var ad))
                    aggroDistance = ad;
                else
                {
                    Service.PluginLog.Warning($"invalid AggroDistance value: {t}");
                    continue;
                }
            }

            AllRecords.Add(oid, new(oid, name, tankDistance, aggroDistance));
        }
    }

    public static bool TryGet(uint oid, out Record r) => AllRecords.TryGetValue(oid, out r);
}
