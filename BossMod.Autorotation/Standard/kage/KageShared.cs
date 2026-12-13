using System.Reflection;
using System.Runtime.CompilerServices;

namespace BossMod.Autorotation.kage;

public static class TimeToKill
{
    private const float SampleInterval = 0.5f;
    private const float Window = 15;
    private const float MinObserved = 3;

    private sealed class Samples
    {
        public readonly Dictionary<ulong, Queue<(DateTime time, uint hp)>> ByActor = [];
        public DateTime LastUpdate;
    }

    // the replay viewer runs rotations on its own world; a single shared store let each world purge the other's actors
    private static readonly ConditionalWeakTable<WorldState, Samples> _worlds = [];
    private static Samples _current = new(); // Estimate reads the world rotations last passed to Update at the start of Execute

    public static void Update(WorldState ws, AIHints hints)
    {
        var s = _current = _worlds.GetValue(ws, _ => new());
        if ((ws.CurrentTime - s.LastUpdate).TotalSeconds < SampleInterval && ws.CurrentTime >= s.LastUpdate)
            return;
        s.LastUpdate = ws.CurrentTime;

        foreach (var e in hints.PotentialTargets)
        {
            if (!s.ByActor.TryGetValue(e.Actor.InstanceID, out var q))
                s.ByActor[e.Actor.InstanceID] = q = new();
            q.Enqueue((ws.CurrentTime, e.Actor.HPMP.CurHP));
            while (q.Count > 0 && (ws.CurrentTime - q.Peek().time).TotalSeconds > Window)
                q.Dequeue();
        }

        foreach (var id in s.ByActor.Keys.Where(id => ws.Actors.Find(id) is not { IsDead: false }).ToList())
            s.ByActor.Remove(id);
    }

    public static float? Estimate(Actor enemy)
    {
        if (!_current.ByActor.TryGetValue(enemy.InstanceID, out var q) || q.Count < 2)
            return null;
        var (t0, hp0) = q.Peek();
        foreach (var s in q)
        {
            if (s.hp < hp0)
                break;
            (t0, hp0) = s;
        }
        var dt = (float)(_current.LastUpdate - t0).TotalSeconds;
        if (dt < MinObserved)
            return null;
        var lost = (float)hp0 - enemy.HPMP.CurHP;
        return lost <= 0 ? float.MaxValue : enemy.HPMP.CurHP / (lost / dt);
    }

    public static bool WillLive(Actor enemy, float seconds)
        => enemy.IsStrikingDummy || (Estimate(enemy) is { } ttk ? ttk >= seconds : enemy.HPRatio > 0.05f);

    public static bool WorthDot(BossModule? module, Actor target, float seconds)
        => target.IsStrikingDummy || target == module?.PrimaryActor ? WillLive(target, seconds) : Estimate(target) >= seconds;

    public static bool IsBossTier(BossModule? module, AIHints hints, Actor target)
        => target.IsStrikingDummy || module?.PrimaryActor is { IsDeadOrDestroyed: false, IsTargetable: true } boss
            && (target == boss || target.HPMP.CurHP >= boss.HPMP.CurHP || (hints.FindEnemy(target)?.Priority ?? 0) > (hints.FindEnemy(boss)?.Priority ?? 0));

    public static bool BurstWorthIt(BossModule? module, AIHints hints, Actor target, float payoff)
    {
        if (module?.PrimaryActor is { IsDeadOrDestroyed: false, IsTargetable: true } && !IsBossTier(module, hints, target))
            return false;
        return WillLive(target, payoff);
    }
}

public static class RaidBuffs
{
    private const float OpenerBuffs = 7.8f;
    private const float OverdueGrace = 10;

    public static (float Left, float In) Estimate(BossModuleManager bossmods, WorldState world, Actor player, Actor? target, float combatTime, float uptime)
    {
        if (target?.IsStrikingDummy == true)
        {
            var cycle = combatTime - OpenerBuffs;
            if (cycle < 0)
                return (0, -cycle);
            cycle %= 120;
            return cycle < 20 ? (20 - cycle, 0) : (0, 120 - cycle);
        }

        var left = bossmods.RaidCooldowns.DamageBuffLeft(player, target);
        if (left > 0 && WaitForMoreBuffs(world, bossmods.RaidCooldowns) is var wait && wait > 0)
            return (0, wait);
        var cooldowns = bossmods.RaidCooldowns.DamageCooldowns;
        if (cooldowns.Count > 0)
        {
            if (left == 0 && cooldowns.Any(e => AvailableIn(world, e.AvailableAt) > CooldownLength - 2))
                return (0, BuffSpread);
            var next = cooldowns.Select(e => AvailableIn(world, e.AvailableAt)).Where(t => t > -OverdueGrace || uptime <= OverdueGrace).DefaultIfEmpty(float.MaxValue).Min();
            return (left, next == float.MaxValue && left > 0 ? 0 : MathF.Max(0, next));
        }
        if (combatTime > OpenerBuffs + OverdueGrace || !world.Party.WithoutSlot(includeDead: true, excludeAlliance: true, excludeNPCs: true).Any(p => p != player && HasPartyBuff(p)))
            return (left, float.MaxValue);
        return (left, MathF.Max(0, OpenerBuffs - combatTime));
    }

