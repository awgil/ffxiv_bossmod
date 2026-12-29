using BossMod.Pathfinding;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;

namespace BossMod.Services;

// keeps a grid of floor heights around the player up to date, using MappingTheRealm as a data source
// everything except for ipc event handler is expected to be called from framework thread
public sealed class FloorGridService(ConfigRoot configRoot, WorldState world, IDalamudPluginInterface dalamud) : IHostedService, IDisposable
{
    private const float Margin = 15; // request a larger grid than needed, so that we don't have to refresh it every time player moves
    private const int MaxCells = 1024;
    private const float RefreshHeight = 2; // if player's height changes by more than this, refresh the grid, since layers are centered around the player
    private const float LayerSpacing = 3; // each request only returns a single floor per cell, so we make several at different heights to find floors above and below; walkable floors can't be closer to each other than this
    private const int LayersPerSide = 3; // number of extra layers both above and below the player
    private const float MaxHeight = 6; // if player's height changes by more than this, grid probably describes a different storey, so don't use it at all

    private readonly DeveloperConfig _config = configRoot.Get<DeveloperConfig>();
    private EventSubscriptions? _subscriptions;
    private ICallGateSubscriber<Vector3, float, float, CancellationToken, Task<(Vector2 Origin, int Size, float[] Heights)?>>? _getGrid;
    private ICallGateSubscriber<uint, Vector2, Vector2, object>? _groundChanged;

    private FloorGrid? _grid;
    private int _gridVersion;
    private int _version; // incremented whenever existing grid becomes outdated
    private Task<FloorGrid?>? _request;
    private int _requestVersion;
    private CancellationTokenSource _cancel = new();
    private DateTime _nextRefresh;
    private int _failedVersion = -1; // if equal to current version, last request failed and nothing has changed since then
    private string _status = "not requested";

    public bool Enabled => _config.UseFloorGrids;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (Service.IsMock)
            return Task.CompletedTask;

