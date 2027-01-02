namespace BossMod.Endwalker.Criterion.C01ASS.C012Gladiator;

class SculptorsPassion(BossModule module, AID aid) : Components.GenericWildCharge(module, 4, aid, 60)
{
    private const float _tankDistance = 6;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (Source == null)
            return;

        if (PlayerRoles[slot] == PlayerRole.Share)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Source.Position, _tankDistance), Activation);
        else if (Raid.WithSlot().Any(p => PlayerRoles[p.Item1] == PlayerRole.Share))
            hints.AddForbiddenZone(ShapeDistance.Circle(Source.Position, _tankDistance + 2), Activation);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.SculptorsPassionTargetSelection)
        {
            Source = Module.PrimaryActor;
            Activation = WorldState.FutureTime(5.3f);
            foreach (var (slot, player) in Raid.WithSlot(true))
                PlayerRoles[slot] = player.InstanceID == spell.MainTargetID ? PlayerRole.Target : player.Role == Role.Tank ? PlayerRole.Share : PlayerRole.ShareNotFirst;
        }
    }
}
class NSculptorsPassion(BossModule module) : SculptorsPassion(module, AID.NSculptorsPassionAOE);
class SSculptorsPassion(BossModule module) : SculptorsPassion(module, AID.SSculptorsPassionAOE);
