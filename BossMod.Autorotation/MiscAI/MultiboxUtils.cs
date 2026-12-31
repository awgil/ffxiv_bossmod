using BossMod.Autorotation.xan;
using BossMod.Data;

namespace BossMod.Autorotation.MiscAI;

public sealed class MultiboxUtils(RotationModuleManager manager, Actor player) : TypedRotationModule<MultiboxUtils.Strategy>(manager, player)
{
    public struct Strategy
    {
        [Track("Move toward boss during countdown")]
        public Track<EnabledByDefault> Preposition;
        [Track("Wall when any ally dies")]
        public Track<DisabledByDefault> WallOnDeath;
    }

    public static RotationModuleDefinition Definition()
    {
        return new RotationModuleDefinition("Multibox utils", "Utilities for other clients", "AI", "xan", RotationModuleQuality.WIP, new(~0ul), 1000).WithStrategies<Strategy>();
    }

    // this value's resemblance to the player's hitbox radius is purely coincidental >:3
    const float AggroExtraDistance = 0.5f;

    public override void Execute(in Strategy strategy, ref Actor? primaryTarget, float estimatedAnimLockDelay, bool isMoving)
    {
        if (strategy.Preposition.IsEnabled())
        {
            if (World.Client.CountdownRemaining == null || primaryTarget == null)
                return;

            var distance = 0f; // WAY too close for ulti bosses, this should force me to add the bosses to the enemy behavior file :)
            if (EnemyBehavior.TryGet(primaryTarget.OID, out var bh) && bh.AggroDistance is { } dist)
                distance = dist;

            // aggro distance recorded by the Distance plugin (which we are borrowing here) is from player center to boss edge
            var destination = primaryTarget.Position + primaryTarget.DirectionTo(Player) * (distance + primaryTarget.HitboxRadius + AggroExtraDistance);
            Hints.AddDestinationGoal(destination, Player.Position, 1);
        }

        if (strategy.WallOnDeath.IsEnabled() && Bossmods.ActiveModule is { Arena.Center: var center })
        {
            if (World.Party.WithoutSlot(true).Any(p => p.Type == ActorType.Player && p.IsDead))
            {
                Hints.ForcedMovement = -Player.DirectionTo(center).ToVec3();
                Hints.MaxCastTime = 0;
            }
        }
    }
}
