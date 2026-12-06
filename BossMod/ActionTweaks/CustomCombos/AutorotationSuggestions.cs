using BossMod.Autorotation;

namespace BossMod.ActionTweaks.CustomCombos;

public sealed class AutorotationSuggestions(WorldState ws, AIHints realHints, RotationDatabase db, BossModuleManager bossmods) : IDisposable
{
    private sealed class Source : IDisposable
    {
        public readonly AIHints Hints = new();
        public readonly RotationModuleManager Manager;
        public Preset? Preset;

        public Source(RotationDatabase db, BossModuleManager bossmods) => Manager = new(db, bossmods, Hints);

        public void Dispose() => Manager.Dispose();
    }

    private readonly Dictionary<string, Source> _sources = [];

    public void Dispose()
    {
        foreach (var s in _sources.Values)
            s.Dispose();
        _sources.Clear();
    }

    public static List<Preset> PresetsForClass(RotationDatabase db, Class cls, bool pvp)
        => [.. db.Presets.PresetsForClass(cls).Where(p => p.Modules.Any(m => m.Definition.Classes[(int)cls] && (m.Definition.PvP == PvPCompatibility.PvPOnly) == pvp))];

    public AIHints ActiveHints => realHints; // also contains non-autorotation actions, eg from out of combat tweaks
    public AIHints? HintsFor(string preset) => _sources.GetValueOrDefault(preset)?.Hints;

    public void Update(HashSet<string> presets, float animLockDelay, bool isMoving)
    {
        foreach (var name in _sources.Keys.Where(k => !presets.Contains(k)).ToList())
        {
            _sources[name].Dispose();
            _sources.Remove(name);
        }

        if (ws.Party.Player() == null)
            return;

        foreach (var name in presets)
        {
            var preset = db.Presets.FindPresetByName(name, StringComparison.Ordinal);
            if (preset == null)
                continue;
            if (!_sources.TryGetValue(name, out var source))
                _sources[name] = source = new(db, bossmods);

            var mgr = source.Manager;
            if (preset != source.Preset || !mgr.Presets.Contains(preset) || mgr.IsForceDisabled)
                mgr.Activate(preset, true); // keep enabled after death/wipe/etc
            source.Preset = preset;

            CopyHints(source.Hints, realHints);
            mgr.Update(animLockDelay, isMoving, false);
        }
    }

    private static void CopyHints(AIHints dest, AIHints src)
    {
        dest.Clear();
        Array.Copy(src.Enemies, dest.Enemies, dest.Enemies.Length);
        dest.PotentialTargets.AddRange(src.PotentialTargets);
        dest.HighestPotentialTargetPriority = src.HighestPotentialTargetPriority;
        dest.ForcedTarget = src.ForcedTarget;
        dest.RecommendedPositional = src.RecommendedPositional;
        dest.ImminentSpecialMode = src.ImminentSpecialMode;
        dest.PredictedDamage.AddRange(src.PredictedDamage);
        Array.Copy(src.Debuffs, dest.Debuffs, dest.Debuffs.Length);
        dest.MaxCastTime = src.MaxCastTime;
    }
}
