using BossMod.Autorotation;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class Multibox(RotationModuleManager manager, Actor player) : RotationModule(manager, player)
{
    public static RotationModuleDefinition Definition()
    {
        return new RotationModuleDefinition("Auto-TEA", "Auto-food, auto-wall, prepull position", "AI", "xan", RotationModuleQuality.WIP, new(~0ul), 80, 80, RelatedBossModule: typeof(TEA));
    }

    //private readonly PartyRolesConfig partyRolesConfig = Service.Config.Get<PartyRolesConfig>();

    public override void Execute(StrategyValues strategy, ref Actor? primaryTarget, float estimatedAnimLockDelay, bool isMoving)
    {
        if (World.Party.WithoutSlot(includeDead: true).Any(p => p.IsDead) && Bossmods.ActiveModule!.StateMachine.ActivePhaseIndex < 2)
        {
            Hints.ForcedMovement = -Player.DirectionTo(new WPos(100, 100)).ToVec3();
            Hints.MaxCastTime = 0;
        }

        //var playerAssignment = partyRolesConfig[World.Party.Members[0].ContentId];

        if (!Player.InCombat && World.Client.CountdownRemaining > 0)
        {
            if (!(Player.FindStatus(48, DateTime.MaxValue)?.ExpireAt > World.FutureTime(1020)))
            {
                Hints.ActionsToExecute.Push(Player.Class == Class.MNK ? ActionDefinitions.IDNachos : ActionDefinitions.IDPopcorn, Player, ActionQueue.Priority.High);
            }

            if (primaryTarget != null)
            {
                var destination = primaryTarget.Position + primaryTarget.DirectionTo(Player) * (14 + primaryTarget.HitboxRadius + 0.5f);

                Hints.GoalZones.AddSimple(ShapeDistance.PrecisePosition(destination, new(0, 1), 0.5f, Player.Position, 0.1f).Inverted().Discretize(), 5);
            }
        }
    }
}
