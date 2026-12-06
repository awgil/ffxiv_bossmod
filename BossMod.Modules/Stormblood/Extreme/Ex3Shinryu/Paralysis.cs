namespace BossMod.Stormblood.Extreme.Ex3Shinryu;

class Paralysis : Components.CleanseHint
{
    public Paralysis(BossModule module) : base(module, (uint)SID.Paralysis)
    {
        KeepOnPhaseChange = true;
    }
}
