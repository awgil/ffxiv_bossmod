using System.Diagnostics;

namespace BossMod;

// information relevant for AI decision making process for a specific player
public sealed class AIHints
{
    private static readonly AIHintsConfig _config = Service.Config.Get<AIHintsConfig>();

    public class Enemy
    {
        public const int PriorityPointless = -1; // attacking enemy won't improve your parse, but will give gauge and advance combo (e.g. boss locked to 1 HP, useless add in raid, etc)
        public const int PriorityInvincible = -2; // attacking enemy will have no effect at all besides breaking your combo, but hitting it with AOEs is fine
        public const int PriorityUndesirable = -3; // enemy can be attacked if targeted manually by a player, but should be considered forbidden for AOE actions (i.e. mobs that are not in combat, or are in combat with someone else's party)
        public const int PriorityForbidden = -4; // attacking this enemy will probably lead to a wipe; autoattacks and actions that target it will be forcibly prevented (if custom queueing is enabled)

        public Actor Actor;
        private int _priority;
        public readonly List<(int Value, string Reason)> PrioHistory;
        public int Priority
        {
            get => _priority;
            set
            {
                // we should never change priority if it has been set to pointless, since that means the target is dying and further actions targeting it are a waste
                if (_priority != PriorityPointless)
                {
                    _priority = value;

                    if (_config.PriorityTracing)
                        PrioHistory.Add((_priority, string.Join("", new StackTrace(1, true).GetFrames().Select(f => f.ToString()))));
                }
            }
        }
        //public float TimeToKill;
        public float AttackStrength = 0.05f; // target's predicted HP percent is decreased by this amount (0.05 by default)
        public bool CanMove = true;
        public WPos? DesiredPosition; // tank AI will try to move enemy to this position
        public Angle? DesiredRotation; // tank AI will try to rotate enemy to this angle
        public float TankDistance = 2; // enemy will start moving if distance between hitboxes is bigger than this
        public bool ShouldBeTanked; // tank AI will try to tank this enemy
        public bool PreferProvoking; // tank AI will provoke enemy if not targeted
        public bool PreferShirking; // TODO: better name
        public bool ForbidDOTs; // if true, dots on target are forbidden
        public bool ShouldBeInterrupted; // if set and enemy is casting interruptible spell, some ranged/tank will try to interrupt
        public bool ShouldBeStunned; // if set, AI will stun if possible
        public bool ShouldBeDispelled; // if set, AI will try to cast a dispel action; only relevant for foray content
        public bool StayAtLongRange; // if set, players with ranged attacks don't bother coming closer than max range (TODO: reconsider)
        public bool Spikes; // if set, autoattacks will be prevented

        public Enemy(Actor actor, int priority, bool shouldBeTanked, string prioReason)
        {
            Actor = actor;
            _priority = priority;
            PrioHistory = [];
            if (Service.Config.Get<AIHintsConfig>().PriorityTracing)
                PrioHistory.Add((priority, $"{prioReason} at {new StackFrame(1, true)}"));
            ShouldBeTanked = shouldBeTanked;
        }

        public bool ShouldBeTargeted;

        // easier to read
        public bool AllowDOTs { get => !ForbidDOTs; set => ForbidDOTs = !value; }

        public void ForcePriority(int priority)
        {
            _priority = priority;
        }
    }

    [Flags]
    public enum SpecialMode
    {
        Normal = 0,
        NoMovement = 1 << 0, // e.g. chains of condemnation
        NoActions = 1 << 1, // e.g. causality (ramuh)
        MustMove = 1 << 2, // e.g. deep freeze
        Misdirection = 1 << 3,

        Freezing = MustMove,
        Pyretic = NoMovement | NoActions // e.g. pyretic, acceleration bomb
    }

    public enum PredictedDamageType
    {
        None,
        Tankbuster, // cast is expected to do a decent amount of damage, tank AI should use mitigation
        Raidwide, // cast is expected to hit everyone and deal minor damage; also used for spread components
        Shared, // cast is expected to hit multiple players; modules might have special behavior when intentionally taking this damage solo
    }

