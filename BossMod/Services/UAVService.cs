using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;

namespace BossMod.Services;

internal sealed class UAVService : IHostedService, IDisposable
{
    public Vector3? Position;
    private Vector3? _savedUpDirection;

#nullable disable
    private HookAddress<CameraBase.Delegates.Update> _updateHook;
#nullable restore

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        unsafe
        {
            _updateHook = new((nint)CameraManager.Instance()->Camera->CameraBase.VirtualTable->Update, UpdateDetour);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        _updateHook.Dispose();
    }

    public void Observe(BossModule? module)
    {
        if (module == null)
            return;

        Position = module.Arena.Center.ToVec3(50);
    }

    private unsafe void UpdateDetour(CameraBase* self)
    {
        _updateHook.Original(self);

        if (self != &CameraManager.Instance()->Camera->CameraBase)
            return;

        if (Position is not { } position)
        {
            if (_savedUpDirection is { } dir)
                self->SceneCamera.Vector_1 = dir;
            _savedUpDirection = null;
            return;
        }

        ref var scene = ref self->SceneCamera;
        _savedUpDirection ??= scene.Vector_1;
        scene.Position = position;
        scene.LookAtVector = position - Vector3.UnitY;
        scene.Vector_1 = new(0, 0, -1);
    }
}
