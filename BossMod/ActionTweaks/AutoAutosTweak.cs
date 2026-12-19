namespace BossMod;

// This tweak controls auto attacks to prevent early pulls and to enable them asap when pulling, changing targets or starting casts.
public sealed class AutoAutosTweak(WorldState ws, AIHints hints)
{
    private readonly ActionTweaksConfig _config = Service.Config.Get<ActionTweaksConfig>();
    private bool _lastActionDisabledAutos;

    public const float PrePullThreshold = 0.5f; // effect result delay for autos

    public bool Enabled => _config.AutoAutos2;

    public bool ShouldPreventAutoActivation(uint spellId)
    {
        var actionData = Service.LuminaRow<Lumina.Excel.Sheets.Action>(spellId);
        _lastActionDisabledAutos = actionData?.AutoAttackBehaviour is 3 or 6 or 7;
        return Enabled && ws.Client.CountdownRemaining > PrePullThreshold && !(ws.Party.Player()?.InCombat ?? false);
    }

    public bool GetDesiredState(bool currentState, ulong targetId)
    {
        if (!Enabled || _lastActionDisabledAutos)
            return currentState;

        var player = ws.Party.Player();
        if (player == null || player.IsDead || player.Statuses.Any(s => s.ID is 418 or 2648)) // transcendent
            return currentState;

        var target = ws.Actors.Find(targetId);
        if (target == null || target.IsAlly)
            return currentState;

        if (_config.AutoPyretic && hints.ImminentSpecialMode.mode.HasFlag(AIHints.SpecialMode.NoActions) && hints.ImminentSpecialMode.activation < ws.FutureTime(_config.PyreticThreshold))
            return false; // pyretic => disable autos

        // explicitly requested
        if (hints.WantDisableAutos)
            return false;

        var enemy = hints.FindEnemy(target);

        if (enemy?.Priority == AIHints.Enemy.PriorityForbidden || enemy?.Spikes == true)
            return false;

        return player.InCombat || ws.Client.CountdownRemaining <= PrePullThreshold; // no reason not to enable autos!
    }
}