    public enum FateSync
    {
        None, // do nothing
        Enable, // level sync to fate
        Disable // unsync from fate
    }

    // multi-hit: one entry for the next hit; Hits includes that hit, LastHit is the sequence end
    public record struct DamagePrediction(BitMask Players, DateTime Activation, PredictedDamageType Type = PredictedDamageType.None, int Hits = 1, DateTime LastHit = default)
    {
        public readonly BitMask Players = Players;
    }

    public static readonly ArenaBounds DefaultBounds = new ArenaBoundsSquare(30);

    // information needed to build base pathfinding map (onto which forbidden/goal zones are later rasterized), if needed (lazy, since it's somewhat expensive and not always needed)
    public WPos PathfindMapCenter;
    public ArenaBounds PathfindMapBounds = DefaultBounds;
    public Bitmap.Region PathfindMapObstacles;
    private float PathfindMapResolution;
    private WDir PathfindMapOrientation;

    // list of potential targets
    public readonly Enemy?[] Enemies = new Enemy?[100];
    public Enemy? FindEnemy(Actor? actor) => Enemies.BoundSafeAt(actor?.CharacterSpawnIndex ?? -1);

    // enemies in priority order
    public List<Enemy> PotentialTargets = [];
    public int HighestPotentialTargetPriority;

    // forced target
    // this should be set only if either explicitly planned by user or by ai, otherwise it will be annoying to user
    public Actor? ForcedTarget;
    public Actor? ForcedFocusTarget;
    public bool WantClearTarget;
    public bool WantClearFocusTarget;
    public bool WantDisableAutos;

    // low-level forced movement - if set, character will move in specified direction (ignoring casts, uptime, forbidden zones, etc), or stay in place if set to default
    public Vector3? ForcedMovement;

    // which direction should we point during the Spinning status in Alzadaal's Legacy? (yes, this is a bespoke movement gimmick for one dungeon boss)
    public Angle? SpinDirection;

    // indicates to AI mode that it should try to interact with some object
    public Actor? InteractWithTarget;

    // positioning: list of shapes that are either forbidden to stand in now or will be in near future
    // AI will try to move in such a way to avoid standing in any forbidden zone after its activation or outside of some restricted zone after its activation, even at the cost of uptime
    // zone might be tagged with an arbitrary non-unique id for convenience. for generic solver zones, tag = caster's instanceid
    public List<(Sdf shape, DateTime activation, ulong tag)> ForbiddenZones = [];

    // positioning: list of goal functions
    // AI will try to move to reach non-forbidden point with highest goal value (sum of values returned by all functions)
    // guideline: rotation modules should return 1 if it would use single-target action from that spot, 2 if it is also a positional, 3 if it would use aoe that would hit minimal viable number of targets, +1 for each extra target
    // other parts of the code can return small (e.g. 0.01) values to slightly (de)prioritize some positions, or large (e.g. 1000) values to effectively soft-override target position (but still utilize pathfinding)
    public GoalList GoalZones = [];

    // optional (replay viewer): who added each forbidden/goal zone, kept parallel to the lists while non-null
    public List<string>? ForbiddenZoneSources;
    public List<string>? GoalZoneSources;

    // labels every zone added since the previous call
    public void TagZoneSources(string source)
    {
        // a component removing zones would shift the labels; trim so they at least never overrun the list
        if (ForbiddenZoneSources is { } forbidden)
        {
            if (forbidden.Count > ForbiddenZones.Count)
                forbidden.RemoveRange(ForbiddenZones.Count, forbidden.Count - ForbiddenZones.Count);
            while (forbidden.Count < ForbiddenZones.Count)
                forbidden.Add(source);
        }
        if (GoalZoneSources is { } goals)
        {
            if (goals.Count > GoalZones.Count)
                goals.RemoveRange(GoalZones.Count, goals.Count - GoalZones.Count);
            while (goals.Count < GoalZones.Count)
                goals.Add(source);
        }
    }

