namespace BossMod.Components;

public class CleanseHint(BossModule module, uint statusId, Enum? action = default, string hint = "Cleanse!", int minStacks = 0, bool includeAlliance = false) : CastHint(module, action, "Prepare to cleanse!")
{
    readonly List<(int Slot, Actor Actor, DateTime Deadline)> Targets = [];

    private IEnumerable<(int Slot, Actor Actor, DateTime Deadline)> ActiveTargets(int slot) => Targets.Where(a => a.Actor.PendingDispels.Count == 0 && (includeAlliance || Raid.Members[slot].Alliance == Raid.Members[a.Slot].Alliance));

    public override void AddGlobalHints(GlobalHints hints) { }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == statusId && status.Extra >= minStacks && Raid.TryFindSlot(actor, out var slot))
        {
            Targets.RemoveAll(t => t.Slot == slot);
            Targets.Add((slot, actor, status.ExpireAt));
        }
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == statusId && Raid.TryFindSlot(actor, out var slot))
            Targets.RemoveAll(t => t.Slot == slot);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var t in ActiveTargets(slot))
            hints.SetCleanseDeadline(t.Slot, t.Deadline);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active && actor.Class.CanEsuna())
            hints.Add(Hint, false);
        if (ActiveTargets(slot).Any() && actor.Class.CanEsuna())
            hints.Add(hint);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => pc.Class.CanEsuna() && ActiveTargets(pcSlot).Any(t => t.Slot == playerSlot) ? PlayerPriority.Danger : PlayerPriority.Irrelevant;
}

public class DispelHint(BossModule module, uint statusID, Enum? action = default, bool includeTargetName = false) : CastHint(module, action, "Prepare to dispel!")
{
    private readonly List<Actor> Targets = [];

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var t in Targets)
            if (t.PendingDispels.Count == 0 && hints.FindEnemy(t) is { } target)
                target.ShouldBeDispelled = true;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Targets.FirstOrDefault() is { } target)
        {
            if (includeTargetName)
                hints.Add($"Dispel {target.Name}!");
            else
                hints.Add("Dispel!");
        }
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == statusID)
            Targets.Add(actor);
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == statusID)
            Targets.Remove(actor);
    }
}

public class DoomHint(BossModule module, uint statusId, Enum? aid = null, string hint = "Heal!", bool includeAlliance = false) : CastHint(module, aid, "Prepare to heal!")
{
    readonly List<(int Slot, Actor Actor, DateTime Deadline)> Targets = [];

    private IEnumerable<(int Slot, Actor Actor, DateTime Deadline)> ActiveTargets => Targets.Where(a => a.Actor.PendingHPRaw < a.Actor.HPMP.MaxHP);

    public override void AddGlobalHints(GlobalHints hints) { }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == statusId && Raid.TryFindSlot(actor, out var slot))
        {
            if (!includeAlliance && slot is >= PartyState.MaxPartySize and < PartyState.MaxAllianceSize)
                return;

            Targets.RemoveAll(t => t.Slot == slot);
            Targets.Add((slot, actor, status.ExpireAt));
        }
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == statusId && Raid.TryFindSlot(actor, out var slot))
            Targets.RemoveAll(t => t.Slot == slot);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var t in ActiveTargets)
            hints.SetDoomDeadline(t.Slot, t.Deadline);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active && actor.Role == Role.Healer)
            hints.Add(Hint, false);
        if (ActiveTargets.Any() && actor.Role == Role.Healer)
            hints.Add(hint);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => pc.Role == Role.Healer && ActiveTargets.Any(t => t.Slot == playerSlot) ? PlayerPriority.Danger : PlayerPriority.Irrelevant;
}
