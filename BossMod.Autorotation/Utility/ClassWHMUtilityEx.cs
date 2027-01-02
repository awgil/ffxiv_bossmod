using BossMod.WHM;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace BossMod.Autorotation.Utility;

public sealed class ClassWHMUtilityEx(RotationModuleManager manager, Actor player) : TypedRotationModule<ClassWHMUtilityEx.Strategy>(manager, player)
{
    public struct Strategy
    {
        [Track(Actions = [AID.CureII, AID.CureIII, AID.Benediction, AID.MedicaII, AID.Asylum, AID.AfflatusSolace, AID.AfflatusRapture, AID.Tetragrammaton], DefaultPriority = ActionQueue.Priority.High + 500)]
        public Track<HealStrategy> Heal;
        [Track(Actions = [AID.MedicaII, AID.MedicaIII, AID.Regen], DefaultPriority = ActionQueue.Priority.High + 600)]
        public Track<RegenStrategy> Regen;
    }

    public enum HealStrategy
    {
        [Option("Do nothing")]
        None,
        [Option("Ensure specified targets are full HP by plan entry end", Targets = ActionTargets.Self | ActionTargets.Party)]
        FullHeal
    }

    public enum RegenStrategy
    {
        [Option("Do nothing")]
        None,
        [Option("Keep regen ticking on specified targets until plan entry end", Targets = ActionTargets.Self | ActionTargets.Party)]
        Regen
    }

    public static RotationModuleDefinition Definition()
    {
        return new RotationModuleDefinition("Utility: WHM (extra)", "Extra stuff for WHM", "Utility for planner", "xan", RotationModuleQuality.Ok, BitMask.Build(Class.WHM, Class.CNJ), 100).WithStrategies<Strategy>();
    }

    AID BestMedica;
    SID MedicaStatus;
    bool HaveSwift;

    public override void Execute(in Strategy strategy, ref Actor? primaryTarget, float estimatedAnimLockDelay, bool isMoving)
    {
        BestMedica = BestActionUnlocked(AID.MedicaIII, AID.MedicaII);
        MedicaStatus = BestMedica == AID.MedicaIII ? SID.MedicaIII : SID.MedicaII;
        HaveSwift = Player.FindStatus(ClassShared.SID.Swiftcast, World.FutureTime(30))?.ExpireAt > World.FutureTime(GCD);

        Heal(strategy.Heal);
        Regen(strategy.Regen);
    }

    // TODO: would be nice to be able to estimate how much healing output we have
    void Heal(Track<HealStrategy> strategy)
    {
        if (strategy.Value != HealStrategy.FullHeal)
            return;

        var gauge = World.Client.GetGauge<WhiteMageGauge>();

        var deadline = strategy.TrackRaw.ExpireIn;

        var targets = strategy.TrackRaw.Target == StrategyTarget.Automatic
            // tanks are constantly taking autos
            ? World.Party.WithoutSlot().Where(a => a.Class.GetRole() != Role.Tank)
            : Manager.ResolvePartyMembers(strategy.TrackRaw.Target, strategy.TrackRaw.TargetParam);

        var healTargets = targets.Where(t =>
        {
            if (!t.IsTargetable)
                return false;

            var predictedPlusRegen = (float)t.PendingHPClamped;
            if (t.FindStatus(MedicaStatus, World.FutureTime(15)) is { } medica)
            {
                // pretend medica will last until deadline, since we can just recast it if we end up having a ton of time
                var remainingRegenTicks = MathF.Floor(deadline / 3);

                predictedPlusRegen += t.HPMP.MaxHP * 0.12f * remainingRegenTicks;

                //Service.Log($"{t.Name} {t.PendingHPClamped} will be at {predictedPlusRegen} ({predictedPlusRegen / t.HPMP.MaxHP * 100}%) HP in {deadline} seconds after {remainingRegenTicks} ticks");
            }

            return predictedPlusRegen < t.HPMP.MaxHP;
        });

        // C3 is a gain on 2
        var (c3target, numC3Targets) = healTargets.Select(t => (t, healTargets.InRadius(t.Position, 10).Count())).MinBy(t => (-t.Item2, t.t.HPRatio));

        var numNearbyTargets = healTargets.Where(t => t.Position.InCircle(Player.Position, 20)).ToList();

        if (deadline >= 12 && numC3Targets > 0)
        {
            var numMedica = numNearbyTargets.Count(t => t.FindStatus(MedicaStatus, World.FutureTime(15)) == null);
            if (numMedica >= numC3Targets)
                Hints.ActionsToExecute.Push(ActionID.MakeSpell(BestMedica), Player, strategy.Priority(), castTime: HaveSwift ? 0 : 2);
        }

        if (numNearbyTargets.Count > 2 && gauge.Lily > 0 && gauge.BloodLily < 3)
            Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.AfflatusRapture), Player, strategy.Priority());

        if (numC3Targets > 1)
        {
            if (Player.FindStatus(SID.ThinAir, DateTime.MaxValue) == null)
                Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.ThinAir), Player, ActionQueue.Priority.Medium);
            Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.CureIII), c3target, strategy.Priority(), castTime: HaveSwift ? 0 : 2);
        }

        if (healTargets.MinBy(t => t.PendingHPClamped) is { } lowest)
        {
            if (gauge.Lily > 0)
                Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.AfflatusSolace), lowest, strategy.Priority());

            Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.Tetragrammaton), lowest, ActionQueue.Priority.Medium);

            Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.CureII), lowest, strategy.Priority(), castTime: HaveSwift ? 0 : 2);

            if (deadline > World.Client.AnimationLock && deadline <= GCD)
                Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.Benediction), lowest, ActionQueue.Priority.Medium);
        }
    }

    void Regen(Track<RegenStrategy> strategy)
    {
        if (strategy.Value != RegenStrategy.Regen)
            return;

        var deadline = strategy.TrackRaw.ExpireIn;
        var deadlineTime = World.FutureTime(deadline);

        var targets = strategy.TrackRaw.Target == StrategyTarget.Automatic
            ? World.Party.WithoutSlot()
            : Manager.ResolvePartyMembers(strategy.TrackRaw.Target, strategy.TrackRaw.TargetParam);

        var soonestApply = World.FutureTime(GCD + (HaveSwift ? 0 : 2) + ApplicationDelay.Get(BestMedica));

        var healTargets = targets.Where(t => NeedRegenBy(t, soonestApply)).ToList();

        var nearbyTargets = healTargets.Where(t => t.Position.InCircle(Player.Position, 20)).ToList();

        if (nearbyTargets.Count > 1)
            Hints.ActionsToExecute.Push(ActionID.MakeSpell(BestMedica), Player, strategy.Priority() + 10);

        foreach (var t in healTargets)
            Hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.Regen), t, strategy.Priority());
    }

    bool NeedRegenBy(Actor player, DateTime deadline)
    {
        if (player.FindStatus(MedicaStatus, World.FutureTime(30)) is { } medica && medica.ExpireAt > deadline)
            return false;

        if (player.FindStatus(SID.Regen, World.FutureTime(15)) is { } regen && regen.ExpireAt > deadline)
            return false;

        return true;
    }
}