    public class GoalList : List<(GoalFn, string[])>
    {
        public void AddSimple(PointTest fun, float value) => AddSimple(fun.Call, value);
        public void AddSimple(Func<WVec, VBool> fun, float value) => Add(p => fun(p).WithValue(VV.Create(value)));
        public void Add(Func<WVec, VFloat> f) => Add(new GoalFn(f));
#if DEBUG
        public void Add(GoalFn f) => Add((f, new StackTrace(1, true).GetFrames().Take(10).Select(f => f.ToString()).ToArray()));
#else
        public void Add(GoalFn f) => Add((f, []));
#endif
    }

    public class TempObstaclesList : List<Sdf>
    {
        public void Add(DistFn c) => Add(Sdf.Continuous(c));
    }

    // AI will treat the pixels inside these shapes as unreachable and not try to pathfind through them (unlike imminent forbidden zones)
    public TempObstaclesList TemporaryObstacles = [];
    // teleporters for pathfind
    public List<(WPos from, float fromRadius, WPos to)> Portals = [];

    // only used for "dash safety" functionality, not read by pathfinder
    public List<(WPos Center, float Radius)> Voidzones = [];

    // positioning: next positional hint (TODO: reconsider, maybe it should be a list prioritized by in-gcds, and imminent should be in-gcds instead? or maybe it should be property of an enemy? do we need correct?)
    public (Actor? Target, Positional Pos, bool Imminent, bool Correct) RecommendedPositional;

    // orientation restrictions (e.g. for gaze attacks): a list of forbidden orientation ranges, now or in near future
    // AI will rotate to face allowed orientation at last possible moment, potentially losing uptime
    public List<(Angle center, Angle halfWidth, DateTime activation)> ForbiddenDirections = [];

    // closest special movement/targeting/action mode, if any
    public (SpecialMode mode, DateTime activation) ImminentSpecialMode;

    // for misdirection: if forced movement is set, make real direction be within this angle
    public Angle MisdirectionThreshold;

    // predicted incoming damage (raidwides, tankbusters, etc.)
    // AI will attempt to shield & mitigate
    public List<DamagePrediction> PredictedDamage = [];

    // for each party member, expiration times of special debuffs that are of interest to healers, sorted in activation order (NoHealing is reversed since we care about the longest one)
    public record struct SpecialDebuff(
        DateTime Cleanse,
        DateTime Doom,
        DateTime NoHealing
    )
    {
        public static SpecialDebuff Empty() => new(Cleanse: DateTime.MaxValue, Doom: DateTime.MaxValue, NoHealing: DateTime.MinValue);

        public void Merge(SpecialDebuff other)
        {
            if (other.Cleanse < Cleanse)
                Cleanse = other.Cleanse;
            if (other.Doom < Doom)
                Doom = other.Doom;
            if (other.NoHealing > NoHealing)
                NoHealing = other.NoHealing;
        }
    }

    public SpecialDebuff[] Debuffs = Utils.GenArray(PartyState.MaxAllies, SpecialDebuff.Empty);

    // maximal time we can spend casting before we need to move
    // this is used by the action queue to skip casts that we won't be able to finish and execute lower-priority fallback actions instead
    public float MaxCastTime = float.MaxValue;

    // assuming the player needs to stand still to cast (which is true except in pvp)
    // it takes 0.2s to reach top speed (30m/s^2 acceleration, 6m/s speed), during which the player travels at half speed on average, which is equivalent to staying stationary for 0.1s and then moving at top speed
    public float EffectiveMaxCastTime => Math.Max(0, MaxCastTime - 0.1f);

    public bool WantCancelCast;

    // actions that we want to be executed, gathered from various sources (manual input, autorotation, planner, ai, modules, etc.)
    public ActionQueue ActionsToExecute = new();

    // buffs to be canceled asap
    public List<(uint statusId, ulong sourceId)> WantCancelStatus = [];

    // scripted party wipes in some encounters; in these cases we shouldn't run the disable-on-death logic
    public bool ScriptedDeath;

