using BossMod.Autorotation;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Plugin.Ipc;
using System.Threading;
using System.Threading.Tasks;

namespace BossMod.QuestBattle;

public record struct Waypoint(Vector3 Position, bool Pathfind = true);

public enum NavigationStrategy
{
    // keep moving to destination even if in combat
    Continue,
    // clear waypoints upon entering combat
    Stop,
    // clear waypoints upon entering combat, repath when combat ends
    Pause,
}

// TODO: get rid of this (runtime dependency on vnav)
class PathfindNoop : ICallGateSubscriber<Vector3, Vector3, bool, Task<List<Vector3>>?>
{
    bool ICallGateSubscriber.HasAction => false;
    bool ICallGateSubscriber.HasFunction => true;
    public void InvokeAction(Vector3 arg1, Vector3 arg2, bool arg3) { }
    public Task<List<Vector3>>? InvokeFunc(Vector3 arg1, Vector3 arg2, bool arg3) => null;
    public void Subscribe(Action<Vector3, Vector3, bool> action) { }
    public void Unsubscribe(Action<Vector3, Vector3, bool> action) { }
}

class PathReadyNoop : ICallGateSubscriber<bool>
{
    bool ICallGateSubscriber.HasAction => false;
    bool ICallGateSubscriber.HasFunction => true;
    public void InvokeAction() { }
    public bool InvokeFunc() => true;
    public void Subscribe(Action action) { }
    public void Unsubscribe(Action action) { }
}

public class QuestObjective(WorldState ws)
{
    public readonly WorldState World = ws;
    public string Name { get; private set; } = "";
    public readonly List<Waypoint> Connections = [];
    public NavigationStrategy NavigationStrategy = NavigationStrategy.Pause;

    public string DisplayName
    {
        get
        {
            if (Name.Length > 0)
                return Name;

            if (Connections.Count > 0)
                return Utils.Vec3String(Connections.Last().Position);

            return "<none>";
        }
    }

    public bool ForceStopNavigation;
    public bool Completed;

    public Action<Actor, AIHints>? AddAIHints;
    public Action<Actor>? OnModelStateChanged;
    public Action<Actor, ActorStatus>? OnStatusGain;
    public Action<Actor, ActorStatus>? OnStatusLose;
    public Action<Actor>? OnActorEventStateChanged;
    public Action<Actor, ushort, ushort>? OnEventObjectAnimation;
    public Action<Actor>? OnActorCreated;
    public Action<Actor>? OnActorDestroyed;
    public Action<Actor>? OnActorCombatChanged;
    public Action<Actor>? OnActorKilled;
    public Action<Actor>? OnActorTargetableChanged;
    public Action<Actor, ActorCastEvent>? OnEventCast;
    public Action<WorldState.OpMapEffect>? OnMapEffect;
    public Action<WorldState.OpDirectorUpdate>? OnDirectorUpdate;
    public Action<ClientState.OpDutyActionsChange>? OnDutyActionsChange;
    public Action<ConditionFlag, bool>? OnConditionChange;
    public Action? OnNavigationComplete;
    public Action? Update;

    public QuestObjective Named(string name)
    {
        Name = name;
        return this;
    }

    public QuestObjective WithConnection(Vector3 conn) => WithConnection(new Waypoint(conn));
    public QuestObjective WithConnection(Waypoint conn)
    {
        Connections.Add(conn);
        return this;
    }

    public QuestObjective WithConnections(params Vector3[] connections)
    {
        Connections.AddRange(connections.Select(c => new Waypoint(c)));
        return this;
    }
    public QuestObjective WithConnections(params Waypoint[] connections)
    {
        Connections.AddRange(connections);
        return this;
    }

    public QuestObjective With(Action<QuestObjective> act)
    {
        act(this);
        return this;
    }

    public QuestObjective MoveHint(WPos destination, float weight = 0.5f)
    {
        AddAIHints += (player, hints) =>
        {
            hints.GoalZones.AddSimple(p => p.InCircle(destination, 2), weight);
        };
        return this;
    }

    public QuestObjective MoveHint(Vector3 destination) => MoveHint(new WPos(destination.XZ()));

    public QuestObjective PauseForCombat(bool pause)
    {
        NavigationStrategy = pause ? NavigationStrategy.Pause : NavigationStrategy.Continue;
        return this;
    }

    public QuestObjective StopOnCombat()
    {
        NavigationStrategy = NavigationStrategy.Stop;
        return this;
    }

