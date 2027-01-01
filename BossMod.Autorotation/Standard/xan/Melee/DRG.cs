using BossMod.Data;
using BossMod.DRG;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;
using static BossMod.AIHints;

namespace BossMod.Autorotation.xan;

public sealed class DRG(RotationModuleManager manager, Actor player) : Attackxan<AID, TraitID, DRG.Strategy>(manager, player, PlayerStat.Strength)
{
    public struct Strategy : IStrategyCommon
    {
        public Track<Targeting> Targeting;
        public Track<AOEStrategy> AOE;
        [Track(Action = AID.BattleLitany)]
        public Track<OffensiveStrategy> Buffs;

        [Track(UiPriority = -10, Actions = [AID.Jump, AID.HighJump, AID.MirageDive, AID.DragonfireDive, AID.Stardiver])]
        public Track<DiveStrategy> Dive;

        [Track("Phantom Samurai: Use Iainuki on cooldown", UiPriority = -10, MinLevel = 100, Action = PhantomID.Iainuki)]
        public Track<EnabledByDefault> Iainuki;

        [Track("Phantom Samurai: Use Zeninage under raid buffs (coffer required)", UiPriority = -10, MinLevel = 100, Action = PhantomID.Zeninage)]
        public Track<EnabledByDefault> Zeninage;

        [Track("Lance Charge", InternalName = "LC", Action = AID.LanceCharge)]
        public Track<LanceChargeStrategy> LanceCharge;

        [Track("High Jump/Mirage Dive", Actions = [AID.Jump, AID.HighJump, AID.MirageDive])]
        public Track<HJMDStrategy> HJMD;

        [Track("Hold GCD", Context = StrategyContext.Plan)]
        public Track<DelayStrategy> HoldGCD;

        [Track("Behavior for HP-locked targets")]
        public Track<FillerStrategy> Filler;

        readonly Targeting IStrategyCommon.Targeting => Targeting.Value;
        readonly AOEStrategy IStrategyCommon.AOE => AOE.Value;
    }

    public enum DiveStrategy
    {
        [Option("Use dives according to standard rotation")]
        Allow,
        [Option("Only use dives that do not change your position")]
        NoMove,
        [Option("Only use dives that do not pause your movement (i.e., only Mirage Dive)")]
        NoLock
    }

    public enum LanceChargeStrategy
    {
        [Option("Use on cooldown, once Power Surge is active")]
        Automatic,
        [Option("Don't use", Cooldown = 20)] // so plan UI shows how long it will last if we use it at the end of the window
        Delay,
        [Option("Use ASAP", Effect = 20, Cooldown = 60)]
        Force
    }

    public enum HJMDStrategy
    {
        [Option("Use ASAP if buffs are active, or if Lance Charge is on cooldown", Targets = ActionTargets.Hostile)]
        AfterBuffs,
        [Option("Use High Jump ASAP; hold Mirage Dive until buffs", Effect = 15, Cooldown = 30, Targets = ActionTargets.Hostile)]
        HoldMD,
        [Option("Do not use either")]
        Delay,
        [Option("Use ASAP", Effect = 15, Cooldown = 30, Targets = ActionTargets.Hostile)]
        Force
    }

    public enum DelayStrategy
    {
        [Option("Keep GCD rolling")]
        None,
        [Option("Delay GCD until end of current plan entry", Cooldown = 30)] // so plan UI shows how long the combo timer will last
        Delay
    }

    public enum FillerStrategy
    {
        [Option("Use standard rotation")]
        None,
        [Option("Only use combo starter (True Thrust, Raiden Thrust, Doom Spike, Draconian Fury) so that next non-filler GCD will grant Power Surge")]
        ForceTT
    }

    public static RotationModuleDefinition Definition()
    {
        return new RotationModuleDefinition("xan DRG", "Dragoon", "Standard rotation (xan)|Melee", "xan", RotationModuleQuality.Basic, BitMask.Build(Class.DRG, Class.LNC), 100).WithStrategies<Strategy>();
    }

    public int Eyes;
    public int Focus;
    public float LotD;
    public float PowerSurge;
    public float LanceCharge;
    public float DiveReady;
    public float NastrondReady;
    public float LifeSurge;
    public float DraconianFire;
    public float DragonsFlight;
    public float StarcrossReady;
    public float EnhancedTalon;

    public float TargetDotLeft;