    // misc stuff to execute
    public bool WantJump;
    public bool WantDismount;
    public bool AllowDash;
    public FateSync WantFateSync;
    public bool ShouldLeaveDuty;

    // clear all stored data
    public void Clear()
    {
        PathfindMapCenter = default;
        PathfindMapBounds = DefaultBounds;
        PathfindMapObstacles = default;
        PathfindMapResolution = 0.5f;
        PathfindMapOrientation = new(0, 1);
        Array.Fill(Enemies, null);
        PotentialTargets.Clear();
        ForcedTarget = null;
        ForcedFocusTarget = null;
        ForcedMovement = null;
        SpinDirection = null;
        InteractWithTarget = null;
        ForbiddenZones.Clear();
        GoalZones.Clear();
        ForbiddenZoneSources?.Clear();
        GoalZoneSources?.Clear();
        Voidzones.Clear();
        TemporaryObstacles.Clear();
        Portals.Clear();
        RecommendedPositional = default;
        ForbiddenDirections.Clear();
        ImminentSpecialMode = default;
        MisdirectionThreshold = 15.Degrees();
        PredictedDamage.Clear();
        Array.Fill(Debuffs, SpecialDebuff.Empty());
        MaxCastTime = float.MaxValue;
        WantCancelCast = false;
        ActionsToExecute.Clear();
        WantCancelStatus.Clear();
        WantClearTarget = false;
        WantClearFocusTarget = false;
        WantDisableAutos = false;
        ScriptedDeath = false;
        WantJump = false;
        WantDismount = false;
        AllowDash = true;
        WantFateSync = FateSync.None;
        ShouldLeaveDuty = false;
    }

    public void PrioritizeTargetsByOID(uint oid, int priority = 0)
    {
        foreach (var h in PotentialTargets)
            if (h.Actor.OID == oid)
                h.Priority = Math.Max(priority, h.Priority);
    }
    public void PrioritizeTargetsByOID<OID>(OID oid, int priority = 0) where OID : Enum => PrioritizeTargetsByOID((uint)(object)oid, priority);

    public void PrioritizeTargetsByOID(uint[] oids, int priority = 0)
    {
        foreach (var h in PotentialTargets)
            if (oids.Contains(h.Actor.OID))
                h.Priority = Math.Max(priority, h.Priority);
    }

    public void PrioritizeAll()
    {
        foreach (var h in PotentialTargets)
            h.Priority = Math.Max(h.Priority, 0);
    }

    public void SetPriority(Actor? actor, int priority)
    {
        if (FindEnemy(actor) is { } enemy)
            enemy.Priority = priority;
    }

    public void InteractWithOID(WorldState ws, uint oid) => InteractWithTarget = ws.Actors.FirstOrDefault(a => a.OID == oid && a.IsTargetable);
    public void InteractWithOID<OID>(WorldState ws, OID oid) where OID : Enum => InteractWithOID(ws, (uint)(object)oid);

    public void AddForbiddenZone(Func<WVec, VFloat> containsFn, DateTime activation = new(), ulong source = 0) => ForbiddenZones.Add((Sdf.Continuous(containsFn), activation, source));
    public void AddForbiddenZone(DistFn containsFn, DateTime activation = new(), ulong source = 0) => ForbiddenZones.Add((Sdf.Continuous(containsFn), activation, source));
    public void AddForbiddenZone(Sdf sdf, DateTime activation = new(), ulong source = 0) => ForbiddenZones.Add((sdf, activation, source));
    public void AddForbiddenZone(AOEShape shape, WPos origin, Angle rot = new(), DateTime activation = new(), ulong source = 0) => ForbiddenZones.Add((shape.GetSdf(origin, rot), activation, source));

