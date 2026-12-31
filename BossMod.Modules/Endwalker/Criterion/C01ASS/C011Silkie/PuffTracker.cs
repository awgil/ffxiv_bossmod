namespace BossMod.Endwalker.Criterion.C01ASS.C011Silkie;

class PuffTracker(BossModule module) : BossComponent(module)
{
    public List<Actor> BracingPuffs = [];
    public List<Actor> ChillingPuffs = [];
    public List<Actor> FizzlingPuffs = [];
    public List<Actor> WashedPuffs = [];
    private readonly HashSet<Actor> _spent = [];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        Arena.Actors(BracingPuffs, 0xff80ff80, true);
        Arena.Actors(ChillingPuffs, 0xffff8040, true);
        Arena.Actors(FizzlingPuffs, 0xff40c0c0, true);
        Arena.Actors(WashedPuffs, ArenaColor.Object, true);
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.BracingSudsPuff:
                BracingPuffs.Add(actor);
                ChillingPuffs.Remove(actor);
                FizzlingPuffs.Remove(actor);
                break;
            case SID.ChillingSudsPuff:
                BracingPuffs.Remove(actor);
                ChillingPuffs.Add(actor);
                FizzlingPuffs.Remove(actor);
                break;
            case SID.FizzlingSudsPuff:
                BracingPuffs.Remove(actor);
                ChillingPuffs.Remove(actor);
                FizzlingPuffs.Add(actor);
                break;
            default:
                return;
        }
        WashedPuffs.Remove(actor);
        _spent.Remove(actor);
    }

    public override void OnStatusLose(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.BracingSudsPuff:
                BracingPuffs.Remove(actor);
                break;
            case SID.ChillingSudsPuff:
                ChillingPuffs.Remove(actor);
                break;
            case SID.FizzlingSudsPuff:
                FizzlingPuffs.Remove(actor);
                break;
            default:
                return;
        }
        if (!_spent.Contains(actor) && !BracingPuffs.Contains(actor) && !ChillingPuffs.Contains(actor) && !FizzlingPuffs.Contains(actor))
            WashedPuffs.Add(actor);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.NSoapingSpreePuff or AID.SSoapingSpreePuff)
            _spent.Add(caster);
    }
}
