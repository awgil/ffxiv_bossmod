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

#pragma warning disable IDE0047 // who the fuck thought of this
    public static List<Preset> PresetsForClass(RotationDatabase db, Class cls, bool pvp)
        => [.. db.Presets.PresetsForClass(cls).Where(p => p.Modules.Any(m => m.Definition.Classes[(int)cls] && (m.Definition.PvP == PvPCompatibility.PvPOnly) == pvp))];
#pragma warning restore IDE0047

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
            mgr.Activate(preset, true); // keep enabled after death/wipe/etc
            source.Preset = preset;

            UpdateHints(source.Hints, realHints);
            mgr.Update(animLockDelay, isMoving, false);
        }
    }

    void UpdateHints(AIHints ourHints, AIHints theirHints)
    {
        ourHints.ActionsToExecute.Clear();
        theirHints.Enemies.CopyTo(ourHints.Enemies);
        ourHints.PotentialTargets.Clear();
        ourHints.PotentialTargets.AddRange(theirHints.PotentialTargets);
        ourHints.MaxCastTime = theirHints.MaxCastTime;
        ourHints.HighestPotentialTargetPriority = theirHints.HighestPotentialTargetPriority;
        ourHints.ForbiddenDirections.Clear();
        ourHints.ForbiddenDirections.AddRange(theirHints.ForbiddenDirections);
        ourHints.ImminentSpecialMode = theirHints.ImminentSpecialMode;
        ourHints.PredictedDamage.Clear();
        ourHints.PredictedDamage.AddRange(theirHints.PredictedDamage);
    }
}
