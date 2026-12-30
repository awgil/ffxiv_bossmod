using Lumina.Excel.Sheets;
using System.Collections.Frozen;

namespace BossMod;

// classification of status effects that prevent player from using some or all actions
public static class StatusRestrictions
{
    // these don't have anything in sheets that would distinguish them from other statuses
    private static readonly FrozenSet<uint> _extraLocks = new uint[]
    {
        404, 4376, // Transporting
        1113, 1284, 1462, // Out of the Action
    }.ToFrozenSet();

    private const byte ParamEffectTransform = 2; // status extra is a row id in Transformation sheet

    private readonly record struct Restriction(bool Transform, bool Lock, ActionCategory Category);

    private static readonly Lazy<FrozenDictionary<uint, Restriction>> _restrictions = new(() => Service.LuminaSheet<Status>()
        .Select(s => (s.RowId, Restriction: new Restriction(s.ParamEffect == ParamEffectTransform, s.LockActions || s.LockControl || _extraLocks.Contains(s.RowId), LockedCategory(s))))
        .Where(s => s.Restriction != default)
        .ToFrozenDictionary(s => s.RowId, s => s.Restriction));

    private static ActionCategory LockedCategory(Status status) => status.HitEffect.RowId switch
    {
        7 => ActionCategory.Spell, // Silence
        14 => ActionCategory.Weaponskill, // Pacification
        15 => ActionCategory.Ability, // Amnesia
        _ => ActionCategory.None
    };

    // player's actions are replaced by a different set (which could be empty); this includes role-playing in solo duties
    public static bool IsTransform(ActorStatus status) => _restrictions.Value.GetValueOrDefault(status.ID).Transform;
    public static bool IsTransformed(Actor actor) => actor.Statuses.Any(s => s.ID != 0 && IsTransform(s));

    // player can't use any actions (stun, sleep, etc)
    public static bool IsLocked(Actor actor) => actor.Statuses.Any(s => s.ID != 0 && _restrictions.Value.GetValueOrDefault(s.ID).Lock);

    // player can't use actions of specific categories
    public static BitMask LockedCategories(Actor actor)
    {
        BitMask res = default;
        foreach (var s in actor.Statuses)
            if (s.ID != 0 && _restrictions.Value.GetValueOrDefault(s.ID).Category is var category && category != ActionCategory.None)
                res.Set((int)category);
        return res;
    }
}