    public int NumAOETargets; // standard combo (10x4 rect)
    public int NumLongAOETargets; // GSK, nastrond (15x4 rect)
    public int NumDiveTargets; // dragonfire, stardiver, etc

    private Enemy? BestAOETarget;
    private Enemy? BestLongAOETarget;
    private Enemy? BestDiveTarget;

    public override void Exec(in Strategy strategy, Enemy? primaryTarget)
    {
        SelectPrimaryTarget(strategy, ref primaryTarget, 3);

        var gauge = World.Client.GetGauge<DragoonGauge>();

        Eyes = gauge.EyeCount;
        Focus = gauge.FirstmindsFocusCount;
        LotD = gauge.LotdTimer * 0.001f;

        PowerSurge = StatusLeft(SID.PowerSurge, 30);
        DiveReady = StatusLeft(SID.DiveReady);
        NastrondReady = StatusLeft(SID.NastrondReady);
        LifeSurge = StatusLeft(SID.LifeSurge, 5);
        LanceCharge = StatusLeft(SID.LanceCharge, 20);
        DraconianFire = StatusLeft(SID.DraconianFire);
        DragonsFlight = StatusLeft(SID.DragonsFlight);
        StarcrossReady = StatusLeft(SID.StarcrossReady);
        EnhancedTalon = StatusLeft(SID.EnhancedPiercingTalon);
        TargetDotLeft = MathF.Max(
            StatusDetails(primaryTarget, SID.ChaosThrust, Player.InstanceID).Left,
            StatusDetails(primaryTarget, SID.ChaoticSpring, Player.InstanceID).Left
        );

        (BestAOETarget, NumAOETargets) = SelectTarget(strategy, primaryTarget, 10, (primary, other) => TargetInAOERect(other, Player.Position, Player.DirectionTo(primary), 10, 2));
        (BestLongAOETarget, NumLongAOETargets) = SelectTarget(strategy, primaryTarget, 15, (primary, other) => TargetInAOERect(other, Player.Position, Player.DirectionTo(primary), 15, 2));
        (BestDiveTarget, NumDiveTargets) = SelectTarget(strategy, primaryTarget, 20, IsSplashTarget);

        var pos = GetPositional(strategy, primaryTarget);
        UpdatePositionals(primaryTarget, ref pos);

        var gcdDelay = strategy.HoldGCD.Value == DelayStrategy.Delay ? strategy.HoldGCD.ExpireIn : 0;

        if (CountdownRemaining > 0)
        {
            if (Player.DistanceToHitbox(primaryTarget) <= 3)
            {
                if (CountdownRemaining < GetApplicationDelay(AID.TrueThrust))
                    PushGCD(AID.TrueThrust, primaryTarget);
            }
            else if (CountdownRemaining < 0.7f)
                PushGCD(AID.WingedGlide, primaryTarget);

            return;
        }

        if (primaryTarget != null)
            GoalZoneCombined(strategy, 3, Hints.GoalAOERect(primaryTarget.Actor, 10, 2), AID.DoomSpike, minAoe: 3, maximumActionRange: 20);

        if (LotD > GCD && PowerSurge > GCD && LanceCharge > GCD && strategy.Zeninage.IsEnabled() && DutyActionGCDReady(PhantomID.Zeninage) && DraconianFire <= GCD)
            PushGCD((AID)(uint)PhantomID.Zeninage, primaryTarget, priority: 100);

        if (strategy.Iainuki.IsEnabled() && DutyActionGCDReady(PhantomID.Iainuki) && DutyActionReadyIn(PhantomID.Zeninage) > GCD && DraconianFire <= GCD)
            PushGCD((AID)(uint)PhantomID.Iainuki, primaryTarget, priority: 90);

        var spam1 = strategy.Filler.Value == FillerStrategy.ForceTT && primaryTarget?.Priority == Enemy.PriorityPointless;

        if (NumAOETargets > 2)
        {
            switch (ComboLastMove)
            {
                case AID.SonicThrust:
                    PushGCD(AID.CoerthanTorment, BestAOETarget, delay: gcdDelay, setRotation: true);
                    break;
                case AID.DoomSpike:
                case AID.DraconianFury:
                    PushGCD(AID.SonicThrust, BestAOETarget, delay: gcdDelay, setRotation: true);
                    break;
            }

            // lol
            if (!Unlocked(AID.SonicThrust) && PowerSurge <= GCD)
            {
                if (ComboLastMove == AID.TrueThrust)
                    PushGCD(AID.Disembowel, primaryTarget, delay: gcdDelay);

                PushGCD(AID.TrueThrust, primaryTarget, delay: gcdDelay);
            }

            PushGCD(DraconianFire > GCD ? AID.DraconianFury : AID.DoomSpike, BestAOETarget, spam1 ? 100 : 2, delay: gcdDelay, setRotation: true);
        }
        else
        {
            switch (ComboLastMove)
            {
                case AID.WheelingThrust:
                case AID.FangAndClaw:
                    PushGCD(AID.Drakesbane, primaryTarget, delay: gcdDelay);
                    break;
                case AID.ChaosThrust:
                case AID.ChaoticSpring:
                    PushGCD(AID.WheelingThrust, primaryTarget, delay: gcdDelay);
                    break;
                case AID.FullThrust:
                case AID.HeavensThrust:
                    PushGCD(AID.FangAndClaw, primaryTarget, delay: gcdDelay);
                    break;
                case AID.Disembowel:
                case AID.SpiralBlow:
                    PushGCD(BestActionUnlocked(AID.ChaoticSpring, AID.ChaosThrust), primaryTarget, delay: gcdDelay);
                    break;
                case AID.VorpalThrust:
                case AID.LanceBarrage:
                    PushGCD(BestActionUnlocked(AID.HeavensThrust, AID.FullThrust), primaryTarget, delay: gcdDelay);
                    break;
                case AID.TrueThrust:
                case AID.RaidenThrust:
                    if (PowerSurge < 10)
                        PushGCD(BestActionUnlocked(AID.SpiralBlow, AID.Disembowel), primaryTarget, delay: gcdDelay);
                    PushGCD(BestActionUnlocked(AID.LanceBarrage, AID.VorpalThrust), primaryTarget, delay: gcdDelay);
                    break;
            }
        }

        PushGCD(DraconianFire > GCD ? AID.RaidenThrust : AID.TrueThrust, primaryTarget, spam1 ? 100 : 2, delay: gcdDelay);
        if (EnhancedTalon > GCD)
            PushGCD(AID.PiercingTalon, primaryTarget, delay: gcdDelay);

        OGCD(strategy, primaryTarget);
    }

