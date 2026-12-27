namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1Cascade(BossModule module) : Components.RaidwideCast(module, AID.Cascade);

class P1LiquidRage(BossModule module) : Components.Voidzone(module, 7.6f, OID.LiquidRage)
{
    public bool Spawned;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        Arena.Actors(Module.Enemies(OID.Embolus), ArenaColor.Object, true);
    }

    public override void OnActorCreated(Actor actor)
    {
        base.OnActorCreated(actor);

        if ((OID)actor.OID == OID.LiquidRage)
            Spawned = true;
    }
}
