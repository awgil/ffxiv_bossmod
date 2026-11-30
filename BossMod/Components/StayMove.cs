namespace BossMod.Components;

// component for mechanics that either require players to move or stay still
// priorities can be used to simplify implementation when e.g. status changes at different stages of the mechanic (eg if prep status is replaced with pyretic, we want to allow them to happen in any sequence)
public class StayMove(BossModule module, float maxTimeToShowHint = float.PositiveInfinity) : BossComponent(module)
{
    [Flags]
    public enum Requirement
    {
        None,
        NoMove = 1 << 0,
        NoActions = 1 << 1,
        Move = 1 << 2,

        Stay = NoMove | NoActions,
    }
    public record struct PlayerState(Requirement Requirement, DateTime Activation, int Priority = 0);

    public readonly PlayerState[] PlayerStates = new PlayerState[PartyState.MaxAllies];
    public float MaxTimeToShowHint = maxTimeToShowHint;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var (req, activation, _) = PlayerStates[slot];
        var showHint = float.IsInfinity(MaxTimeToShowHint) || activation <= WorldState.FutureTime(MaxTimeToShowHint);

        if (req.HasFlag(Requirement.NoMove) && showHint)
            hints.Add("Stop moving!", actor.PosRot.XYZ() != actor.PrevPosRot.XYZ());

        if (req.HasFlag(Requirement.NoActions) && showHint)
            hints.Add("Stop attacking!", actor.CastInfo != null);

        if (req.HasFlag(Requirement.Move) && showHint)
            hints.Add("Move!", actor.PosRot.XYZ() == actor.PrevPosRot.XYZ());
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var (req, activation, _) = PlayerStates[slot];
        if (activation == default)
            return;

        var mode = AIHints.SpecialMode.Normal;
        if (req.HasFlag(Requirement.NoActions))
            mode |= AIHints.SpecialMode.NoActions;
        if (req.HasFlag(Requirement.NoMove))
            mode |= AIHints.SpecialMode.NoMovement;
        if (req.HasFlag(Requirement.Move))
            mode |= AIHints.SpecialMode.MustMove;

        hints.AddSpecialMode(mode, activation);
    }

    // update player state, if current priority is same or lower
    protected void SetState(int slot, PlayerState state)
    {
        if (slot >= 0 && PlayerStates[slot].Priority <= state.Priority)
            PlayerStates[slot] = state;
    }

    protected void ClearState(int slot, int priority = int.MaxValue)
    {
        if (slot >= 0 && PlayerStates[slot].Priority <= priority)
            PlayerStates[slot] = default;
    }
}
