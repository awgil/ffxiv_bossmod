using BossMod.Services;

namespace BossMod.Autorotation;

public sealed class RotationDatabase(PresetDatabase presets, PlanDatabase plans, ModulePackService loader) : IDisposable
{
    public PresetDatabase Presets => presets;
    public PlanDatabase Plans => plans;

    // presets only depend on rotation modules, reloading them when nothing changed there would leave stale copies active
    private readonly EventSubscriptions _subscriptions = new(
        RotationModuleRegistry.Modified.Subscribe(presets.Load),
        loader.Modified.Subscribe(plans.Load)
    );

    public void Dispose()
    {
        _subscriptions.Dispose();
    }
}
