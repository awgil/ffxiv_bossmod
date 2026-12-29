using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;
using Framework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace BossMod.Services;

internal sealed class UAVService(ConfigRoot configRoot, WorldState ws, BossModuleManager bossmod) : IHostedService, IDisposable
{
    private readonly DeveloperConfig _config = configRoot.Get<DeveloperConfig>();
    private Vector3? _savedUpDirection;
    private Vector3? _position; // current camera position, null if uav mode is not active
    private Vector3 _velocity;
    private float? _floorHeight; // height of the arena floor, null if uav mode is not active
    private bool _floorOutdated; // if true, arena has changed since floor height was last measured
    private WPos _lastCenter;
    private ArenaBounds? _lastBounds;

    private const float CameraHeight = 50; // above the floor
    private const float MaxFloorDistance = 20; // if player is higher than this above the floor (eg still falling), wait before measuring its height
    private const float GlideSpeed = 4; // higher is faster; camera covers ~95% of the distance in (4.75 / speed) seconds
    private const float MaxGlideDistance = 200; // if arena center moves further than this, assume it's a completely different arena and jump there immediately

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

    // arena center can change at any point during the fight, so this is evaluated every time camera is updated
    private Vector3? DesiredPosition()
    {
        if (!_config.UavEnabled || bossmod.ActiveModule is not { } module)
            return null;

        UpdateFloorHeight(module.Arena);
        return _floorHeight is { } floor ? module.Arena.Center.ToVec3(floor + CameraHeight) : null;
    }

    // some arenas have several floors at very different heights, so don't follow the player - only measure on pull and when arena changes
    private void UpdateFloorHeight(MiniArena arena)
    {
        if (_lastCenter != arena.Center || !ReferenceEquals(_lastBounds, arena.Bounds))
        {
            _lastCenter = arena.Center;
            _lastBounds = arena.Bounds;
            _floorOutdated = true;
        }

        if (!_floorOutdated || ws.Party.Player() is not { } player)
            return;

        // arena often changes before player gets there, so wait until they do
        // start slightly above player's feet, otherwise ray could start below the floor and miss it
        if (arena.InBounds(player.Position) && BGCollisionModule.RaycastMaterialFilter(player.PosRot.XYZ() + Vector3.UnitY, -Vector3.UnitY, out var hit, MaxFloorDistance + 1))
        {
            _floorHeight = hit.Point.Y;
            _floorOutdated = false;
        }

        // on pull we need some height immediately, this is a good enough guess until we can measure it
        _floorHeight ??= player.PosRot.Y;
    }

    // critically damped spring: accelerates and slows down smoothly without overshooting, regardless of framerate
    private Vector3 Glide(Vector3 desired, float dt)
    {
        if (_position is not { } current || Vector3.Distance(current, desired) > MaxGlideDistance)
        {
            _velocity = default;
            _position = desired;
            return desired;
        }

        var offset = current - desired;
        var delta = (_velocity + GlideSpeed * offset) * dt;
        var decay = MathF.Exp(-GlideSpeed * dt);
        _velocity = (_velocity - GlideSpeed * delta) * decay;
        var position = desired + (offset + delta) * decay;
        _position = position;
        return position;
    }

    private unsafe void UpdateDetour(CameraBase* self)
    {
        _updateHook.Original(self);

        if (self != &CameraManager.Instance()->Camera->CameraBase)
            return;

        if (DesiredPosition() is not { } desired)
        {
            _position = null;
            _floorHeight = null;
            _lastBounds = null;
            if (_savedUpDirection is { } dir)
                self->SceneCamera.Vector_1 = dir;
            _savedUpDirection = null;
            return;
        }

        var position = Glide(desired, Framework.Instance()->FrameDeltaTime);

        ref var scene = ref self->SceneCamera;
        _savedUpDirection ??= scene.Vector_1;
        scene.Position = position;
        scene.LookAtVector = position - Vector3.UnitY;
        scene.Vector_1 = new(0, 0, -1);
    }
}