    private const float BuffSpread = 9;
    private const float BuffDuration = 20;
    private const float CooldownLength = 120;

    private static float AvailableIn(WorldState world, DateTime at) => (float)(at - world.CurrentTime).TotalSeconds;

    private static float WaitForMoreBuffs(WorldState world, RaidCooldowns cooldowns)
    {
        float? sinceFirst = null;
        List<float?> notPressed = [];
        foreach (var (slot, p) in world.Party.WithSlot(excludeAlliance: true))
        {
            if (slot >= PartyState.MaxPartySize || !HasPartyBuff(p))
                continue;
            float? availableIn = null;
            foreach (var e in cooldowns.DamageCooldowns.Where(e => e.Slot == slot))
                availableIn = MathF.Min(availableIn ?? float.MaxValue, AvailableIn(world, e.AvailableAt));
            if (availableIn > CooldownLength - BuffDuration)
                sinceFirst = MathF.Max(sinceFirst ?? 0, CooldownLength - availableIn.Value);
            else
                notPressed.Add(availableIn);
        }
        if (sinceFirst is not { } since || since >= BuffSpread)
            return 0;
        var waitLeft = BuffSpread - since;
        return notPressed.Any(t => t is not { } a || a > -OverdueGrace && a < waitLeft) ? waitLeft : 0;
    }

    private static bool HasPartyBuff(Actor p) => p.Class switch
    {
        Class.MNK => p.Level >= 70,
        Class.DRG => p.Level >= 52,
        Class.NIN => p.Level >= 45,
        Class.RPR => p.Level >= 72,
        Class.SMN => p.Level >= 66,
        Class.RDM => p.Level >= 58,
        Class.PCT => p.Level >= 70,
        Class.BRD => p.Level >= 50,
        Class.DNC => p.Level >= 70,
        Class.SCH => p.Level >= 66,
        Class.AST => p.Level >= 50,
        _ => false
    };
}

public abstract class KageShared<TStrategy>(RotationModuleManager manager, Actor player) : TypedRotationModule<TStrategy>(manager, player) where TStrategy : struct
{
    private float AnimLockDelay;
    private Targeting TargetMode;
    protected float DowntimeIn;
    protected float RaidBuffsLeft;
    protected float RaidBuffsIn;
    protected bool InBossFight;
    protected bool InMelee;
    protected bool AllowAoE;
    protected bool ForceST;
    protected ActionID NextGCDAction { get; private set; }
    protected ActorCastEvent? NewCast { get; private set; }
    private int NextGCDPriority;
    private DateTime LastDowntime;
    private DateTime CountdownLockout;
    private bool CountdownSeen;
    private DateTime LastCastSeen;
    private readonly Dictionary<uint, DateTime> LastUsed = [];

    // tracks set to "Do not use" (or an unlabelled Delay) never push their actions, whatever burst, opener or any other logic wants
    private static readonly (FieldInfo Field, PropertyInfo Raw, int[] Off, uint[] Actions)[] DoNotUseTracks = FindDoNotUseTracks();
    private readonly HashSet<uint> Disabled = [];

