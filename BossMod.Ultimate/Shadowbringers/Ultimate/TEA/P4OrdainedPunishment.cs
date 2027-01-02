namespace BossMod.Shadowbringers.Ultimate.TEA;

class P4OrdainedCapitalPunishment(BossModule module) : Components.GenericSharedTankbuster(module, AID.OrdainedCapitalPunishmentAOE, 4)
{
    public override void Update()
    {
        Target = Source != null ? WorldState.Actors.Find(Source.TargetID) : null;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.OrdainedCapitalPunishment)
        {
            Source = caster;
            Activation = Module.CastFinishAt(spell, 3.1f);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Target == null)
            return;

        if (actor == Target)
            hints.AddDestinationForced(new(100, 89), actor.Position, Activation);
        else if (actor.Role == Role.Tank && !IsInvulnerableAt(Target, Activation))
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(new(100, 89), 4), Activation);
        else
            hints.AddForbiddenZone(ShapeDistance.Circle(new(100, 89), 5), Activation);
    }
}

// TODO: dedicated tankbuster component with tankswap hint
class P4OrdainedPunishment(BossModule module) : Components.StrictSpreadFromCastTargets(module, AID.OrdainedPunishment, 5)
{
    public override (WPos, float)? GetSpreadDestination(int order, Actor target) => (new(100, 89), 0);
}