    public QuestObjective CompleteOnTargetable(uint oid, bool targetable)
    {
        OnActorTargetableChanged += (act) => CompleteIf(act.OID == oid && act.IsTargetable == targetable);
        return this;
    }

    public QuestObjective CompleteOnCreated(uint oid)
    {
        OnActorCreated += (act) => CompleteIf(act.OID == oid);
        return this;
    }

    public QuestObjective CompleteOnKilled(uint oid, int required = 1)
    {
        var killed = 0;
        OnActorKilled += (act) =>
        {
            if (act.OID == oid && ++killed >= required)
                Completed = true;
        };
        return this;
    }

    public QuestObjective CompleteOnDestroyed(uint oid)
    {
        OnActorDestroyed += (act) => CompleteIf(act.OID == oid);
        return this;
    }

    public QuestObjective CompleteOnState7(uint oid)
    {
        OnActorEventStateChanged += (act) => CompleteIf(act.OID == oid && act.EventState == 7);
        return this;
    }

    public QuestObjective ThenWait(float seconds)
    {
        var until = DateTime.MaxValue;
        OnNavigationComplete += () => until = World.FutureTime(seconds);
        Update += () => CompleteIf(World.CurrentTime > until);
        return this;
    }

    public QuestObjective Hints(Action<Actor, AIHints> addHints)
    {
        AddAIHints += addHints;
        return this;
    }

    public QuestObjective WithInteract<OID>(OID targetOid, bool allowInCombat = false) where OID : Enum
        => WithInteract((uint)(object)targetOid, allowInCombat);

    public QuestObjective WithInteract(uint targetOid, bool allowInCombat = false)
    {
        AddAIHints += (player, hints) =>
        {
            if (!player.InCombat || allowInCombat)
                hints.InteractWithOID(World, targetOid);
        };
        return this;
    }

    public QuestObjective CompleteAtDestination()
    {
        OnNavigationComplete += () => Completed = true;
        return this;
    }

    public static QuestObjective Combat(WorldState ws, params Vector3[] connections)
        => new QuestObjective(ws).WithConnections(connections)
            .With(obj =>
            {
                obj.OnActorCombatChanged += (act) => obj.CompleteIf(act.OID == 0 && !act.InCombat);
            });

    public static QuestObjective StandardInteract(WorldState ws, uint oid, params Vector3[] connections) => new QuestObjective(ws)
        .WithConnections(connections)
        .WithInteract(oid)
        .CompleteOnState7(oid);

    public override string ToString() => $"{Name}{(Connections.Count == 0 ? "" : Utils.Vec3String(Connections.Last().Position))}";

    public void CompleteIf(bool c) { Completed |= c; }
}

public abstract class QuestBattle : ZoneModule
{
    private readonly EventSubscriptions _subscriptions;
    private readonly ZoneModuleConfig _config = Service.Config.Get<ZoneModuleConfig>();

    public readonly List<QuestObjective> Objectives;
    public int CurrentObjectiveIndex { get; private set; }
    public QuestObjective? CurrentObjective => CurrentObjectiveIndex >= 0 && CurrentObjectiveIndex < Objectives.Count ? Objectives[CurrentObjectiveIndex] : null;

    // these fields are moved here from QBD
    private readonly record struct NavigationWaypoint(Vector3 Position, bool SpecifiedInPath);
    private readonly record struct NavigationPath(List<NavigationWaypoint> Waypoints, bool Incomplete);
    private Task<NavigationPath>? PathfindTask;
    private List<NavigationWaypoint> CurrentWaypoints = [];
    private int CurrentObjectiveNavigationProgress;
    //private List<Waypoint> CurrentConnections = [];
    private bool Paused;
    private const float Tolerance = 0.25f;
    private const float MaxDestinationError = 10;
    private readonly ICallGateSubscriber<Vector3, Vector3, bool, Task<List<Vector3>>?> _pathfind;
    private readonly ICallGateSubscriber<Vector3, Vector3, bool, float, Task<List<Vector3>>?>? _pathfindWithTolerance;
    private readonly ICallGateSubscriber<bool> _meshIsReady;
    private readonly ICallGateSubscriber<uint, Vector2, Vector2, object>? _groundChanged;
    private int _groundVersion; // incremented whenever mesh changes, eg when temporary wall disappears
    private int _pathGroundVersion; // version at the time of last pathfind request
    private QuestObjective? _pathObjective; // objective that last pathfind request was made for
    private bool _pathIncomplete; // last path doesn't reach its destination, retry when mesh changes
    private bool _combatFlag;
    private bool _playerLoaded;