    protected virtual bool UsesSpellSpeed => false;
    protected float GCDLength => ActionSpeed.GCDRounded(UsesSpellSpeed ? World.Client.PlayerStats.SpellSpeed : World.Client.PlayerStats.SkillSpeed, World.Client.PlayerStats.Haste, Player.Level);
    protected float CombatTime => Player.InCombat ? (float)(World.CurrentTime - Manager.CombatStart).TotalSeconds : 0;
    protected float ComboLeft => World.Client.ComboState.Remaining;
    protected int MP => (int)Math.Clamp(Player.PendingMPRaw, 0, Player.HPMP.MaxMP);
    protected bool NoRaidBuffs => RaidBuffsIn > 9000 && RaidBuffsLeft == 0;
    protected bool HasRaidBuffJobs => InBossFight && !NoRaidBuffs;
    protected bool PotionPrepull => World.Client.CountdownRemaining is > 0 and < 2;
    protected bool PotionWithRaidBuffs(bool openerPot) => CombatTime < 30 ? openerPot : RaidBuffsLeft > 0 || RaidBuffsIn < 5;
    // a door boss's first phase also looks like a kill here
    protected bool PotionBeforeKill => CombatTime > 60 && Bossmods.ActiveModule?.PrimaryActor is { IsTargetable: true, IsDeadOrDestroyed: false } boss
        && TimeToKill.Estimate(boss) is { } ttk && ttk is >= 10 and <= 30 && RaidBuffsIn > ttk;

    protected AIHints.Enemy? SelectTarget(in TStrategy strategy, Targeting targeting, ref Actor? primaryTarget, float estimatedAnimLockDelay, float autoRange, AOEStrategy aoe = AOEStrategy.AOE)
    {
        Disabled.Clear();
        object values = strategy;
        foreach (var (field, raw, off, actions) in DoNotUseTracks)
            if (raw.GetValue(field.GetValue(values)) is StrategyValueTrack v && off.Contains(v.Option))
                Disabled.UnionWith(actions);

        AnimLockDelay = estimatedAnimLockDelay;
        NextGCDAction = default;
        NextGCDPriority = 0;
        TimeToKill.Update(World, Hints);

        var (castAt, cast) = Manager.LastCast;
        NewCast = cast != null && castAt != LastCastSeen ? cast : null;
        if (NewCast != null)
        {
            LastCastSeen = castAt;
            LastUsed[NewCast.Action.ID] = castAt;
        }

        if (World.Client.CountdownRemaining == null || Player.InCombat)
            (CountdownSeen, CountdownLockout) = (false, default);
        else if (!CountdownSeen)
            (CountdownSeen, CountdownLockout) = (true, World.FutureTime(0.5f + World.Frame.Index % 1000 / 1000f));

        var target = Hints.FindEnemy(primaryTarget);
        if (target?.Priority is AIHints.Enemy.PriorityInvincible or AIHints.Enemy.PriorityForbidden || target?.Priority == AIHints.Enemy.PriorityPointless && Hints.PriorityTargets.Any())
            target = null;

        AllowAoE = aoe is AOEStrategy.AOE or AOEStrategy.ForceAOE;
        ForceST = aoe == AOEStrategy.ForceST;
        if (ForceST)
            targeting = Targeting.Manual;
        TargetMode = targeting == Targeting.AutoTryPri ? (target != null ? Targeting.AutoPrimary : Targeting.Auto) : targeting;
        if (TargetMode == Targeting.Auto && target == null)
        {
            target = Hints.PriorityTargets.Where(e => Player.DistanceToHitbox(e.Actor) <= autoRange).MinBy(e => Player.DistanceToHitbox(e.Actor));
            primaryTarget = target?.Actor;
        }

        DowntimeIn = Manager.Planner?.EstimateTimeToNextDowntime() is (var downNow, var stateLeft) ? (downNow ? 0 : stateLeft) : float.MaxValue;
        if (DowntimeIn == 0)
            LastDowntime = World.CurrentTime;
        (RaidBuffsLeft, RaidBuffsIn) = RaidBuffs.Estimate(Bossmods, World, Player, primaryTarget, CombatTime, MathF.Min(CombatTime, (float)(World.CurrentTime - LastDowntime).TotalSeconds));
        InBossFight = Bossmods.ActiveModule != null || primaryTarget?.IsStrikingDummy == true;
        InMelee = target != null && Player.DistanceToHitbox(target.Actor) <= 3;
        return target;
    }

    private static (FieldInfo, PropertyInfo, int[], uint[])[] FindDoNotUseTracks()
    {
        List<(FieldInfo, PropertyInfo, int[], uint[])> res = [];
        foreach (var field in typeof(TStrategy).GetFields())
        {
            if (!field.FieldType.IsGenericType || field.FieldType.GetGenericTypeDefinition() != typeof(Track<>) || field.FieldType.GenericTypeArguments[0] is not { IsEnum: true } options)
                continue;
            var actions = field.GetCustomAttribute<TrackAttribute>()?.ActionIDs.Select(a => a.ID).ToArray() ?? [];
            var off = options.GetFields(BindingFlags.Public | BindingFlags.Static).Where(o => (o.GetCustomAttribute<OptionAttribute>()?.DisplayName ?? o.Name) is "Do not use" or "Delay").Select(o => Convert.ToInt32(o.GetValue(null))).ToArray();
            if (actions.Length > 0 && off.Length > 0)
                res.Add((field, field.FieldType.GetProperty(nameof(Track<int>.Raw))!, off, actions));
        }
        return [.. res];
    }

