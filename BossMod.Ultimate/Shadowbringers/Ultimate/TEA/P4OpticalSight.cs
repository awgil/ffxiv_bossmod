using Lumina.Excel.Sheets;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P4OpticalSight(BossModule module) : Components.StrictUniformStackSpread(module, 6, 6, 4)
{
    public override (WPos, float)? GetSpreadDestination(int order, Actor target)
    {
        if (AssignmentForActor(target) == PartyRolesConfig.Assignment.H1)
            return (Module.Center, 0);

        return ((45 * order).Degrees().ToDirection() * 10 + Module.Center, 0);
    }

    public override (WPos, float)? GetStackDestination(int order, Actor target)
    {
        return (new(order == 0 ? 92 : 108, 100), 0);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch ((IconID)iconID)
        {
            case IconID.OpticalSightSpread:
                AddSpread(actor, WorldState.FutureTime(5.1f));
                Spreads.SortBy(s => s.Target.InstanceID);
                break;
            case IconID.OpticalSightStack:
                AddStack(actor, WorldState.FutureTime(5.1f));
                AssignStacksAI();
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.IndividualReprobation:
                Spreads.RemoveAll(s => s.Target.InstanceID == spell.MainTargetID);
                break;
            case AID.CollectiveReprobation:
                Stacks.RemoveAll(s => s.Target.InstanceID == spell.MainTargetID);
                break;
        }
    }

    void AssignStacksAI()
    {
        Stacks.SortBy(s => s.Target.InstanceID);

        var fills = Raid.WithSlot(true).WhereActor(a => !IsStackTarget(a)).OrderBy(a => a.Item2.InstanceID).ToList();

        foreach (ref var stack in Stacks.AsSpan())
        {
            var allowed = BitMask.Build(Raid.FindSlot(stack.Target.InstanceID));
            allowed |= fills.Take(3).Mask();
            fills.RemoveRange(0, 3);
            stack.ForbiddenForAI = ~allowed;
        }
    }
}
