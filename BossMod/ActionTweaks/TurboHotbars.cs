using FFXIVClientStructs.FFXIV.Client.System.Input;
using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;
using CSInputData = FFXIVClientStructs.FFXIV.Client.System.Input.InputData;

namespace BossMod.ActionTweaks;

public sealed unsafe class TurboHotbars(ConfigRoot configRoot) : IHostedService, IDisposable
{
    private readonly ActionTweaksConfig _config = configRoot.Get<ActionTweaksConfig>();
    private readonly Dictionary<InputId, long> _nextRepeat = [];
    private bool _inHotbarCheck;

    private delegate void CheckHotbarBindingsDelegate(nint self, byte a2);

#nullable disable
    private HookAddress<CheckHotbarBindingsDelegate> _checkHotbarBindingsHook;
    private HookAddress<CSInputData.Delegates.IsInputIdPressed> _isInputIdPressedHook;
#nullable restore
    private EventSubscription? _configSubscription;

    Task IHostedService.StartAsync(CancellationToken cancellationToken)
    {
        _checkHotbarBindingsHook = new("89 54 24 10 53 41 55 41 57", CheckHotbarBindingsDetour, _config.TurboHotbars);
        _isInputIdPressedHook = new(CSInputData.Addresses.IsInputIdPressed, IsInputIdPressedDetour, _config.TurboHotbars);
        _configSubscription = _config.Modified.Subscribe(() => _checkHotbarBindingsHook.Enabled = _isInputIdPressedHook.Enabled = _config.TurboHotbars);
        return Task.CompletedTask;
    }

    Task IHostedService.StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        _configSubscription?.Dispose();
        _checkHotbarBindingsHook?.Dispose();
        _isInputIdPressedHook?.Dispose();
    }

    private void CheckHotbarBindingsDetour(nint self, byte a2)
    {
        _inHotbarCheck = true;
        try
        {
            _checkHotbarBindingsHook.Original(self, a2);
        }
        finally
        {
            _inHotbarCheck = false;
        }
    }

    private bool IsInputIdPressedDetour(CSInputData* self, InputId id)
    {
        var pressed = _isInputIdPressedHook.Original(self, id);
        if (!_inHotbarCheck || !_config.TurboHotbars)
            return pressed;

        var now = Environment.TickCount64;
        if (pressed)
        {
            _nextRepeat[id] = now + _config.TurboHotbarInterval;
            return true;
        }
        if (!self->IsInputIdDown(id))
        {
            _nextRepeat.Remove(id);
            return false;
        }
        if (!_nextRepeat.TryGetValue(id, out var next) || now < next)
            return false;
        _nextRepeat[id] = now + _config.TurboHotbarInterval;
        return true;
    }
}