    protected bool IsDisabled<AID>(AID aid) where AID : Enum => Disabled.Contains(ActionID.MakeSpell(aid).ID);

    protected float SinceUsed<AID>(AID aid) where AID : Enum => LastUsed.TryGetValue(ActionID.MakeSpell(aid).ID, out var t) ? (float)(World.CurrentTime - t).TotalSeconds : float.MaxValue;
    protected bool JustUsed<AID>(AID aid, float within = 3) where AID : Enum => SinceUsed(aid) < within;

    protected bool ForbiddenSoon(WPos pos, float within, bool incomingOnly = false)
        => Hints.ForbiddenZones.Any(z => (!incomingOnly || z.activation != default) && z.activation <= World.FutureTime(within) && z.shape.Check(pos));
    protected bool DashSafe(WPos to) => ActionPredicate.IsDashSafe(Player.Position, to, Hints);

    protected bool WalkInForPull(AIHints.Enemy target, float countdown, float speed, float lead = 0)
    {
        if (countdown >= (Player.DistanceToHitbox(target.Actor) - 3) / speed + lead)
            return false;
        if (!InMelee)
            Hints.ForcedMovement = Player.DirectionTo(target.Actor).ToVec3();
        return true;
    }

    protected void SprintPull<AID>(AIHints.Enemy target, AID first, float countdown) where AID : Enum
    {
        if (countdown < 10)
            PushOGCD(ClassShared.AID.Sprint, Player, 10);
        if (WalkInForPull(target, countdown, 7.8f, 0.5f))
            PushGCD(first, target.Actor, 10);
    }

    // the dash track's "Do not use" is for combat; Engage picks the dash on its own
    protected void DashPull<AID>(AIHints.Enemy target, AID first, AID dash, float countdown, bool useDash = true) where AID : Enum
    {
        if (InMelee && countdown < 1.16f)
            PushGCD(first, target.Actor, 10);
        else if (useDash && !InMelee && countdown < 0.7f)
            PushAction(ActionID.MakeSpell(dash), target.Actor, ActionQueue.Priority.High + 10, ignoreDisabled: true);
    }

    protected void Facepull<AID>(AIHints.Enemy target, AID first, float countdown) where AID : Enum
    {
        if (!InMelee)
            Hints.ForcedMovement = Player.DirectionTo(target.Actor).ToVec3();
        else if (countdown < 1.16f)
            PushGCD(first, target.Actor, 10);
    }

    protected void AddMeleeGoal(AIHints.Enemy target, GoalFn? aoe, int minAoETargets = 3, bool forcePositional = false)
    {
        var (_, pos, imminent, _) = Hints.RecommendedPositional;
        var single = Hints.GoalSingleTarget(target.Actor, imminent || forcePositional ? pos : Positional.Any, Player, World.Actors, 3);
        Hints.GoalZones.Add(aoe != null ? AIHints.GoalCombined(single, aoe.Value, minAoETargets) : single);
    }

    protected bool HasPositionals(Actor target)
    {
        if (target.Omnidirectional)
            return false;
        var rear = target.Position - target.Rotation.ToDirection() * (target.HitboxRadius + 1.5f);
        return Hints.PathfindMapBounds.Contains(rear - Hints.PathfindMapCenter);
    }

    protected Positional CurrentPositional(Actor target)
    {
        var dir = target.Rotation.ToDirection().Dot((Player.Position - target.Position).Normalized());
        return dir < -0.7071068f ? Positional.Rear : dir < 0.7071068f ? Positional.Flank : Positional.Front;
    }

