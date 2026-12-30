namespace BossMod.Components;

abstract class StateMachineComponent<S>(BossModule module) : BossComponent(module) where S : struct, Enum
{
    public S CurrentState
    {
        get;
        protected set
        {
            var prev = field;
            field = value;
            OnStateChange(prev);
        }
    }

#if DEBUG
    public override void AddGlobalHints(GlobalHints hints)
    {
        hints.Add($"Current state: {CurrentState}");
    }
#endif

    protected abstract void OnStateChange(S prevState);
}