    public void AddDestinationForced(WPos destination, WPos starting, DateTime activation = new(), float tolerance = 0.1f) => ForbiddenZones.Add((Sdf.Continuous(ShapeDistance.PrecisePosition(destination, PathfindMapOrientation, PathfindMapResolution, starting, tolerance)), activation, 0));
    public void AddDestinationGoal(WPos destination, WPos starting, float gValue, float tolerance = 0.1f)
    {
        var sh = ShapeDistance.PrecisePosition(destination, PathfindMapOrientation, PathfindMapResolution, starting, tolerance);
        var gv = VV.Create(gValue);

        GoalZones.Add(p => VV.ConditionalSelect(sh.Call(p) >= VFloat.Zero, gv, VFloat.Zero));
    }

    public void AddPredictedDamage(BitMask players, DateTime activation, PredictedDamageType type = PredictedDamageType.Raidwide, int hits = 1, DateTime lastHit = default) => PredictedDamage.Add(new(players, activation, type, hits, lastHit));

    public void AddSpecialMode(SpecialMode mode, DateTime activation)
    {
        if (ImminentSpecialMode == default || ImminentSpecialMode.activation > activation)
            ImminentSpecialMode = (mode, activation);
    }

    public void AddForbiddenDirections(ArcList list, DateTime activation, Angle offset = default)
    {
        foreach (var (from, to) in list.Forbidden.Segments)
        {
            var center = (to + from) * 0.5f + offset.Rad;
            var width = (to - from) * 0.5f;
            ForbiddenDirections.Add((center.Radians().Normalized(), width.Radians(), activation));
        }
    }

    // normalize all entries after gathering data: sort by priority / activation timestamp
    // TODO: note that the name is misleading - it actually happens mid frame, before all actions are gathered (eg before autorotation runs), but further steps (eg ai) might consume previously gathered data
    public void Normalize()
    {
        PotentialTargets.SortByReverse(x => x.Priority);
        HighestPotentialTargetPriority = Math.Max(0, PotentialTargets.FirstOrDefault()?.Priority ?? 0);
        TagZoneSources("other (auto hints, zone module)");
        if (ForbiddenZoneSources is { } sources)
        {
            // sort zones and their sources together
            var order = Enumerable.Range(0, ForbiddenZones.Count).OrderBy(i => ForbiddenZones[i].activation).ToArray();
            var zones = order.Select(i => ForbiddenZones[i]).ToArray();
            var names = order.Select(i => sources[i]).ToArray();
            ForbiddenZones.Clear();
            ForbiddenZones.AddRange(zones);
            sources.Clear();
            sources.AddRange(names);
        }
        else
        {
            ForbiddenZones.SortBy(e => e.activation);
        }
        ForbiddenDirections.SortBy(e => e.activation);
        PredictedDamage.SortBy(e => e.Activation);
    }

    public void InitPathfindMap(Pathfinding.Map map)
    {
        PathfindMapResolution = map.Resolution;
        PathfindMapOrientation = map.Rotation.ToDirection();
        PathfindMapBounds.PathfindMap(map, PathfindMapCenter);

        Pathfinding.NavigationDecision.RasterizeRaw(map, [.. TemporaryObstacles.Select(o => (o, -1000f))], 0);

        foreach (var (from, radius, to) in Portals)
            map.AddPortal(from, radius, to);

        if (PathfindMapObstacles.Bitmap != null)
        {
            var offX = -PathfindMapObstacles.Rect.Left;
            var offY = -PathfindMapObstacles.Rect.Top;
            var r = PathfindMapObstacles.Rect.Clamped(PathfindMapObstacles.Bitmap.FullRect).Clamped(new(0, 0, map.Width, map.Height), offX, offY);
            for (var y = r.Top; y < r.Bottom; ++y)
                for (var x = r.Left; x < r.Right; ++x)
                    if (PathfindMapObstacles.Bitmap[x, y])
                        map.PixelMaxG[(y + offY) * map.Width + x + offX] = -900;
        }
    }

    public T[] GenerateFromMap<T>(Func<WPos, int, T> init)
    {
        var map = new Pathfinding.Map();
        PathfindMapBounds.PathfindMap(map, PathfindMapCenter);
        var arr = new T[(map.Width + 1) * (map.Height + 1)];

        foreach (var (cell, _, _, p) in map.EnumerateGrid())
            arr[cell] = init(p, cell);

        return arr;
    }