    protected void RecommendPositional(AIHints.Enemy target, Positional pos, bool imminent, OffensiveStrategy trueNorth, bool allowAuto)
    {
        var actor = target.Actor;
        if (!HasPositionals(actor) || actor.TargetID == Player.InstanceID && actor.CastInfo == null && !actor.IsStrikingDummy || target.Priority < 0)
            (pos, imminent) = (Positional.Any, false);

        var tn = SelfStatusLeft(ClassShared.SID.TrueNorth) > GCD;
        var correct = tn || pos == Positional.Any || CurrentPositional(actor) == pos;
        Hints.RecommendedPositional = (actor, pos, imminent && !tn, correct);

        if (trueNorth == OffensiveStrategy.Force && SelfStatusLeft(ClassShared.SID.TrueNorth) == 0)
            PushOGCD(ClassShared.AID.TrueNorth, Player, 20);
        else if (trueNorth == OffensiveStrategy.Automatic && allowAuto && imminent && !correct)
            PushOGCD(ClassShared.AID.TrueNorth, Player, 20, GCD - 0.8f);
    }

    protected bool RaidwideWithin(float seconds) => StateTimeline.Raidwides(Bossmods.ActiveModule, World, Hints).Any(t => t >= World.CurrentTime && t <= World.FutureTime(seconds));

    // solo: anything targeting us counts, since nothing predicts trash autos
    protected bool DamageIncoming(float seconds) => RaidwideWithin(seconds)
        || Hints.PredictedDamage.Any(d => d.Players[0] && d.Activation <= World.FutureTime(seconds))
        || !World.Party.WithoutSlot(excludeAlliance: true).Skip(1).Any() && Hints.PotentialTargets.Any(e => e.Actor.TargetID == Player.InstanceID);

    protected bool DotWorthIt(AIHints.Enemy e)
    {
        if (e.ForbidDOTs || e.Priority < 0 && !TimeToKill.IsBossTier(Bossmods.ActiveModule, Hints, e.Actor) || DowntimeIn < 15)
            return false;
        return TimeToKill.WorthDot(Bossmods.ActiveModule, e.Actor, 15);
    }

    protected Actor? DotTargetFor(AIHints.Enemy target, Func<Actor, float> dotLeft, float refresh, float buffRefresh, bool spread, float range = 25)
    {
        if (DotWorthIt(target) && (dotLeft(target.Actor) < refresh || RaidBuffsLeft > GCD && RaidBuffsLeft < GCD + GCDLength && dotLeft(target.Actor) < buffRefresh))
            return target.Actor;
        if (!spread)
            return null;
        return Hints.PriorityTargets.Where(e => e != target && Player.DistanceToHitbox(e.Actor) <= range && DotWorthIt(e) && dotLeft(e.Actor) < refresh).MaxBy(e => e.Actor.HPMP.CurHP)?.Actor;
    }

    protected float MaxDotLeft<SID>(Actor target, params SID[] sids) where SID : Enum
    {
        var left = 0f;
        foreach (var sid in sids)
            left = MathF.Max(left, StatusDetails(target, sid, Player.InstanceID, 30).Left);
        return left;
    }

    protected bool Unlocked<AID>(AID aid) where AID : Enum => ActionUnlocked(ActionID.MakeSpell(aid));
    protected float ReadyIn<AID>(AID aid) where AID : Enum => ReadyIn(ActionID.MakeSpell(aid));
    protected float ReadyIn(ActionID action) => ActionUnlocked(action) && ActionDefinitions.Instance[action] is { } def ? def.ReadyIn(World.Client.Cooldowns, World.Client.DutyActions) : float.MaxValue;
    protected bool GCDReady<AID>(AID aid) where AID : Enum => ReadyIn(aid) < GCD + 0.05f;

    protected bool CanWeave<AID>(AID aid) where AID : Enum => CanWeave(ActionID.MakeSpell(aid));
    protected bool HasSelfStatus<SID>(SID sid) where SID : Enum => Player.FindStatus(sid, Player.InstanceID, World.FutureTime(1000)) != null;
    protected bool CanWeave(ActionID action)
    {
        if (!ActionUnlocked(action) || ActionDefinitions.Instance[action] is not { } def)
            return false;
        return MathF.Max(def.ReadyIn(World.Client.Cooldowns, World.Client.DutyActions), World.Client.AnimationLock) + def.TotalDuration + AnimLockDelay <= GCD;
    }

    protected static bool ForcedByPlan(in Track<OffensiveStrategy> track) => track.Value == OffensiveStrategy.Force && track.ExpireIn < float.MaxValue;

    protected bool ForcedOGCD<AID>(in Track<OffensiveStrategy> track, AID aid) where AID : Enum => ForcedByPlan(track) && (CanWeave(aid) || GCD == 0 && ReadyIn(aid) <= 0);