    // and these are from QBW
    private readonly List<WPos> _debugWaymarks = [];

    private static void Log(string msg) => Service.Log($"[QBD] {msg}");

    protected QuestBattle(WorldState ws) : base(ws)
    {
#pragma warning disable CA2214 // TODO: this is kinda working rn, but still not good...
        Objectives = DefineObjectives(ws);
#pragma warning restore CA2214

        _subscriptions = new(
            ws.Actors.EventStateChanged.Subscribe(act => CurrentObjective?.OnActorEventStateChanged?.Invoke(act)),
            ws.Actors.CastEvent.Subscribe((a, b) => CurrentObjective?.OnEventCast?.Invoke(a, b)),
            ws.Actors.StatusLose.Subscribe((act, ix) => CurrentObjective?.OnStatusLose?.Invoke(act, act.Statuses[ix])),
            ws.Actors.StatusGain.Subscribe((act, ix) => CurrentObjective?.OnStatusGain?.Invoke(act, act.Statuses[ix])),
            ws.Actors.ModelStateChanged.Subscribe(act => CurrentObjective?.OnModelStateChanged?.Invoke(act)),
            ws.Actors.Added.Subscribe(act => CurrentObjective?.OnActorCreated?.Invoke(act)),
            ws.Actors.Removed.Subscribe(act => CurrentObjective?.OnActorDestroyed?.Invoke(act)),
            ws.Actors.InCombatChanged.Subscribe(act => CurrentObjective?.OnActorCombatChanged?.Invoke(act)),
            ws.Actors.IsDeadChanged.Subscribe(act =>
            {
                if (act.IsDead)
                    CurrentObjective?.OnActorKilled?.Invoke(act);
            }),
            ws.Actors.TimelineStateChanged.Subscribe((act, p1, p2) => CurrentObjective?.OnEventObjectAnimation?.Invoke(act, p1, p2)),
            ws.DirectorUpdate.Subscribe(op => CurrentObjective?.OnDirectorUpdate?.Invoke(op)),
            ws.MapEffect.Subscribe(op => CurrentObjective?.OnMapEffect?.Invoke(op)),
            ws.Actors.IsTargetableChanged.Subscribe(act => CurrentObjective?.OnActorTargetableChanged?.Invoke(act)),
            ws.Client.DutyActionsChanged.Subscribe(op => CurrentObjective?.OnDutyActionsChange?.Invoke(op))
        );

        // TODO: get rid of stuff below, this is bad...
        Service.Condition?.ConditionChange += OnConditionChange;

        //_subscriptions = new(
        //    ObjectiveChanged.Subscribe(OnObjectiveChanged),
        //    ObjectiveCleared.Subscribe(OnObjectiveCleared)
        //);

        if (Service.IsMock)
        {
            _pathfind = new PathfindNoop();
            _meshIsReady = new PathReadyNoop();
        }
        else
        {
            _pathfind = Service.PluginInterface.GetIpcSubscriber<Vector3, Vector3, bool, Task<List<Vector3>>?>("vnavmesh.Nav.Pathfind");
            _pathfindWithTolerance = Service.PluginInterface.GetIpcSubscriber<Vector3, Vector3, bool, float, Task<List<Vector3>>?>("vnavmesh.Nav.PathfindWithTolerance");
            _meshIsReady = Service.PluginInterface.GetIpcSubscriber<bool>("vnavmesh.Nav.IsReady");
            _groundChanged = Service.PluginInterface.GetIpcSubscriber<uint, Vector2, Vector2, object>("MappingTheRealm.GroundChanged");
            _groundChanged.Subscribe(OnGroundChanged);
        }
    }

    protected override void Dispose(bool disposing)
    {
        _subscriptions.Dispose();
        _groundChanged?.Unsubscribe(OnGroundChanged);

        // TODO: get rid of stuff below, this is bad...
        Service.Condition?.ConditionChange -= OnConditionChange;

        base.Dispose(disposing);
    }