    public BitArray BitsFromMap(Func<WPos, int, bool> init)
    {
        var map = new Pathfinding.Map();
        PathfindMapBounds.PathfindMap(map, PathfindMapCenter);
        var arr = new BitArray((map.Width + 1) * (map.Height + 1));

        foreach (var (cell, _, _, p) in map.EnumerateGrid())
            arr[cell] = init(p, cell);

        return arr;
    }

    public void SetDebuffs(int slot, SpecialDebuff d)
    {
        if (slot < 0 || slot >= Debuffs.Length)
            return;

        Debuffs[slot].Merge(d);
    }

    public void SetCleanseDeadline(int slot, DateTime deadline) => SetDebuffs(slot, SpecialDebuff.Empty() with { Cleanse = deadline });
    public void SetDoomDeadline(int slot, DateTime deadline) => SetDebuffs(slot, SpecialDebuff.Empty() with { Doom = deadline });
    public void SetNoHealDuration(int slot, DateTime deadline) => SetDebuffs(slot, SpecialDebuff.Empty() with { NoHealing = deadline });

    public SpecialDebuff DebuffsFor(int slot) => Debuffs.BoundSafeAt(slot, SpecialDebuff.Empty());

    public bool ShouldCleanse(int slot, out DateTime deadline) => (deadline = DebuffsFor(slot).Cleanse) < DateTime.MaxValue;
    public bool HasDoom(int slot, out DateTime deadline) => (deadline = DebuffsFor(slot).Doom) < DateTime.MaxValue;
    public bool HasNoHeal(int slot, out DateTime deadline) => (deadline = DebuffsFor(slot).NoHealing) > DateTime.MinValue;

    // query utilities
    public IEnumerable<Enemy> PotentialTargetsEnumerable => PotentialTargets;
    public IEnumerable<Enemy> PriorityTargets => PotentialTargets.TakeWhile(e => e.Priority == HighestPotentialTargetPriority);
    public IEnumerable<Enemy> ForbiddenTargets => PotentialTargetsEnumerable.Reverse().TakeWhile(e => e.Priority <= Enemy.PriorityUndesirable);

    // TODO: verify how source/target hitboxes are accounted for by various aoe shapes
    public int NumPriorityTargetsInAOE(Func<Enemy, bool> pred) => ForbiddenTargets.Any(pred) ? 0 : PriorityTargets.Count(pred);
    public int NumPriorityTargetsInAOECircle(WPos origin, float radius) => NumPriorityTargetsInAOE(a => TargetInAOECircle(a.Actor, origin, radius));
    public int NumPriorityTargetsInAOECone(WPos origin, float radius, WDir direction, Angle halfAngle) => NumPriorityTargetsInAOE(a => TargetInAOECone(a.Actor, origin, radius, direction, halfAngle));
    public int NumPriorityTargetsInAOERect(WPos origin, WDir direction, float lenFront, float halfWidth, float lenBack = 0) => NumPriorityTargetsInAOE(a => TargetInAOERect(a.Actor, origin, direction, lenFront, halfWidth, lenBack));
    public static bool TargetInAOECircle(Actor target, WPos origin, float radius) => target.Position.InCircle(origin, radius + target.HitboxRadius);
    public static bool TargetInAOECone(Actor target, WPos origin, float radius, WDir direction, Angle halfAngle) => Intersect.CircleCone(target.Position, target.HitboxRadius, origin, radius, direction, halfAngle);
    public static bool TargetInAOERect(Actor target, WPos origin, WDir direction, float lenFront, float halfWidth, float lenBack = 0)
    {
        var rectCenterOffset = (lenFront - lenBack) / 2;
        var rectCenter = origin + direction * rectCenterOffset;
        return Intersect.CircleRect(target.Position, target.HitboxRadius, rectCenter, direction, halfWidth, (lenFront + lenBack) / 2);
    }

