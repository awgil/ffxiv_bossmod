using BossMod.WHM;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;
using static BossMod.AIHints;

namespace BossMod.Autorotation.kage;

public sealed class KageWHM(RotationModuleManager manager, Actor player) : KageShared<KageWHM.Strategy>(manager, player)
{
    public struct Strategy
    {
        [Track(UiPriority = 500)]
        public Track<Targeting> Targeting;
        [Track(UiPriority = 499)]
        public Track<AOEStrategy> AOE;

        [Track("Presence of Mind", MinLevel = 30, Action = AID.PresenceOfMind, UiPriority = 100)]
        public Track<OffensiveStrategy> PresenceOfMind;

        [Track("Dia", MinLevel = 4, Actions = [AID.Dia, AID.AeroII, AID.Aero], UiPriority = 99)]
        public Track<DotStrategy> Dot;

        [Track("Glare IV", MinLevel = 92, Action = AID.GlareIV, UiPriority = 98)]
        public Track<OffensiveStrategy> GlareIV;

        [Track("Assize", MinLevel = 56, Action = AID.Assize, UiPriority = 97)]
        public Track<OffensiveStrategy> Assize;

        [Track("Afflatus Misery", MinLevel = 74, Action = AID.AfflatusMisery, UiPriority = 96)]
        public Track<OffensiveStrategy> Misery;

        [Track("Afflatus Solace / Rapture", MinLevel = 74, Actions = [AID.AfflatusRapture, AID.AfflatusSolace], UiPriority = 95)]
        public Track<OffensiveStrategy> Lilies;

        [Track("Lilies in downtime", MinLevel = 74, Actions = [AID.AfflatusSolace, AID.AfflatusRapture], UiPriority = 94.5f)]
        public Track<LilyDowntimeStrategy> LilyDowntime;

        [Track("Lucid Dreaming", MinLevel = 14, Action = ClassShared.AID.LucidDreaming, UiPriority = 94)]
        public Track<OffensiveStrategy> Lucid;

        [Track("Potion", Item = 1049238, UiPriority = 93)]
        public Track<PotionStrategy> Potion;

        [Track("Opener", UiPriority = -10)]
        public Track<OpenerStrategy> Opener;
    }

    public enum OpenerStrategy
    {
        [Option("Early Dia refresh opener")]
        Standard,
        [Option("Double Misery opener", MinLevel = 76)]
        DoubleMisery,
        [Option("No pre-pull or opener rules")]
        None
    }

    public enum DotStrategy
    {
        [Option("Keep up on every enemy")]
        Automatic,
        [Option("Only on the current target")]
        TargetOnly,
        [Option("Refresh on the current target now", Context = StrategyContext.Plan)]
        Force,
        [Option("Do not use")]
        Delay
    }

    public enum LilyDowntimeStrategy
    {
        [Option("Spend to build Blood Lily")]
        Spend,
        [Option("Do not use in downtime")]
        Never
    }

    public enum PotionStrategy
    {
        [Option("Do not use automatically")]
        Manual,
        [Option("Optimal: pre-pull, then with raid buffs")]
        AlignWithRaidBuffs,
        [Option("Use ASAP")]
        Immediate
    }

    public static RotationModuleDefinition Definition()
    {
        return new RotationModuleDefinition("Kage WHM", "White Mage", "Standard rotation (Kage)|Healers", "Kagekazu", RotationModuleQuality.Ok, BitMask.Build(Class.WHM, Class.CNJ), 100).WithStrategies<Strategy>();
    }

    private int Lily;
    private int BloodLily;
    private float NextLily { get; set; }
    private float SacredSightLeft;
    private int SacredSight;

    private bool AOEMode;
    private int HolyTargets;

    protected override bool UsesSpellSpeed => true;
    private bool CanCast => CastFits(HardcastTime(AID.Stone));
    private float LilyCapIn => Lily >= 3 ? 0 : NextLily + (2 - Lily) * 20;

    private OffensiveStrategy PresenceOfMindStrat;
    private OffensiveStrategy AssizeStrat;
    private OffensiveStrategy MiseryStrat;