    public override void Update()
    {
        if (!_config.EnableQuestBattles)
            return;

        if (!_playerLoaded)
        {
            var player = World.Party.Player();
            if (player != null)
            {
                _playerLoaded = true;
                if (CurrentObjective != null)
                    TryPathfind(player.PosRot.XYZ(), CurrentObjective.Connections);
            }
        }

        if (PathfindTask is { IsCompleted: true } task)
        {
            PathfindTask = null;
            if (task.IsCompletedSuccessfully)
            {
                (CurrentWaypoints, _pathIncomplete) = task.Result;
            }
            else
            {
                Log($"pathfind failed: {task.Exception?.InnerException?.Message ?? "cancelled"}");
                _pathIncomplete = true;
            }
        }
    }

    public override void CalculateAIHints(int playerSlot, Actor player, AIHints hints)
    {
        if (!_config.EnableQuestBattles)
            return;

        var restartPathfind = false;

        // update combat flag (TODO: the name is not great...)
        var flag = HaveTarget(player, hints);
        if (flag != _combatFlag)
        {
            _combatFlag = flag;
            if (flag)
            {
                if (CurrentObjective is QuestObjective obj && obj.NavigationStrategy is NavigationStrategy.Stop or NavigationStrategy.Pause)
                {
                    CurrentWaypoints.Clear();
                    _pathIncomplete = false;
                }
            }
            else
            {
                if (CurrentObjective is QuestObjective obj && obj.NavigationStrategy == NavigationStrategy.Pause)
                {
                    Log($"player exited combat, retrying pathfind");
                    restartPathfind = true;
                }
            }
        }

        var curObjective = CurrentObjective;
        if (curObjective != null)
        {
            curObjective.Update?.Invoke();
            if (curObjective.Completed)
            {
                CurrentObjectiveIndex++;
                restartPathfind |= OnObjectiveChanged();
            }
        }

        curObjective = CurrentObjective;
        if (curObjective != null)
        {
            curObjective.AddAIHints?.Invoke(player, hints);

            var retryIncomplete = !restartPathfind && ShouldRetryIncompletePath(curObjective);
            if (retryIncomplete)
                Log($"mesh changed, retrying incomplete path");

            if (restartPathfind || retryIncomplete)
            {
                TryPathfind(player.PosRot.XYZ(), curObjective.Connections[CurrentObjectiveNavigationProgress..]);
            }

            if (!Paused && !World.Party.Members[playerSlot].InCutscene)
            {
                MoveNext(player, curObjective, hints);
            }
        }

        AddQuestAIHints(player, hints);
    }

    public override WindowDescription? GetWindowDescription() => _config.EnableQuestBattles ? new("VBM Quest Battle", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize) : null;

    public override void DrawWindow(RotationModuleManager rmm)
    {
        Overlays.DrawPseudoTitlebar("VBM Solo Duties", typeof(ZoneModuleConfig), 61805, "Disable solo duty runner", () =>
        {
            _config.EnableQuestBattles = false;
            _config.Modified.Fire();
        });

        DrawObjectives();

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        if (!Service.IsDev)
        {
            ImGui.Button("Stuck?");
            return;
        }

        ImGui.TextUnformatted($"Zone: {World.CurrentZone} / CFC: {World.CurrentCFCID}");
        ImGui.SameLine();
        DrawGenerateModule();
        if (World.Party.Player() is Actor player)
        {
            ImGui.TextUnformatted($"Position: {Utils.Vec3String(player.PosRot.XYZ())}");
            ImGui.SameLine();
            if (ImGui.Button("Copy vec"))
            {
                var x = player.PosRot.X;
                var y = player.PosRot.Y;
                var z = player.PosRot.Z;
                ImGui.SetClipboardText($"new Vector3({x:F2}f, {y:F2}f, {z:F2}f)");
            }
            ImGui.SameLine();
            if (ImGui.Button("Copy moveto"))
            {
                var x = player.PosRot.X;
                var y = player.PosRot.Y;
                var z = player.PosRot.Z;
                ImGui.SetClipboardText($"/vnav moveto {x:F2} {y:F2} {z:F2}");
            }
            if (World.Actors.Find(player.TargetID) is Actor tar)
            {
                ImGui.TextUnformatted($"Target: {tar.Name} ({tar.Type}; {tar.OID:X}) (hb={tar.HitboxRadius})");
                ImGui.TextUnformatted($"Distance: {player.DistanceToHitbox(tar)}");
                ImGui.TextUnformatted($"Angle: {player.AngleTo(tar)}");
            }

            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();

            if (ImGui.Button("Record position"))
                _debugWaymarks.Add(player.Position);

            if (ImGui.Button("Copy all"))
                ImGui.SetClipboardText(string.Join(", ", _debugWaymarks.Select(w => $"new({w.X:F2}f, {w.Z:F2}f)")));

            foreach (var w in _debugWaymarks)
                ImGui.TextUnformatted($"{w}");
        }
    }

