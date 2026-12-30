using Autofac;
using BossMod.Autorotation;

namespace BossMod;

// utility for applying replay operations to world state, accurate scrolling, etc.
public sealed class ReplayPlayer(Replay replay, WorldState ws, RotationModuleManager rmm, ConfigRoot configRoot) : IDisposable
{
    private int _nextOp; // first unexecuted operation; note that it corresponds to first operation with timestamp > that worldstate's current
    public readonly Replay Replay = replay;
    public readonly WorldState WorldState = ws;
    private EventSubscriptions _replayEvents = new();

    public bool HandleReplayEvents
    {
        get;
        set
        {
            _replayEvents.Dispose();
            _replayEvents = new();
            field = value;
            if (value)
                AddEventHandlers();
        }
    }

    private void AddEventHandlers()
    {
        _replayEvents.Add(WorldState.ReplayState.ActivePresetsChanged.Subscribe(p =>
        {
            if (rmm.PlayerSlot != 0)
                return;

            rmm.Clear();
            foreach (var active in p.Presets)
                rmm.Activate(active);
        }));

        _replayEvents.Add(WorldState.ReplayState.RoleAssignmentsChanged.Subscribe(p =>
        {
            foreach (var (i, assignment) in p.Assignments.Index())
            {
                if (assignment == PartyRolesConfig.Assignment.Unassigned)
                    continue;

                if (WorldState.Party.Members[i] is { ContentId: > 0 and var cid })
                    configRoot.Get<PartyRolesConfig>().ReplayAssignments[cid] = assignment;
            }
        }));
    }

    public void Dispose()
    {
        _replayEvents.Dispose();
    }

    // execute next group of operations that share timestamp; returns false if we've reached the end
    public bool TickForward()
    {
        if (_nextOp == Replay.Ops.Count)
            return false;

        var ts = Replay.Ops[_nextOp].Timestamp;
        while (_nextOp < Replay.Ops.Count && Replay.Ops[_nextOp].Timestamp == ts)
            WorldState.Execute(Replay.Ops[_nextOp++]);
        return true;
    }

    // execute actions to advance current time to specific timestamp
    // after this call, next-op points to first operation with timestamp *greater* than what was passed, and world's current time is *less than or equal* to what was passed
    public void AdvanceTo(DateTime timestamp, Action update)
    {
        while (_nextOp < Replay.Ops.Count && Replay.Ops[_nextOp].Timestamp <= timestamp)
        {
            TickForward();
            update();
        }
    }

    public DateTime NextTimestamp() => _nextOp < Replay.Ops.Count ? Replay.Ops[_nextOp].Timestamp : default;
    public DateTime CurrTimestamp() => _nextOp > 0 ? Replay.Ops[_nextOp - 1].Timestamp : default;
    public DateTime PrevTimestamp()
    {
        var curr = CurrTimestamp();
        for (var i = _nextOp - 1; i >= 0; i--)
            if (Replay.Ops[i].Timestamp < curr)
                return Replay.Ops[i].Timestamp;
        return default;
    }

    public static ILifetimeScope CreateScope(Replay r, ILifetimeScope scope) => scope.BeginLifetimeScope(ctx =>
    {
        ctx.Register(_ => r).SingleInstance();
        ctx.Register(_ => new WorldState(r.QPF, r.GameVersion)).SingleInstance();
        ctx.RegisterType<ReplayPlayer>().SingleInstance();
    });

    public static void WithPlayer(Replay r, ILifetimeScope scope, Action<ReplayPlayer> func)
    {
        using var s = CreateScope(r, scope);
        func(s.Resolve<ReplayPlayer>());
    }
}