        _getGrid = dalamud.GetIpcSubscriber<Vector3, float, float, CancellationToken, Task<(Vector2 Origin, int Size, float[] Heights)?>>("MappingTheRealm.GetWalkableGrid");
        _groundChanged = dalamud.GetIpcSubscriber<uint, Vector2, Vector2, object>("MappingTheRealm.GroundChanged");
        _groundChanged.Subscribe(OnGroundChanged);
        _subscriptions = new(
            _config.Modified.Subscribe(() => Interlocked.Increment(ref _version)),
            world.CurrentZoneChanged.Subscribe(_ => Reset())
        );
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        _groundChanged?.Unsubscribe(OnGroundChanged);
        _subscriptions?.Dispose();
        _cancel.Cancel();
        _cancel.Dispose();
    }

    public override string ToString() => $"{_status}; {_grid?.ToString() ?? "no grid"}";

    // set up obstacles for current pathfinding bounds; does nothing if the grid is not available (yet)
    public void Apply(WorldState ws, Actor player, AIHints hints)
    {
        // when viewing replays, player can be in a completely different zone
        if (!Enabled || _getGrid == null || ws != world)
            return;

        var bounds = hints.PathfindMapBounds;
        var center = hints.PathfindMapCenter;
        if (Find(player.PosRot.XYZ(), center, bounds) is { } grid)
        {
            hints.PathfindMapFloors = grid;
            hints.PathfindMapObstacles = grid.BlockedRegion(center, bounds.PfHalfWidth, bounds.PfHalfHeight);
        }
    }

    private FloorGrid? Find(Vector3 player, WPos center, ArenaBounds bounds)
    {
        FinishRequest();

        if (Service.Condition.Any(ConditionFlag.BetweenAreas, ConditionFlag.BetweenAreas51, ConditionFlag.InFlight, ConditionFlag.Diving))
            return null;

        var rotated = bounds is ArenaBoundsRect { Rotation.Rad: not 0 };
        var halfSize = MathF.Max(bounds.PfHalfWidth, bounds.PfHalfHeight) * (rotated ? 1.4143f : 1);

        // if pathfinding cells don't match grid cells exactly, use a finer grid to reduce sampling error
        var aligned = !rotated && bounds.MapResolution == 0.5f && center.X * 2 % 1 == 0 && center.Z * 2 % 1 == 0;
        var cellSize = aligned || halfSize + Margin > MaxCells * 0.125f ? 0.5f : 0.25f;
        var radius = MathF.Min(halfSize + Margin, MaxCells * cellSize * 0.5f);
        halfSize = MathF.Min(halfSize, radius - Margin);

        // position in the air doesn't tell us anything useful, wait until we land
        var airborne = Service.Condition.Any(ConditionFlag.Jumping, (ConditionFlag)47);
        if (_request == null && !airborne && NeedRefresh(player, center, halfSize, cellSize))
        {
            _requestVersion = Volatile.Read(ref _version);
            _request = Request(_getGrid!, player, center, radius, cellSize, _config.AllowLedgeDrops ? FloorGrid.DefaultMaxDrop : 0, _cancel.Token);
        }

        return _grid != null && MathF.Abs(_grid.PlayerHeight - player.Y) <= MaxHeight ? _grid : null;
    }

    private bool NeedRefresh(Vector3 player, WPos center, float halfSize, float cellSize)
    {
        // if last request failed, retry early if something has changed (eg mesh is ready now)
        var version = Volatile.Read(ref _version);
        var changedSinceFailure = _failedVersion >= 0 && _failedVersion != version;
        if (DateTime.Now < _nextRefresh && !changedSinceFailure)
            return false;

        return _grid == null
            || _gridVersion != version
            || _grid.CellSize > cellSize
            || !_grid.Covers(center, halfSize)
            || MathF.Abs(_grid.PlayerHeight - player.Y) > RefreshHeight
            || !_grid.IsReachable(new(player.X, player.Z));
    }

    private void FinishRequest()
    {
        if (_request is not { IsCompleted: true } request)
            return;

        _request = null;
        if (request.IsCompletedSuccessfully && request.Result is { } grid)
        {
            _grid = grid;
            _gridVersion = _requestVersion;
            _failedVersion = -1;
            _nextRefresh = DateTime.Now.AddSeconds(0.5f);
            _status = "ok";
        }
        else
        {
            // keep using old grid, if any
            _failedVersion = _requestVersion;
            _nextRefresh = DateTime.Now.AddSeconds(2);
            var status = request.Exception?.InnerException?.Message ?? "no mesh or no floor near player";
            if (_status != status)
                Service.Log($"[FloorGrid] Request failed: {status}");
            _status = status;
        }
    }

    private static async Task<FloorGrid?> Request(ICallGateSubscriber<Vector3, float, float, CancellationToken, Task<(Vector2 Origin, int Size, float[] Heights)?>> ipc, Vector3 player, WPos center, float radius, float cellSize, float maxDrop, CancellationToken cancel)
    {
        // note: all requests have to be started from framework thread, ie before first await
        var requests = new Task<(Vector2 Origin, int Size, float[] Heights)?>[2 * LayersPerSide + 1];
        for (var i = 0; i < requests.Length; ++i)
            requests[i] = ipc.InvokeFunc(new(center.X, player.Y + (i - LayersPerSide) * LayerSpacing, center.Z), radius, cellSize, cancel);

        var results = await Task.WhenAll(requests).ConfigureAwait(false);
        var layers = results.OfType<(Vector2 Origin, int Size, float[] Heights)>().ToList();
        if (layers.Count < results.Length)
            return null;

        // origin and size depend only on horizontal position, so they are the same for all layers
        var (origin, size, _) = layers[0];
        return await Task.Run(() => FloorGrid.Create(new(origin), size, cellSize, [.. layers.Select(l => l.Heights)], player, maxDrop), cancel).ConfigureAwait(false);
    }

    private void Reset()
    {
        _cancel.Cancel();
        _cancel.Dispose();
        _cancel = new();
        _request = null;
        _grid = null;
        _failedVersion = -1;
        _nextRefresh = default;
        _status = "not requested";
    }

    // note: this can be called from any thread
    private void OnGroundChanged(uint territory, Vector2 min, Vector2 max)
    {
        if (territory == world.CurrentZone)
            Interlocked.Increment(ref _version);
    }
}