    public virtual List<QuestObjective> DefineObjectives(WorldState ws) => [];
    public virtual void AddQuestAIHints(Actor player, AIHints hints) { }

    private Task<List<Vector3>>? Pathfind(Vector3 source, Vector3 target) => _pathfind.InvokeFunc(source, target, false);
    private bool MeshIsReady() => _meshIsReady.InvokeFunc();

    public static bool HaveTarget(Actor player, AIHints hints) => player.InCombat || hints.PriorityTargets.Any(x => hints.PathfindMapBounds.Contains(x.Actor.Position - hints.PathfindMapCenter));

    // note: this can be called from any thread
    private void OnGroundChanged(uint territory, Vector2 min, Vector2 max)
    {
        if (territory == World.CurrentZone)
            Interlocked.Increment(ref _groundVersion);
    }

    // comparing versions also handles mesh changing while request was still in progress
    private bool ShouldRetryIncompletePath(QuestObjective objective) => _pathIncomplete
        && PathfindTask == null
        && _pathObjective == objective
        && _pathGroundVersion != Volatile.Read(ref _groundVersion)
        && (!_combatFlag || objective.NavigationStrategy == NavigationStrategy.Continue);

    // returns true if we want to restart pathfinding
    private bool OnObjectiveChanged()
    {
        var obj = CurrentObjective;
        CurrentObjectiveNavigationProgress = 0;
        Log($"next objective: {obj}");
        CurrentWaypoints.Clear();
        _pathIncomplete = false;
        return obj != null && (!_combatFlag || obj.NavigationStrategy == NavigationStrategy.Continue);
    }

    private void TryPathfind(Vector3 start, List<Waypoint> connections)
    {
        //CurrentConnections = connections;

        if (connections.Count == 0)
            return;

        if (Service.PluginInterface == null)
        {
            Service.Log($"[QBD] UIDev detected, returning player's current position for waypoint");
            CurrentWaypoints = [new(start, true)];
            return;
        }

        _pathObjective = CurrentObjective;
        _pathGroundVersion = Volatile.Read(ref _groundVersion);
        PathfindTask = Task.Run(() => TryPathfind([new Waypoint(start), .. connections]));
    }

    private async Task<NavigationPath> TryPathfind(IEnumerable<Waypoint> connectionPoints)
    {
        while (!MeshIsReady())
        {
            Log($"navmesh is not ready - waiting");
            await Task.Delay(500).ConfigureAwait(true);
        }
        var points = connectionPoints.Take(3).ToList();
        if (points.Count < 2)
        {
            Log($"pathfind called with too few points (need 2, got {string.Join(", ", points)})");
            return new([], false);
        }
        var start = points[0];
        var end = points[1];

        List<NavigationWaypoint> thesePoints;

        if (end.Pathfind)
        {
            var task = Pathfind(start.Position, end.Position);
            if (task == null)
            {
                Log($"Pathfinder didn't accept request from {Utils.Vec3String(start.Position)} to {Utils.Vec3String(end.Position)}");
                return new([], true);
            }

            var ptVecs = await task.ConfigureAwait(true);
            if (ptVecs.Count == 0)
            {
                Log($"No path from {Utils.Vec3String(start.Position)} to {Utils.Vec3String(end.Position)}");
                // some temporary walls only disappear when player approaches them, so get as close as possible and wait for the mesh to change
                var partial = await PathfindClosest(start.Position, end.Position).ConfigureAwait(true);
                if (partial.Count > 0)
                    Log($"moving to closest reachable point {Utils.Vec3String(partial[^1])}, {(partial[^1] - end.Position).Length():f1}y away from destination: {string.Join(", ", partial.Select(Utils.Vec3String))}");
                return new([.. partial.Select(p => new NavigationWaypoint(p, false))], true);
            }
            // vnavmesh returns destination point twice for whatever reason, MappingTheRealm doesn't
            if (ptVecs.Count > 1 && ptVecs[^1] == ptVecs[^2])
                ptVecs.RemoveAt(ptVecs.Count - 1);

            Log(string.Join(", ", ptVecs.Select(Utils.Vec3String)));

            // if destination is unreachable (eg it's behind a temporary wall), path leads to the closest point that isn't
            var distanceToDestination = (ptVecs[^1] - end.Position).Length();
            // go there and wait for the mesh to change; this doesn't count as reaching the destination, and there's no point in looking for a path past it yet
            if (distanceToDestination > MaxDestinationError)
            {
                Log($"Path to {Utils.Vec3String(end.Position)} ends {distanceToDestination:f1}y away, at {Utils.Vec3String(ptVecs[^1])}");
                return new([.. ptVecs.Select(p => new NavigationWaypoint(p, false))], true);
            }

            thesePoints = [.. ptVecs.Take(ptVecs.Count - 1).Select(p => new NavigationWaypoint(p, false))];
            thesePoints.Add(new NavigationWaypoint(ptVecs.Last(), true));
        }
        else
        {
            thesePoints = [new(start.Position, false), new(end.Position, true)];
        }

        if (points.Count > 2)
        {
            var (nextPoints, incomplete) = await TryPathfind(connectionPoints.Skip(1)).ConfigureAwait(true);
            thesePoints.AddRange(nextPoints);
            return new(thesePoints, incomplete);
        }
        return new(thesePoints, false);
    }

