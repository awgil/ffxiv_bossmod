namespace BossMod.Autorotation.MiscAI;

public sealed class AutoFood(RotationModuleManager manager, Actor player) : TypedRotationModule<AutoFood.Strategy>(manager, player)
{
    public struct Strategy
    {
        [Track("Food (major / minor stat)")]
        public Track<FoodStrategy> Food;
    }

    // ten? pie? no lol
    public enum FoodStrategy
    {
        [Option("Don't use")]
        None,
        [Option("Crit + SkS")]
        CritSkillSpeed,
        [Option("Crit + SpS")]
        CritSpellSpeed,
        [Option("Det + Crit")]
        DetCrit,
        [Option("DH + Det")]
        DirectHitDet,
        [Option("SkS + DH")]
        SkillSpeedDirectHit,
        [Option("SpS + DH")]
        SpellSpeedDirectHit,
        [Option("Boiled Egg (for XP)")]
        Egg
    }

    // rdm has 5s prepull cast (rainbow drip is only 4s, it's the recast that's 6)
    // food animation lock is 2.1s
    // +1.5s for extra safety, e.g. bad latency, early casting to get cute with application delay, etc
    const float MinCountdownRemaining = 5 + 2.1f + 1.5f;

    public static RotationModuleDefinition Definition() => new RotationModuleDefinition("Auto-food", "Eats food before it runs out", "AI", "xan", RotationModuleQuality.Basic, new(~0ul), 1000).WithStrategies<Strategy>();

    public override void Execute(in Strategy strategy, ref Actor? primaryTarget, float estimatedAnimLockDelay, bool isMoving)
    {
        if (Player.IsDead || Player.MountId != 0)
            return;

        if (strategy.Food.Value == FoodStrategy.Egg)
        {
            if (Player.InCombat || Player.FindStatus(Food.StatusWellFed) is { } egg && StatusDuration(egg.ExpireAt) > 600)
                return;

            Hints.ActionsToExecute.Push(ActionDefinitions.IDEgg, Player, ActionQueue.Priority.Low);
            return;
        }

        if (World.CurrentCFCID == 0)
            return;

        var (major, minor) = GetStats(strategy.Food);
        if (major == PlayerStat.None)
            return;

        // rdm has 5s prepull cast, +2.1s standard food anim lock, +cast application delay if the rdm is a nerd
        // (rainbow drip has a longer recast but is only 4s)
        if (!Player.InCombat && !(World.Client.CountdownRemaining >= MinCountdownRemaining))
            return;

        if (Player.FindStatus(Food.StatusWellFed) is { } current)
        {
            var foodLeft = StatusDuration(current.ExpireAt);
            var food = Food.GetBattleFood(current.Extra);
            var isCorrectFood = food.Major == major && food.Minor == minor;

            if (isCorrectFood && foodLeft > (Player.InCombat ? 600 : 1200))
                return;
        }

        var best = FindBestFood(major, minor);
        if (best != default)
            // low prio: food anim lock is obnoxious so we should only eat in combat during phase transitions or if nothing is nearby
            Hints.ActionsToExecute.Push(best, Player, strategy.Food.Priority(ActionQueue.Priority.Low));
    }

    private ActionID FindBestFood(PlayerStat major, PlayerStat minor)
    {
        ActionID best = default;
        var bestMax = 0;
        foreach (var food in Food.BattleFoods)
        {
            if (food.Major != major || food.Minor != minor)
                continue;

            // hq food can be better than nq food from the next tier
            if (food.MaxHQ > bestMax && World.Client.GetInventoryItemQuantity(food.ItemId + 1000000) > 0)
                (best, bestMax) = (new(ActionType.Item, food.ItemId + 1000000), food.MaxHQ);
            if (food.MaxNQ > bestMax && World.Client.GetInventoryItemQuantity(food.ItemId) > 0)
                (best, bestMax) = (new(ActionType.Item, food.ItemId), food.MaxNQ);
        }
        return best;
    }

    public static (PlayerStat Major, PlayerStat Minor) GetStats(FoodStrategy strategy) => strategy switch
    {
        FoodStrategy.CritSkillSpeed => (PlayerStat.CriticalHit, PlayerStat.SkillSpeed),
        FoodStrategy.CritSpellSpeed => (PlayerStat.CriticalHit, PlayerStat.SpellSpeed),
        FoodStrategy.DetCrit => (PlayerStat.Determination, PlayerStat.CriticalHit),
        FoodStrategy.DirectHitDet => (PlayerStat.DirectHit, PlayerStat.Determination),
        FoodStrategy.SkillSpeedDirectHit => (PlayerStat.SkillSpeed, PlayerStat.DirectHit),
        FoodStrategy.SpellSpeedDirectHit => (PlayerStat.SpellSpeed, PlayerStat.DirectHit),
        _ => default
    };
}
