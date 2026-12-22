using static BossMod.PartyRolesConfig;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2BJCCAI(BossModule module) : Components.StateMachineComponent<P2BJCCAI.State>(module)
{
    public enum State
    {
        Idle,
        NisiAssign,
        ChakramBait,
        BlasterBait,
        Photon,
        Slipstream,
        IdleEnd,
    }

    private bool ChakramNorthSouth;
    DateTime NextDeadline;

    private readonly P2BossPositioning BossPosition = module.FindComponent<P2BossPositioning>()!;

    public override void AddAIHints(int slot, Actor actor, Assignment assignment, AIHints hints)
    {
        // note that M1/M2 are swapped here from what the naur raidplan uses
        var clockSpot = assignment switch
        {
            Assignment.MT => 180.Degrees(),
            Assignment.OT => 0.Degrees(),
            Assignment.H1 => -90.Degrees(),
            Assignment.H2 => 90.Degrees(),
            Assignment.M1 => -135.Degrees(),
            Assignment.M2 => 135.Degrees(),
            Assignment.R1 => -45.Degrees(),
            Assignment.R2 => 45.Degrees(),
            _ => default
        };

        if (CurrentState is >= State.NisiAssign and < State.BlasterBait)
        {
            // tanks naturally stay n/s due to pulling bosses
            if (assignment is not (Assignment.MT or Assignment.OT))
                hints.AddDestinationForced(Arena.Center + clockSpot.ToDirection() * 4, actor.Position, DateTime.MaxValue);
        }

        if (CurrentState == State.BlasterBait)
        {
            hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 15), NextDeadline);

            if (assignment == Assignment.MT)
                hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Arena.Center + (ChakramNorthSouth ? 135.Degrees() : 180.Degrees()).ToDirection() * 18, 2), NextDeadline);
            else if (assignment is Assignment.M1 or Assignment.M2)
                hints.AddForbiddenZone(ShapeDistance.InvertedCone(Arena.Center, 100, ChakramNorthSouth ? 135.Degrees() : 180.Degrees(), 30.Degrees()), NextDeadline);
        }

        if (CurrentState == State.Photon)
        {
            if (assignment == Assignment.MT)
                // MT should be allowed to pull boss back near mid so melees can reach it
                hints.AddDestinationGoal(Arena.Center + clockSpot.ToDirection() * 4, actor.Position, 1);
            else
                hints.AddDestinationForced(Arena.Center + clockSpot.ToDirection() * 4, actor.Position, DateTime.MaxValue);
        }

        if (CurrentState == State.Slipstream)
        {
        }
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (CurrentState == State.NisiAssign && status.ID == (uint)SID.FinalDecreeNisiAlpha)
            CurrentState++;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EyeOfTheChakram && CurrentState == State.ChakramBait)
        {
            ChakramNorthSouth = caster.Position.InRect(Arena.Center, default(Angle), 100, 100, 5);
            NextDeadline = WorldState.FutureTime(5.3f); // when Hawk Blaster is baited
            CurrentState++;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.EyeOfTheChakram && CurrentState == State.BlasterBait)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.PhotonAOE && CurrentState == State.Photon)
            CurrentState++;
    }

    public override void Update()
    {
        if (CurrentState == State.Idle && Module.Enemies(OID.BruteJustice).Any(b => b.IsTargetable) && Module.Enemies(OID.CruiseChaser).Any(b => b.IsTargetable))
            CurrentState++;
    }

    protected override void OnStateChange(State prevState)
    {
        switch (CurrentState)
        {
            case State.BlasterBait:
                BossPosition.DesiredBJ = default;
                BossPosition.DesiredCC = default;
                break;

            case State.Photon:
                BossPosition.DesiredBJ = (Arena.Center - new WDir(0, 8), null);
                break;

            case State.Slipstream:
                BossPosition.DesiredCC = (Arena.Center + new WDir(0, 10), 0.Degrees());
                BossPosition.DesiredBJ = (Arena.Center - new WDir(0, 10), 180.Degrees());
                break;
        }
    }
}
