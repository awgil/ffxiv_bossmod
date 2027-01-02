namespace BossMod.Shadowbringers.Ultimate.TEA;

class P4FinalWordDebuffs(BossModule module) : P4ForcedMarchDebuffs(module)
{
    protected override WDir SafeSpotDirection(int slot) => Debuffs[slot] switch
    {
        Debuff.LightBeacon => new(0, -15), // N
        Debuff.DarkBeacon => new(0, 13), // S
        _ => new(0, 10), // slightly N of dark beacon
    };

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.FinalWordContactProhibition:
                AssignDebuff(actor, Debuff.LightFollow);
                break;
            case SID.FinalWordContactRegulation:
                AssignDebuff(actor, Debuff.LightBeacon);
                LightBeacon = actor;
                break;
            case SID.FinalWordEscapeProhibition:
                AssignDebuff(actor, Debuff.DarkFollow);
                SafeSpotDeadline = status.ExpireAt;
                break;
            case SID.FinalWordEscapeDetection:
                AssignDebuff(actor, Debuff.DarkBeacon);
                DarkBeacon = actor;
                break;
            case SID.ContactProhibitionOrdained:
            case SID.ContactRegulationOrdained:
            case SID.EscapeProhibitionOrdained:
            case SID.EscapeDetectionOrdained:
                Done = true;
                break;
        }
    }

    private void AssignDebuff(Actor actor, Debuff debuff)
    {
        if (Raid.TryFindSlot(actor, out var slot))
            Debuffs[slot] = debuff;
    }
}

class P4FinalWordStillnessMotion(BossModule module) : Components.StayMove(module)
{
    private Requirement _first;
    public int NumApplications;
    private DateTime _lastApplication;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (_first != Requirement.None)
            return; // we've already seen first cast, so we no longer care - we assume stillness is always followed by motion and vice versa

        var req = (AID)spell.Action.ID switch
        {
            AID.OrdainedMotion => Requirement.Move,
            AID.OrdainedStillness => Requirement.Stay,
            _ => Requirement.None
        };
        if (req != Requirement.None)
        {
            _first = req;
            Array.Fill(PlayerStates, new(req, Module.CastFinishAt(spell, -TEA.EstimatedStillnessSnapshot)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.OrdainedMotionSuccess or AID.OrdainedMotionFail or AID.OrdainedStillnessSuccess or AID.OrdainedStillnessFail)
        {
            if (_lastApplication.AddSeconds(0.5f) < WorldState.CurrentTime)
            {
                NumApplications++;
                _lastApplication = WorldState.CurrentTime;
            }
            if (Raid.TryFindSlot(spell.MainTargetID, out var slot))
            {
                PlayerStates[slot] = PlayerStates[slot].Requirement != _first ? default : new(_first == Requirement.Move ? Requirement.Stay : Requirement.Move, WorldState.FutureTime(11 - TEA.EstimatedStillnessSnapshot));
            }
        }
    }
}