    // goal zones
    public static GoalFn GoalSingleTarget(WPos target, float radius, float weight = 1)
    {
        var effrsq = radius * radius;
        return new(p => VV.ConditionalSelect((p - target).LengthSq() <= effrsq, VV.Create(weight), VFloat.Zero));
    }
    public GoalFn GoalSingleTarget(Actor target, Actor player, ActorState actorState, float range, float weight = 1)
    {
        var f = GoalSingleTarget(target.Position, range + target.HitboxRadius + 0.5f, weight);
        var g = FollowTarget(target, player, actorState, range);

        return new(p => f.Call(p) + g.Call(p));
    }

    public static GoalFn GoalSingleTarget(WPos target, Angle rotation, Positional positional, float radius, float cushion = 0)
    {
        if (positional == Positional.Any)
            return GoalSingleTarget(target, radius);

        var effRsq = radius * radius;
        var targetDir = rotation.ToDirection();
        var cushionThreshold = cushion * MathF.Sqrt(2);

        return new(p =>
        {
            var offset = p - target;
            var lsq = offset.LengthSq();
            var outOfRange = lsq > effRsq;

            var front = targetDir.Dot(offset);
            var side = targetDir.Dot(offset.OrthoL()).Abs();
            var inPositional = positional switch
            {
                Positional.Flank => side - front.Abs() > cushionThreshold,
                Positional.Rear => -front - side > cushionThreshold,
                Positional.Front => front - side > cushionThreshold,
                _ => VBool.Zero
            };

            return VV.ConditionalSelect(
                outOfRange,
                VFloat.Zero,
                VV.ConditionalSelect(inPositional, VV.Create(2f), VFloat.One)
            );
        });
    }
    public GoalFn GoalSingleTarget(Actor target, Positional positional, Actor player, ActorState actorState, float range = 3, float cushion = 0)
    {
        var f = GoalSingleTarget(target.Position, target.Rotation, positional, range + target.HitboxRadius + 0.5f, cushion);
        var g = FollowTarget(target, player, actorState, range);

        return new(p => f.Call(p) + g.Call(p));
    }

    GoalFn FollowTarget(Actor target, Actor player, ActorState actorState, float maxRange)
    {
        if (target.CastInfo == null && target.TargetID != player.InstanceID && FindEnemy(target) is { } e && actorState.Find(target.TargetID) is { } tt)
        {
            var tankDistance = e.Actor.HitboxRadius + e.TankDistance;
            var targetToTT = tt.Position - target.Position;
            if (targetToTT.LengthSq() > tankDistance * tankDistance)
            {
                var effRange = target.HitboxRadius + maxRange + 0.5f;
                var expectedPosition = target.Position + targetToTT.Normalized() * MathF.Min(effRange - 1, targetToTT.Length() - tankDistance);
                return GoalSingleTarget(expectedPosition, effRange, 0.1f);
            }
        }

        return new(_ => VFloat.Zero);
    }

    // simple goal zone that returns number of targets in aoes; note that performance is a concern for these functions, and perfection isn't required, so eg they ignore forbidden targets, etc
    public static GoalFn GoalAOECircle(IEnumerable<(WPos pos, float radius)> targets, float range)
    {
        var tt = targets.ToList();

        return new(p =>
        {
            var circles = ShapeDistance.CircleMulti(p, range);
            var counter = VFloat.Zero;

            foreach (var t in tt)
                counter += (circles.Call(new(t.pos)) < t.radius).WithValue(VFloat.One);

            return counter;
        });
    }

    public GoalFn GoalAOECircle(float radius) => GoalAOECircle(PriorityTargets.Select(e => (e.Actor.Position, e.Actor.HitboxRadius)), radius);

