using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;
using Framework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;
using RenderCamera = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Camera;
using SceneCamera = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Camera;

namespace BossMod.Services;

internal sealed class UAVService(ConfigRoot configRoot, WorldState ws, BossModuleManager bossmod) : IHostedService, IDisposable
{
    private readonly DeveloperConfig _config = configRoot.Get<DeveloperConfig>();
    private Vector3? _savedUpDirection;
    private float? _savedNearPlane;
    private Vector3? _position; // current camera position, null if uav mode is not active
    private Vector3 _velocity;
    private float? _floorHeight; // height of the arena floor, null if uav mode is not active
    private bool _floorOutdated; // if true, arena has changed since floor height was last measured
    private WPos _lastCenter;
    private ArenaBounds? _lastBounds;
    private Vector2 _arenaHalfSize; // x is west-east, y is north-south

    private const float MinCameraHeight = 30; // above the floor; for tiny arenas, otherwise camera could end up inside the boss
    private const float ArenaMargin = 1.1f; // leave some space between arena border and screen edge
    private const float VisibleHeight = 20; // everything higher than this above the floor is not rendered, otherwise ceiling could block the view
    private const float MaxFloorDistance = 20; // if player is higher than this above the floor (eg still falling), wait before measuring its height
    private const float GlideSpeed = 4; // higher is faster; camera covers ~95% of the distance in (4.75 / speed) seconds
    private const float MaxGlideDistance = 200; // if arena center moves further than this, assume it's a completely different arena and jump there immediately

    // Client::Graphics::Scene::CameraManager.Update, calculates final view matrix from the state of active camera
    private unsafe delegate nint UpdateRenderDelegate(SceneCameraManagerEx* self);

#nullable disable
    private HookAddress<CameraBase.Delegates.Update> _updateHook;
    private HookAddress<UpdateRenderDelegate> _updateRenderHook;
#nullable restore

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        unsafe
        {
            _updateHook = new((nint)CameraManager.Instance()->Camera->CameraBase.VirtualTable->Update, UpdateDetour);
            _updateRenderHook = new("4C 8B DC 49 89 5B ?? 49 89 73 ?? 49 89 7B ?? 55 49 8D AB", UpdateRenderDetour);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public unsafe void Dispose()
    {
        _updateHook.Dispose();
        _updateRenderHook.Dispose();

        // unlike position and direction, game doesn't recalculate this every frame
        var camera = CameraManager.Instance()->Camera;
        if (camera != null)
            RestoreNearPlane(ref camera->CameraBase.SceneCamera);
    }

    // arena center can change at any point during the fight, so this is evaluated every time camera is updated
    private unsafe Vector3? DesiredPosition(RenderCamera* camera)
    {
        if (!_config.UavEnabled || bossmod.ActiveModule is not { } module)
            return null;

        UpdateFloorHeight(module.Arena);
        return _floorHeight is { } floor ? module.Arena.Center.ToVec3(floor + CameraHeight(camera)) : null;
    }

    // find height at which the whole arena fits on screen
    // a point at offset X from the center of the view and distance D from the camera is projected to X * M11 / D, where 1 is the edge of the screen (same for Y and M22)
    // projection matrix already accounts for fov and aspect ratio: M22 is 1 / tan(fov / 2), M11 is M22 / aspect
    private unsafe float CameraHeight(RenderCamera* camera)
    {
        ref var proj = ref camera->ProjectionMatrix;
        return Math.Max(MinCameraHeight, ArenaMargin * Math.Max(_arenaHalfSize.X * proj.M11, _arenaHalfSize.Y * proj.M22));
    }

    // arena radius is not enough, since long side of the arena could be along the long side of the screen
    private static Vector2 ArenaHalfSize(ArenaBounds bounds)
    {
        switch (bounds)
        {
            case ArenaBoundsRect rect:
                var dir = Vector2.Abs(rect.Orientation.ToVec2());
                return new(rect.HalfWidth * dir.Y + rect.HalfHeight * dir.X, rect.HalfWidth * dir.X + rect.HalfHeight * dir.Y);
            case ArenaBoundsCustom custom:
                var size = Vector2.Zero;
                foreach (var part in custom.Poly.Parts)
                    foreach (var v in part.Exterior)
                        size = Vector2.Max(size, Vector2.Abs(v.ToVec2()));
                return size;
            default:
                return new(bounds.Radius);
        }
    }

    // some arenas have several floors at very different heights, so don't follow the player - only measure on pull and when arena changes
    private void UpdateFloorHeight(MiniArena arena)
    {
        if (_lastCenter != arena.Center || !ReferenceEquals(_lastBounds, arena.Bounds))
        {
            _lastCenter = arena.Center;
            _lastBounds = arena.Bounds;
            _arenaHalfSize = ArenaHalfSize(arena.Bounds);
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

        if (DesiredPosition(self->SceneCamera.RenderCamera) is not { } desired)
        {
            _position = null;
            _floorHeight = null;
            _lastBounds = null;
            if (_savedUpDirection is { } dir)
                self->SceneCamera.Vector_1 = dir;
            _savedUpDirection = null;
            RestoreNearPlane(ref self->SceneCamera);
            return;
        }

        var position = Glide(desired, Framework.Instance()->FrameDeltaTime);

        ref var scene = ref self->SceneCamera;
        _savedUpDirection ??= scene.Vector_1;
        scene.Position = position;
        scene.LookAtVector = position - Vector3.UnitY;
        scene.Vector_1 = new(0, 0, -1);
        CameraManager.Instance()->Camera->DirH = 0; // movement controls are relative to this, 0 is north

        // camera is looking straight down, so near plane is parallel to the floor
        _savedNearPlane ??= scene.RenderCamera->NearPlane;
        scene.RenderCamera->NearPlane = Math.Max(_savedNearPlane.Value, position.Y - (_floorHeight ?? 0) - VisibleHeight);
    }

    private unsafe void RestoreNearPlane(ref SceneCamera scene)
    {
        if (_savedNearPlane is { } near)
            scene.RenderCamera->NearPlane = near;
        _savedNearPlane = null;
    }

    // camera shake caused by actions is applied on top of camera position and direction, so it can't be suppressed in UpdateDetour
    // game recalculates these offsets every frame, so there's no need to restore them
    private unsafe nint UpdateRenderDetour(SceneCameraManagerEx* self)
    {
        if (_position != null)
        {
            self->VfxShakePosition = default;
            self->VfxShakeRotation = default;
            self->TimelineShakePosition = default;
            self->TimelineShakeRotation = default;
        }

        return _updateRenderHook.Original(self);
    }
}
