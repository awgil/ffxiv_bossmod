namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1Drainage(BossModule module) : Components.TankbusterTether(module, AID.DrainageP1, (uint)TetherID.Drainage, 6, 7.1f)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (TetheredPlayers[slot])
        {
            var relSouth = Module.FindComponent<P1LivingLiquidAI>()?.RelativeSouth ?? default;

            var (safeAngle, distance) = assignment switch
            {
                PartyRolesConfig.Assignment.MT => (-45.Degrees(), 5),
                PartyRolesConfig.Assignment.OT => (45.Degrees(), 4.17f),
                _ => default
            };

            if (distance > 0)
                hints.AddForbiddenZone(ShapeDistance.PrecisePosition(Arena.Center + (relSouth + safeAngle).ToDirection() * distance, new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), Activation);
        }
        else if (TetheredPlayers.Any())
        {
            foreach (var (_, p) in Raid.WithSlot().IncludedInMask(TetheredPlayers))
                hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, Radius), Activation);
        }
    }
}