    public GoalFn GoalAOECone(Actor primaryTarget, float radius, Angle halfAngle)
    {
        List<(WPos pos, float radius)> targets = [.. PriorityTargets.Select(e => (e.Actor.Position, e.Actor.HitboxRadius))];

        var aimPoint = primaryTarget.Position;
        var effRange = radius + primaryTarget.HitboxRadius;
        var effRsq = effRange * effRange;

        return new(p =>
        {
            var toTarget = new WVec(aimPoint) - p;
            var lenSq = toTarget.LengthSq();
            var dir = toTarget / VV.SquareRoot(lenSq);

            var cones = ShapeDistance.ConeMulti(p, radius, dir, halfAngle);
            var counter = VFloat.Zero;

            foreach (var t in targets)
                counter += (cones.Call(new(t.pos)) < t.radius).WithValue(VFloat.One);

            return VV.ConditionalSelect(lenSq > effRsq, VFloat.Zero, counter);
        });
    }

    public GoalFn GoalAOERect(Actor primaryTarget, float lenFront, float halfWidth, float lenBack = 0)
    {
        List<(WPos pos, float radius)> targets = [.. PriorityTargets.Select(e => (e.Actor.Position, e.Actor.HitboxRadius))];
        var aimPoint = primaryTarget.Position;
        var effRange = lenFront + primaryTarget.HitboxRadius;
        var effRsq = effRange * effRange;

        return new(p =>
        {
            var toTarget = new WVec(aimPoint) - p;
            var lenSq = toTarget.LengthSq();
            var dir = toTarget / VV.SquareRoot(lenSq);

            var rects = ShapeDistance.RectMulti(p, dir, lenFront, lenBack, halfWidth);
            var counter = VFloat.Zero;

            foreach (var t in targets)
                counter += (rects.Call(new(t.pos)) < t.radius).WithValue(VFloat.One);

            return VV.ConditionalSelect(lenSq > effRsq, VFloat.Zero, counter);
        });
    }

    // combined goal zone: returns 'aoe' priority if targets hit are at or above minimum, otherwise returns 'single-target' priority
    public static GoalFn GoalCombined(GoalFn singleTarget, GoalFn aoe, int minAOETargets)
    {
        if (minAOETargets >= 50)
            return singleTarget; // assume aoe is never efficient, so don't bother
        return new(p =>
        {
            var aoeTargets = aoe.Call(p) - minAOETargets;

            return VV.ConditionalSelect(aoeTargets >= 0, aoeTargets + minAOETargets, singleTarget.Call(p));
        });
    }

    // goal zone that returns a value between 0 and weight depending on distance to point; useful for downtime movement targets
    public static GoalFn GoalProximity(WPos destination, float maxDistance, float maxWeight)
    {
        var invDist = 1.0f / maxDistance;
        return new(p =>
        {
            var dist = (p - destination).Length();
            var weight = 1 - VV.Clamp(dist * invDist, VFloat.Zero, VFloat.One);
            return weight * maxWeight;
        });
    }

    public GoalFn PullTargetToLocation(Actor target, WPos destination, Actor player, float gcd, float destRadius = 2, bool greed = true)
    {
        var enemy = FindEnemy(target);
        if (enemy == null)
            return new(_ => VFloat.Zero);

        var adjRange = enemy.TankDistance + target.HitboxRadius + player.HitboxRadius;
        var dirToGoal = destination - target.Position;
        var distToGoal = dirToGoal.Length() + adjRange;
        var leewaySq = destRadius * destRadius;

        // try to stay within pull range
        if (dirToGoal.LengthSq() <= leewaySq)
            return GoalSingleTarget(target.Position, adjRange, 0.1f);

        var distance = distToGoal;
        if (greed && gcd < 0.5f && player.TargetID == target.InstanceID)
        {
            var playerEffRange = player.Role is Role.Tank or Role.Melee ? 3 : 25;
            distToGoal = MathF.Min(distToGoal, target.HitboxRadius + player.HitboxRadius + playerEffRange) - 0.1f;
        }

        var sh = ShapeDistance.PrecisePosition(target.Position + dirToGoal.Normalized() * distToGoal, new(0, 1), PathfindMapBounds.MapResolution, player.Position, 0.1f);
        return new(p => VV.ConditionalSelect(sh.Call(p) >= VFloat.Zero, VV.Create(15f), VFloat.Zero));
    }
}