    public override void Execute(in Strategy strategy, ref Actor? primaryTarget, float estimatedAnimLockDelay, bool isMoving)
    {
        var target = SelectTarget(strategy, strategy.Targeting.Value, ref primaryTarget, estimatedAnimLockDelay, 25, strategy.AOE.Value);
        PresenceOfMindStrat = strategy.PresenceOfMind.Value;
        AssizeStrat = strategy.Assize.Value;
        MiseryStrat = strategy.Misery.Value;

        var gauge = World.Client.GetGauge<WhiteMageGauge>();
        Lily = gauge.Lily;
        BloodLily = gauge.BloodLily;
        NextLily = MathF.Max(0, 20f - gauge.LilyTimer / 1000f);
        var sight = Player.FindStatus(SID.SacredSight, Player.InstanceID);
        SacredSight = sight?.Extra ?? 0;
        SacredSightLeft = sight is { } s ? StatusDuration(s.ExpireAt) : 0;

        var minAoETargets = Player.Level < 82 ? 2 : 3;
        HolyTargets = Hints.NumPriorityTargetsInAOECircle(Player.Position, 8);
        AOEMode = Unlocked(AID.Holy) && UseAOE(strategy.AOE.Value, HolyTargets, minAoETargets);

        if (UsePotion(strategy))
            PushPotion(ActionDefinitions.IDPotionMnd);

        if (World.Client.CountdownRemaining is > 0 and var countdown)
        {
            if (target != null && strategy.Opener.Value != OpenerStrategy.None && countdown < HardcastTime(AID.Stone) + 0.8f)
                PushGCD(AID.Stone, target.Actor, 10);
            return;
        }

        if (target == null)
        {
            if (Player.InCombat && strategy.LilyDowntime.Value == LilyDowntimeStrategy.Spend && CanSpendLily(strategy))
                PushGCD(LilySpell, Player, 10);
            ForceBuff(strategy.PresenceOfMind, AID.PresenceOfMind, 50);
            ForceBuff(strategy.Assize, AID.Assize, 40);
            ForceBuff(strategy.Lucid, ClassShared.AID.LucidDreaming, 20);
            return;
        }

        var goal = Hints.GoalSingleTarget(target.Actor, Player, World.Actors, 25);
        Hints.GoalZones.Add(!AllowAoE || !Unlocked(AID.Holy) ? goal : GoalCombined(goal, Hints.GoalAOECircle(8), minAoETargets));

        GCDs(strategy, target);
        if (Player.InCombat)
            OGCDs(strategy, target);
    }

    #region GCD

    private void GCDs(in Strategy strategy, Enemy target)
    {
        var splash = BestSplashTarget(target);
        var misery = ResolveTarget(strategy.Misery) ?? splash.Actor;

        if (Player.InCombat && strategy.Dot.Value != DotStrategy.Delay && DotTarget(strategy, target) is { } dotTarget)
            PushGCD(AID.Aero, dotTarget, 50);

        if (ShouldMisery(target, misery))
            PushGCD(AID.AfflatusMisery, misery, 45);

        if (SacredSight > 0 && strategy.GlareIV.Value != OffensiveStrategy.Delay
            && (strategy.GlareIV.Value == OffensiveStrategy.Force || !CanCast || RaidBuffsLeft > GCD || !HasRaidBuffJobs || SacredSightLeft < GCD + GCDLength * SacredSight + 1 || DowntimeIn < GCDLength * (SacredSight + 1)))
            PushGCD(AID.GlareIV, splash.Actor, 40);

        var setReachesMisery = TimeToKill.WillLive(target.Actor, GCD + GCDLength * (3 - BloodLily) + 1);
        if (Player.InCombat && CanSpendLily(strategy))
        {
            if (strategy.Lilies.Value == OffensiveStrategy.Force || setReachesMisery && (LilyCapIn < GCD + 8 || !ForceST && Hints.NumPriorityTargetsInAOECircle(misery.Position, 5) >= 2))
                PushGCD(LilySpell, Player, 35);
            if (BloodLily > 0 && Lily >= 3 - BloodLily && setReachesMisery && !TimeToKill.WillLive(target.Actor, 20))
                PushGCD(LilySpell, Player, 36);
            if (strategy.Opener.Value == OpenerStrategy.DoubleMisery && CombatTime < 30 && Unlocked(AID.AfflatusRapture)
                && Lily >= 3 - BloodLily && RaidBuffsLeft > GCD + GCDLength * (3 - BloodLily))
                PushGCD(AID.AfflatusRapture, Player, 38);
        }

        if (AOEMode)
            PushGCD(AID.Holy, Player, 20);

        PushGCD(AID.Stone, target.Actor, 10);

        if (!CanCast)
        {
            if (CanSpendLily(strategy))
                PushGCD(LilySpell, Player, 9);
            if (BloodLily >= 3 && MiseryStrat != OffensiveStrategy.Delay)
                PushGCD(AID.AfflatusMisery, misery, 8);
            if (SacredSight > 0)
                PushGCD(AID.GlareIV, splash.Actor, 7);
            if (!ForceST && strategy.Dot.Value == DotStrategy.Automatic
                && Hints.PriorityTargets.Where(e => Player.DistanceToHitbox(e.Actor) <= 25 && DotWorthIt(e) && DotLeft(e.Actor) == 0).MaxBy(e => e.Actor.HPMP.CurHP) is { } spread)
                PushGCD(AID.Aero, spread.Actor, 6);
            if (!target.ForbidDOTs || strategy.Dot.Value == DotStrategy.Force)
                PushGCD(AID.Aero, target.Actor, 5);
        }
    }

