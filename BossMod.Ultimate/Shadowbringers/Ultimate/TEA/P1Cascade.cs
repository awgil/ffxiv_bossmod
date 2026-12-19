namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1LiquidRage(BossModule module) : Components.Voidzone(module, 7.6f, OID.LiquidRage)
{
    // angle from center to middle puddle, pf convention
    public Angle RelativeSouth { get; private set; }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        Arena.Actors(Module.Enemies(OID.Embolus), ArenaColor.Object, true);
    }

    public override void OnActorCreated(Actor actor)
    {
        base.OnActorCreated(actor);

        if (Sources.Count == 3 && (OID)actor.OID == OID.LiquidRage)
            RelativeSouth = (SourceActors.PositionCentroid() - Arena.Center).ToAngle();
    }
}
