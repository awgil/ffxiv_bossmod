using BossMod.WHM;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;
using static BossMod.AIHints;

namespace BossMod.Autorotation.xan;

public sealed class WHM(RotationModuleManager manager, Actor player) : Castxan<AID, TraitID, WHM.Strategy>(manager, player, PlayerStat.Mind)
{
    public struct Strategy : IStrategyCommon
    {
        public Track<Targeting> Targeting;
        public Track<AOEStrategy> AOE;
        [Track("Presence of Mind", Action = AID.PresenceOfMind)]
        public Track<OffensiveStrategy> Buffs;
        [Track(Action = AID.Assize)]
        public Track<AssizeStrategy> Assize;

        [Track(InternalName = "Afflatus Misery", Action = AID.AfflatusMisery)]
        public Track<MiseryStrategy> Misery;

        readonly Targeting IStrategyCommon.Targeting => Targeting.Value;
        readonly AOEStrategy IStrategyCommon.AOE => AOE.Value;
    }

    public enum AssizeStrategy
    {
        [Option("Use if it would hit any target")]
        HitSomething,
        [Option("Use if it would hit all targets")]
        HitEverything,
        [Option("Use ASAP")]
        Heal,
        [Option("Don't use")]
        None
    }
    public enum MiseryStrategy
    {
        [Option("Use ASAP", Targets = ActionTargets.Hostile)]
        ASAP,
        [Option("Only use during raid buffs", Targets = ActionTargets.Hostile)]
        BuffedOnly,
        [Option("Use to hit multiple targets", Targets = ActionTargets.Hostile)]
        Multi,
        [Option("Don't use")]
        Delay
    }

    public static RotationModuleDefinition Definition()
    {
        return new RotationModuleDefinition("xan WHM", "White Mage", "Standard rotation (xan)|Healers", "xan", RotationModuleQuality.Basic, BitMask.Build(Class.WHM, Class.CNJ), 100)
            .WithStrategies<Strategy>();
    }

    public enum GCDPriority
    {
        None = 0,
        Standard = 100,
        Burst = 200,
        DotRefresh = 250,
        LilyOvercap = 260,
    }

    public uint Lily;
    public uint BloodLily;
    public float NextLily;
    public int SacredSight;

    public float TargetDotLeft;

    public int NumHolyTargets;
    public int NumAssizeTargets;
    public int NumRangedAOETargets;

    private Enemy? BestDotTarget;
    private Enemy? BestRangedAOETarget;

    public override void Exec(in Strategy strategy, Enemy? primaryTarget)
    {
        SelectPrimaryTarget(strategy, ref primaryTarget, 25);

        var gauge = World.Client.GetGauge<WhiteMageGauge>();

        NextLily = 20f - gauge.LilyTimer * 0.001f;
        Lily = gauge.Lily;
        BloodLily = gauge.BloodLily;

        SacredSight = StatusStacks(SID.SacredSight);

        NumHolyTargets = NumNearbyTargets(strategy, 8);
        NumAssizeTargets = NumNearbyTargets(strategy, 15);
        (BestRangedAOETarget, NumRangedAOETargets) = SelectTarget(strategy, primaryTarget, 25, IsSplashTarget);
        (BestDotTarget, TargetDotLeft) = SelectDotTarget(strategy, primaryTarget, DotLeft, 2);

        if (CountdownRemaining > 0)
        {
            if (CountdownRemaining < GetCastTime(AID.Stone) + ApplicationDelay.Get(AID.GlareIV))
                PushGCD(AID.Stone, primaryTarget, GCDPriority.Standard);

            return;
        }

        var approach = strategy.Assize.Value != AssizeStrategy.None && CanWeave(AID.Assize, 1);

        // TODO: breakpoints
        // at 70, holy 1 is 140 per target and stone IV is 260
        var minHolyTargets = Player.Level == 70 ? 2 : 3;

        GoalZoneCombined(strategy, approach ? 19.5f : 25, Hints.GoalAOECircle(8), AID.Holy, minHolyTargets);

        var dotExpiring = !CanFitGCD(TargetDotLeft, 1);
        var buffsExpiring = RaidBuffsLeft > 0 && !CanFitGCD(RaidBuffsLeft, 1);

        if (dotExpiring || buffsExpiring)
            PushGCD(AID.Aero, BestDotTarget, GCDPriority.DotRefresh, useOnDyingTarget: false);

        if (BloodLily == 3)
        {
            var canMisery = strategy.Misery.Value switch
            {
                MiseryStrategy.ASAP => true,
                MiseryStrategy.BuffedOnly => RaidBuffsLeft > GCD,
                MiseryStrategy.Multi => NumRangedAOETargets > 1,
                _ => false
            };

            if (canMisery)
                PushGCD(AID.AfflatusMisery, ResolveEnemy(strategy.Misery) ?? BestRangedAOETarget, GCDPriority.Burst);
        }

        // player spawns with full lilies as of 7.whatever
        if (CombatTimer < 30 && Unlocked(AID.AfflatusMisery) && Lily > 0 && BloodLily + Lily == 3)
            PushGCD(AID.AfflatusSolace, Player, GCDPriority.Burst);

        if (SacredSight > 0)
            PushGCD(AID.GlareIV, BestRangedAOETarget, GCDPriority.Standard);

        if (NumHolyTargets >= minHolyTargets)
            PushGCD(AID.Holy, Player, GCDPriority.Standard);

        // TODO make a track for this
        if (Unlocked(AID.AfflatusMisery) && Lily == 3 && BloodLily < 3)
            PushGCD(AID.AfflatusSolace, Player, GCDPriority.LilyOvercap);

        PushGCD(AID.Stone, primaryTarget, GCDPriority.Standard, useOnDyingTarget: false);

        if (!Player.InCombat)
            return;

        if (RaidBuffsLeft >= 15 || RaidBuffsIn > 9000)
            PushOGCD(AID.PresenceOfMind, Player);

        switch (strategy.Assize.Value)
        {
            case AssizeStrategy.HitEverything:
                if (NumAssizeTargets == Hints.PriorityTargets.Count())
                    PushOGCD(AID.Assize, Player);
                break;
            case AssizeStrategy.HitSomething:
                if (NumAssizeTargets > 0)
                    PushOGCD(AID.Assize, Player);
                break;
            case AssizeStrategy.Heal:
                PushOGCD(AID.Assize, Player);
                break;
        }

        if (MP <= Player.HPMP.MaxMP * 0.7f)
            PushOGCD(AID.LucidDreaming, Player);
    }

    private float DotLeft(Actor? actor) => actor == null ? float.MaxValue : Utils.MaxAll(
        StatusDetails(actor, SID.Aero, Player.InstanceID).Left,
        StatusDetails(actor, SID.AeroII, Player.InstanceID).Left,
        StatusDetails(actor, SID.Dia, Player.InstanceID).Left
    );
}