    private void OGCD(in Strategy strategy, Enemy? primaryTarget)
    {
        var moveOk = MoveOk(strategy);

        if (StrategyOk(strategy.LanceCharge.Cast<OffensiveStrategy>(), primaryTarget, extraCondition: DowntimeIn > AnimLock + 20))
            PushOGCD(AID.LanceCharge, Player);

        if (StrategyOk(strategy.Buffs, primaryTarget, extraCondition: DowntimeIn > AnimLock + 20))
            PushOGCD(AID.BattleLitany, Player);

        if (NastrondReady == 0 && LanceCharge > AnimLock)
            PushOGCD(AID.Geirskogul, BestLongAOETarget, setRotation: NumLongAOETargets > 1);

        HJMD(strategy, primaryTarget);

        if (NextPositionalImminent && !NextPositionalCorrect)
            Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.TrueNorth), Player, ActionQueue.Priority.Low - 20, delay: GCD - 0.8f);

        // ok to use WT outside of buffs, otherwise we might overcap and waste one
        if (ShouldWT(strategy))
            PushOGCD(AID.WyrmwindThrust, BestLongAOETarget, setRotation: NumLongAOETargets > 1);

        if (LanceCharge > GCD && ShouldLifeSurge())
            PushOGCD(AID.LifeSurge, Player);

        if (moveOk && LanceCharge > AnimLock)
            PushOGCD(AID.DragonfireDive, BestDiveTarget);

        if (NastrondReady > 0)
            PushOGCD(AID.Nastrond, BestLongAOETarget, setRotation: NumLongAOETargets > 1);

        if (LotD > AnimLock && moveOk)
        {
            // stardiver: 1.5 + delay
            // regular GCD: 0.6 + delay
            // some conditions like DD haste (and maybe bozja?) can reduce GCD to 2.1s or lower, making stardiver weave impossible
            if (GCDLength > 2.1f + 2 * AnimationLockDelay)
                PushOGCD(AID.Stardiver, BestDiveTarget);
            else if (GCD > 0)
                PushGCD(AID.Stardiver, BestDiveTarget, 3);
        }

        if (StarcrossReady > 0)
            PushOGCD(AID.Starcross, BestDiveTarget);

        if (DragonsFlight > 0)
            PushOGCD(AID.RiseOfTheDragon, BestDiveTarget);
    }

    private bool StrategyOk(OffensiveStrategy t, Enemy? primaryTarget, bool extraCondition = true) => t switch
    {
        OffensiveStrategy.Force => true,
        // TODO: the extra condition is a hack and should be moved into the OGCD function
        OffensiveStrategy.Automatic => primaryTarget?.Priority >= 0 && Player.InCombat && (PowerSurge > GCD || CombatTimer > 60) && extraCondition,
        _ => false
    };

    private void HJMD(Strategy strategy, Enemy? primaryTarget)
    {
        var target = ResolveEnemy(strategy.HJMD) ?? primaryTarget;

        if (target == null)
            return;

        var haveTarget = target.Priority >= 0;

        var opt = strategy.HJMD.Value;

        var hjOk = DiveReady == 0 && PosLockOk(strategy) && opt switch
        {
            HJMDStrategy.AfterBuffs => OnCooldown(AID.LanceCharge) && haveTarget,
            HJMDStrategy.HoldMD or HJMDStrategy.Force => true,
            _ => false
        };

        var mdOk = DiveReady > AnimLock && opt switch
        {
            HJMDStrategy.Force => true,
            HJMDStrategy.AfterBuffs => PowerSurge > AnimLock,
            HJMDStrategy.HoldMD => LanceCharge > AnimLock || DiveReady < GCD + 0.6f + AnimationLockDelay,
            _ => false
        };

        if (hjOk)
            PushOGCD(AID.Jump, target);
        if (mdOk)
            PushOGCD(AID.MirageDive, target);
    }

    private bool ShouldLifeSurge()
    {
        if (LifeSurge > 0)
            return false;

        return NextGCD switch
        {
            // highest potency at max level (full thrust is still highest potency before it gets upgraded)
            AID.CoerthanTorment or AID.Drakesbane or AID.HeavensThrust or AID.FullThrust => true,

            // highest potency before Full Thrust is unlocked at 26
            AID.VorpalThrust => !Unlocked(AID.FullThrust),

            // fallbacks for AOE rotation
            AID.SonicThrust => !Unlocked(AID.CoerthanTorment),
            AID.DoomSpike => !Unlocked(AID.SonicThrust),
            _ => false,
        };
    }

    private bool ShouldWT(Strategy strategy)
        => Focus == 2 && (LotD > AnimLock || NextGCD is AID.RaidenThrust or AID.DraconianFury);

    private bool MoveOk(Strategy strategy) => strategy.Dive == DiveStrategy.Allow;
    private bool PosLockOk(Strategy strategy) => strategy.Dive != DiveStrategy.NoLock;

    private (Positional, bool) GetPositional(in Strategy strategy, Enemy? primaryTarget)
    {
        // no positional
        if (NumAOETargets > 2 && Unlocked(AID.DoomSpike) || !Unlocked(AID.ChaosThrust) || primaryTarget == null)
            return (Positional.Any, false);

        if (!Unlocked(AID.FangAndClaw))
            return (Positional.Rear, ComboLastMove == AID.Disembowel);

        (Positional, bool) predictNext(int gcdsBeforeTrueThrust)
        {
            var buffsUp = CanFitGCD(TargetDotLeft, gcdsBeforeTrueThrust + 3) && CanFitGCD(PowerSurge, gcdsBeforeTrueThrust + 2);
            return (buffsUp ? Positional.Flank : Positional.Rear, false);
        }

        return ComboLastMove switch
        {
            AID.ChaosThrust => Unlocked(AID.WheelingThrust) ? (Positional.Rear, true) : predictNext(0),
            AID.ChaoticSpring => (Positional.Rear, true), // wheeling thrust is unlocked
            AID.Disembowel or AID.SpiralBlow => (Positional.Rear, true),
            AID.TrueThrust or AID.RaidenThrust => predictNext(-1),
            AID.VorpalThrust or AID.LanceBarrage => (Positional.Flank, false),
            AID.HeavensThrust or AID.FullThrust => (Positional.Flank, true),
            AID.WheelingThrust or AID.FangAndClaw => predictNext(Unlocked(AID.Drakesbane) ? 1 : 0),
            // last action is AOE, or nothing, or drakesbane - loop reset
            _ => predictNext(0)
        };
    }
}