    private AID LilySpell => Unlocked(AID.AfflatusRapture) ? AID.AfflatusRapture : AID.AfflatusSolace;

    private bool CanSpendLily(in Strategy strategy) => strategy.Lilies.Value != OffensiveStrategy.Delay && Lily > 0 && BloodLily < 3 && Unlocked(AID.AfflatusMisery);

    private bool ShouldMisery(Enemy target, Actor misery)
    {
        if (BloodLily < 3 || MiseryStrat == OffensiveStrategy.Delay)
            return false;
        return MiseryStrat == OffensiveStrategy.Force || !HasRaidBuffJobs || RaidBuffsLeft > GCD
            || !ForceST && Hints.NumPriorityTargetsInAOECircle(misery.Position, 5) >= 2
            || DowntimeIn < GCDLength * 2 || target.Priority == Enemy.PriorityPointless || !TimeToKill.WillLive(target.Actor, 5)
            || LilyCapIn < RaidBuffsIn;
    }

    private Enemy BestSplashTarget(Enemy target)
        => ForceST ? target : Hints.PriorityTargets.Where(e => Player.DistanceToHitbox(e.Actor) <= 25).MaxBy(e => Hints.NumPriorityTargetsInAOECircle(e.Actor.Position, 5) * 10 + (e == target ? 1 : 0)) ?? target;

    private float DotLeft(Actor target) => MaxDotLeft(target, SID.Dia, SID.AeroII, SID.Aero);

    private float DotRefresh => GCD + GCDLength;

    private float DiaOverHolyAfter => (150f * HolyTargets / 85 - 1) * 3;

    private Actor? DotTarget(in Strategy strategy, Enemy target)
    {
        if (strategy.Dot.Value == DotStrategy.Force)
            return JustUsed(AID.Dia, 5) || JustUsed(AID.AeroII, 5) || JustUsed(AID.Aero, 5) ? null : target.Actor;
        var dot = DotTargetFor(target, DotLeft, DotRefresh, 8, !ForceST && strategy.Dot.Value == DotStrategy.Automatic);
        return dot == null || !AOEMode || dot == target.Actor || DiaOverHolyAfter <= 30 && TimeToKill.Estimate(dot) >= DiaOverHolyAfter ? dot : null;
    }

    #endregion

    #region oGCD

    private void OGCDs(in Strategy strategy, Enemy target)
    {
        if (PresenceOfMindStrat != OffensiveStrategy.Delay && CanWeave(AID.PresenceOfMind)
            && (PresenceOfMindStrat == OffensiveStrategy.Force || DowntimeIn > 15 && TimeToKill.BurstWorthIt(Bossmods.ActiveModule, Hints, target.Actor, 15) && (!HasRaidBuffJobs || RaidBuffsLeft > 0 || RaidBuffsIn <= GCD + 1 || RaidBuffsIn > 30)))
            PushOGCD(AID.PresenceOfMind, Player, 50);

        if (AssizeStrat != OffensiveStrategy.Delay && CanWeave(AID.Assize)
            && (AssizeStrat == OffensiveStrategy.Force || AssizeHits(target) && !(CombatTime < 30 && HasRaidBuffJobs && RaidBuffsLeft == 0 && RaidBuffsIn < 12)))
            PushOGCD(AID.Assize, Player, 40);

        if ((strategy.Lucid.Value == OffensiveStrategy.Force || strategy.Lucid.Value == OffensiveStrategy.Automatic && MP <= 8000) && CanWeave(ClassShared.AID.LucidDreaming))
            PushOGCD(ClassShared.AID.LucidDreaming, Player, 20);
    }

    private bool AssizeHits(Enemy target) => ForceST
        ? TargetInAOECircle(target.Actor, Player.Position, 15) && !Hints.ForbiddenTargets.Any(e => TargetInAOECircle(e.Actor, Player.Position, 15))
        : Hints.NumPriorityTargetsInAOECircle(Player.Position, 15) > 0;

    #endregion

    #region Helpers

    private bool UsePotion(in Strategy strategy) => strategy.Potion.Value switch
    {
        PotionStrategy.AlignWithRaidBuffs => PotionWithRaidBuffs(PotionPrepull) || PotionBeforeKill,
        PotionStrategy.Immediate => true,
        _ => false
    };

    private void PushGCD(AID aid, Actor? target, int priority) => base.PushGCD(aid, target, priority, HardcastTime(aid));

    #endregion
}
