namespace BossMod.Shadowbringers.Ultimate.TEA;

class P3AlexPrimeAI(BossModule module) : Components.StateMachineComponent<P3AlexPrimeAI.State>(module)
{
    // private readonly P34BossPositioning BossPosition = module.FindComponent<P34BossPositioning>()!;
    // private readonly PartyPositioning PartyPosition = module.FindComponent<PartyPositioning>()!;

    public enum State
    {
        Start,
        End
    }

    protected override void OnStateChange(State prevState)
    {
    }
}

class P3TrueHeart(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (hints.FindEnemy(Module.Enemies(OID.TrueHeart).FirstOrDefault()) is { } th)
        {
            th.Priority = AIHints.Enemy.PriorityPointless;
            th.ShouldBeTargeted = true;
        }
    }
}
