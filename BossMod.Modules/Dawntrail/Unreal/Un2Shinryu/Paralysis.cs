namespace BossMod.Dawntrail.Unreal.Un2Shinryu;

class Paralysis : Components.CleanseHint
{
    public Paralysis(BossModule module) : base(module, (uint)SID.Paralysis)
    {
        KeepOnPhaseChange = true;
    }
}