    protected bool ForceBuff<AID>(in Track<OffensiveStrategy> track, AID aid, int priority, bool usable = true) where AID : Enum
        => usable && Player.InCombat && ForcedOGCD(track, aid) && PushOGCD(aid, Player, priority);

    protected int ChargesLeft<AID>(AID aid) where AID : Enum
    {
        if (!Unlocked(aid) || ActionDefinitions.Instance.Spell(aid) is not { } def)
            return 0;
        return def.MaxChargesAtLevel(Player.Level) - (int)MathF.Ceiling(def.ChargeCapIn(World.Client.Cooldowns, World.Client.DutyActions, Player.Level) / def.Cooldown);
    }

    protected float ScaledCastTime<AID>(AID aid) where AID : Enum => ActionDefinitions.Instance.Spell(aid) is { CastTime: > 0 } def ? def.CastTime * GCDLength / 2.5f : 0;
    protected bool SwiftcastUp => SelfStatusLeft(ClassShared.SID.Swiftcast) > GCD;
    protected float HardcastTime<AID>(AID aid) where AID : Enum => SwiftcastUp ? 0 : ScaledCastTime(aid);

    private static float SlideCast(float castTime) => MathF.Max(0, castTime - 0.5f);
    protected bool CastFits(float castTime) => Hints.MaxCastTime >= SlideCast(castTime);

    protected bool PushAction(ActionID action, Actor? target, float priority, float delay = 0, float castTime = 0, Angle? facing = null, bool ignoreDisabled = false)
    {
        if (action.ID == 0 || !ignoreDisabled && Disabled.Contains(action.ID) || World.CurrentTime < CountdownLockout || !ActionUnlocked(action) || ActionDefinitions.Instance[action] is not { } def || def.Range != 0 && target == null)
            return false;
        var targetPos = def.AllowedTargets.HasFlag(ActionTargets.Area) ? (def.Range == 0 ? Player.PosRot.XYZ() : target?.PosRot.XYZ() ?? default) : default;
        Hints.ActionsToExecute.Push(action, def.Range == 0 ? Player : target, priority, delay: delay, castTime: castTime, targetPos: targetPos, facingAngle: facing);
        return true;
    }

    protected void PushGCD<AID>(AID aid, Actor? target, int priority, float castTime = 0, Angle? facing = null) where AID : Enum
    {
        var action = ActionID.MakeSpell(aid);
        if (PushAction(action, target, ActionQueue.Priority.High + priority, castTime: SlideCast(castTime), facing: facing) && priority > NextGCDPriority)
            (NextGCDAction, NextGCDPriority) = (action, priority);
    }

    protected bool PushOGCD<AID>(AID aid, Actor? target, int priority, float delay = 0) where AID : Enum
        => PushAction(ActionID.MakeSpell(aid), target, ActionQueue.Priority.Low + priority, delay);

    protected void PushPotion(ActionID potion) => Hints.ActionsToExecute.Push(potion, Player, ActionQueue.Priority.Medium);

    // a targeted dash during a pending knockback keeps you in place
    protected void CancelKnockback<AID>(AID dash, Actor? target) where AID : Enum
    {
        if (Player.PendingKnockbacks.Count > 0 && !JustUsed(dash, 2))
            PushAction(ActionID.MakeSpell(dash), target, ActionQueue.Priority.VeryHigh);
    }

    protected static bool UseAOE(AOEStrategy strategy, int targets, int minTargets) => strategy switch
    {
        AOEStrategy.ForceAOE => true,
        AOEStrategy.AOE => targets >= minTargets,
        _ => false
    };

    protected (Actor? Best, int Count) BestAOETarget(AIHints.Enemy? primary, float range, bool allowAoE, Func<Actor, Actor, bool> hits)
    {
        if (primary == null)
            return (null, 0);

        int Count(Actor center) => Hints.ForbiddenTargets.Any(e => hits(center, e.Actor)) ? 0 : Hints.PriorityTargets.Count(e => hits(center, e.Actor));

        var best = primary.Actor;
        var bestCount = Count(best);
        if (!allowAoE || TargetMode == Targeting.Manual)
            return (best, bestCount);

        foreach (var e in Hints.PriorityTargets)
        {
            if (e.Actor == primary.Actor || Player.DistanceToHitbox(e.Actor) > range || TargetMode == Targeting.AutoPrimary && !hits(e.Actor, primary.Actor))
                continue;
            var c = Count(e.Actor);
            if (c > bestCount)
                (best, bestCount) = (e.Actor, c);
        }
        return (best, bestCount);
    }
}