    // find path to the reachable point that is closest to the target; returns empty list if there is none
    private async Task<List<Vector3>> PathfindClosest(Vector3 source, Vector3 target)
    {
        if (_pathfindWithTolerance is not { HasFunction: true } pathfind)
            return [];

        // pathfinder only tells us whether anything within given range of the target is reachable, so do a binary search
        // source is always reachable from itself, add some extra in case it's slightly off mesh
        List<Vector3> best = [];
        var min = 0f;
        var max = (target - source).Length() + 5;
        var range = max;
        do
        {
            var task = pathfind.InvokeFunc(source, target, false, range);
            var path = task != null ? await task.ConfigureAwait(true) : [];
            if (path.Count > 0)
            {
                best = path;
                max = range;
            }
            else if (best.Count == 0)
            {
                return [];
            }
            else
            {
                min = range;
            }
            range = (min + max) * 0.5f;
        }
        while (max - min > 1);

        // MappingTheRealm always adds target to the end of the path, even though last segment is not walkable
        while (best.Count > 0 && best[^1] == target)
            best.RemoveAt(best.Count - 1);
        return best;
    }

    private void MoveNext(Actor player, QuestObjective objective, AIHints hints)
    {
        if (CurrentWaypoints.Count == 0)
            return;

        if (_config.ShowWaypoints)
            DrawWaypoints(player.PosRot.XYZ());

        var nextwp = CurrentWaypoints[0];
        var playerPos = player.PosRot.XYZ();
        var direction = nextwp.Position - playerPos;
        if (direction.XZ().Length() < Tolerance)
        {
            if (nextwp.SpecifiedInPath)
                CurrentObjectiveNavigationProgress++;

            CurrentWaypoints.RemoveAt(0);
            if (CurrentWaypoints.Count == 0 && !_pathIncomplete)
                objective.OnNavigationComplete?.Invoke();
            MoveNext(player, objective, hints);
        }
        else
        {
            Dash(player, direction, hints);
            hints.ForcedMovement = direction;
            hints.WantJump |= Pathfinding.JumpEdge.NeedJump(hints.JumpEdges, player.Position, new(direction.XZ()));
        }
    }

    private void Dash(Actor player, Vector3 direction, AIHints hints)
    {
        if (!_config.UseDash || player.MountId > 0 || StatusRestrictions.IsLocked(player) || StatusRestrictions.IsTransformed(player))
            return;

        var moveDistance = direction.Length();
        var moveAngle = Angle.FromDirection(new WDir(direction.XZ()));

        ActionID dashAction = default;
        var dashDistance = float.MaxValue;

        switch (player.Class)
        {
            case Class.PCT:
                dashAction = ActionID.MakeSpell(PCT.AID.Smudge);
                dashDistance = 15;
                break;
            case Class.DRG:
                dashAction = ActionID.MakeSpell(DRG.AID.ElusiveJump);
                dashDistance = 15;
                moveAngle = Angle.FromDirection(-moveAngle.ToDirection());
                break;
            case Class.WHM:
                dashAction = ActionID.MakeSpell(WHM.AID.AetherialShift);
                dashDistance = 15;
                break;
            case Class.RPR:
                dashAction = ActionID.MakeSpell(RPR.AID.HellsIngress);
                dashDistance = 15;
                break;
            case Class.DNC:
                dashAction = ActionID.MakeSpell(DNC.AID.EnAvant);
                dashDistance = 10;
                break;
            case Class.NIN:
                if (player.FindStatus(NIN.SID.Hidden) != null)
                    return;

                if (moveDistance > 20)
                {
                    var destination = direction / (moveDistance / 20);
                    hints.ActionsToExecute.Push(ActionID.MakeSpell(NIN.AID.Shukuchi), null, ActionQueue.Priority.Low, targetPos: player.PosRot.XYZ() + destination);
                }
                return;
        }

        if (moveDistance > dashDistance)
            hints.ActionsToExecute.Push(dashAction, null, ActionQueue.Priority.Low, facingAngle: moveAngle);
    }

