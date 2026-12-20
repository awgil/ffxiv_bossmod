namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1Throttle(BossModule module) : Components.CleanseHint(module, (uint)SID.Throttle, hint: "Cleanse throttles!")
{
    public bool Applied { get; private set; }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        base.OnStatusGain(actor, status);

        if ((SID)status.ID == SID.Throttle)
            Applied = true;
    }
}