    public void OnConditionChange(ConditionFlag flag, bool value) => CurrentObjective?.OnConditionChange?.Invoke(flag, value); // TODO: this should be redesigned

    private void DrawWaypoints(Vector3 playerPos)
    {
        var start = playerPos;
        var current = true;
        foreach (var wp in CurrentWaypoints)
        {
            Service.Camera.AddLine(start, wp.Position, current ? ArenaColor.Safe : ArenaColor.Danger, occluded: false);
            current = false;
            start = wp.Position;
        }
    }

    private void DrawObjectives()
    {
        if (Service.IsDev)
        {
            if (ImGui.Button(Paused ? "Resume" : "Pause"))
                Paused ^= true;
            ImGui.SameLine();
            if (ImGui.Button("Skip step"))
                CurrentObjectiveIndex++;
            ImGui.SameLine();
            if (ImGui.Button("Restart"))
                CurrentObjectiveIndex = 0;

            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();
        }

        for (var i = CurrentObjectiveIndex; i < Objectives.Count; i++)
        {
            var n = Objectives[i];
            var highlight = i == CurrentObjectiveIndex;
            using var c = ImRaii.PushColor(ImGuiCol.Text, highlight ? ImGuiColors.DalamudWhite : ImGuiColors.DalamudGrey);
            ImGui.TextUnformatted($"Step {i + 1}: {n.DisplayName}");
            if (highlight)
            {
                foreach (var vec in CurrentWaypoints)
                {
                    if (vec.SpecifiedInPath)
                    {
                        UIMisc.IconText(FontAwesomeIcon.Star);
                        ImGui.SameLine();
                    }
                    ImGui.TextUnformatted(Utils.Vec3String(vec.Position));
                }
            }
        }
    }

    private void DrawGenerateModule()
    {
        if (World.CurrentCFCID == 0)
            return;

        if (ImGui.Button("Generate module stub"))
        {
            var cfc = Service.LuminaRow<Lumina.Excel.Sheets.ContentFinderCondition>(World.CurrentCFCID);
            if (cfc == null)
                return;

            string name;
            if (cfc.Value.ContentLinkType == 5)
            {
                var qb = Service.LuminaRow<Lumina.Excel.Sheets.QuestBattle>(cfc.Value.Content.RowId)!;
                var quest = Service.LuminaRow<Lumina.Excel.Sheets.Quest>(qb.Value.Quest.RowId)!;
                name = quest.Value.Name.ToString();
            }
            else
            {
                name = cfc.Value.Name.ToString();
            }

            var expansion = cfc.Value.ClassJobLevelSync switch
            {
                > 0 and <= 50 => "ARealmReborn",
                > 50 and <= 60 => "Heavensward",
                > 60 and <= 70 => "Stormblood",
                > 70 and <= 80 => "Shadowbringers",
                > 80 and <= 90 => "Endwalker",
                > 90 and <= 100 => "Dawntrail",
                _ => "Unknown"
            };

            var questname = Utils.StringToIdentifier(name);

            var module = $"namespace BossMod.QuestBattle.{expansion};\n" +
                        $"\n" +
                        $"[ZoneModuleInfo( {World.CurrentCFCID})]\n" +
                        $"internal class {questname}(WorldState ws) : QuestBattle(ws)\n" +
                        "{\n" +
                        "   public override List<QuestObjective> DefineObjectives(WorldState ws) => [\n" +
                        "       new QuestObjective(ws)\n" +
                        "   ];\n" +
                        "}\n";

            ImGui.SetClipboardText(module);
        }
    }
}
