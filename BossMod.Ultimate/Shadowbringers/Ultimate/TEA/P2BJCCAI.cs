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
        Water1,
        BeforeEnum,
        Enum,
        Pass2,
        IdleEnd,
    }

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

            switch (assignment)
            {
                case Assignment.MT:
                    hints.AddDestinationForced(Arena.Center + ChakramMeleeNorth.ToDirection() * 16, actor.Position, NextDeadline);
                    break;
                case Assignment.M1:
                    hints.AddDestinationForced(Arena.Center + (ChakramMeleeNorth + 10.Degrees()).ToDirection() * 15, actor.Position, NextDeadline);
                    break;
                case Assignment.M2:
                    hints.AddDestinationForced(Arena.Center + (ChakramMeleeNorth - 10.Degrees()).ToDirection() * 15, actor.Position, NextDeadline);
                    break;
                default:
                    hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 15), NextDeadline);
                    hints.AddForbiddenZone(ShapeDistance.Cone(Arena.Center, 100, ChakramMeleeNorth, ChakramMeleeSafeZoneHalfAngle), NextDeadline);
                    break;
            }
        }

        if (CurrentState == State.Photon)
            hints.AddDestinationForced(Arena.Center + clockSpot.ToDirection() * 4, actor.Position, DateTime.MaxValue);

        if (CurrentState == State.Water1)
        {
            WPos positionForStack;

            // water 1 has somewhat strict positioning for the stackers, since they need to get into position for enumeration immediately after
            switch (assignment)
            {
                default: return;
                case Assignment.R1:
                    positionForStack = new(85, 104.5f);
                    break;
                case Assignment.R2:
                    positionForStack = new(90, 104.5f);
                    break;
                case Assignment.H1:
                    positionForStack = new(88, 96);
                    break;
                case Assignment.H2:
                    positionForStack = new(91, 100);
                    break;
            }

            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(positionForStack, 1), DateTime.MaxValue);

            if (assignment == Assignment.R1 && actor.FindStatus(SID.CompressedLightning) != null)
                hints.AddForbiddenZone(ShapeDistance.Cone(Arena.Center, 100, -135.Degrees(), 10.Degrees()));
        }

        if (CurrentState == State.BeforeEnum)
        {
            WPos enumPreposition;

            switch (assignment)
            {
                default: return;
                case Assignment.M1:
                    enumPreposition = new(96, 95);
                    break;
                case Assignment.M2:
                    enumPreposition = new(100, 95);
                    break;
                case Assignment.R2:
                    enumPreposition = new(104, 95);
                    break;
                case Assignment.H1:
                    enumPreposition = new(98, 98);
                    break;
                case Assignment.H2:
                    enumPreposition = new(102, 98);
                    break;

                case Assignment.OT:
                    enumPreposition = new(97, 117);
                    break;
                case Assignment.R1:
                    enumPreposition = new(103, 117);
                    break;
            }

            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(enumPreposition, 1), DateTime.MaxValue);

            // hack-ish: if a melee is hitting CC, they should wait until the healers are in position before they move to their enum spot, otherwise accidental passes are very easy as both parties cross arena center
            // usually melees are hitting BJ, in which case there's no real danger
            if (assignment is Assignment.M1 or Assignment.M2 && actor.Position.Z > 100)
            {
                foreach (var p in Raid.WithoutSlot().Where(a => a.Role == Role.Healer))
                    hints.AddForbiddenZone(ShapeDistance.Rect(p.Position, p.Position + new WDir(100, 0), 1));
            }
        }

        if (CurrentState == State.Pass2)
        {
            // OT move near center of arena so R1 can pass easily
            if (assignment == Assignment.OT)
                hints.AddDestinationGoal(new(100, 104), actor.Position, 1);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        // Arena.AddCone(Arena.Center, 16, ChakramMeleeNorth, ChakramMeleeSafeZoneHalfAngle, 0xFF0FF0FF);
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (CurrentState == State.NisiAssign && status.ID == (uint)SID.FinalDecreeNisiAlpha)
            CurrentState++;
    }

    readonly ArcList ChakramSafetyList = new(new(100, 100), 16);
    Angle ChakramMeleeNorth;
    static readonly Angle ChakramMeleeSafeZoneHalfAngle = 20.Degrees();

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EyeOfTheChakram)
        {
            ChakramSafetyList.ForbidInfiniteRect(caster.Position, spell.Rotation, 3);
            var min = 180.Degrees();
            var max = min;
            while (min + ChakramMeleeSafeZoneHalfAngle * 2 > max)
                (min, max) = ChakramSafetyList.NextAllowed(min, false);

            if ((max - ChakramMeleeSafeZoneHalfAngle).Deg < 180)
                ChakramMeleeNorth = max - ChakramMeleeSafeZoneHalfAngle;
            else if ((min + ChakramMeleeSafeZoneHalfAngle).Deg > 180)
                ChakramMeleeNorth = min + ChakramMeleeSafeZoneHalfAngle;
            else
                ChakramMeleeNorth = 180.Degrees();

            if (CurrentState == State.ChakramBait)
            {
                NextDeadline = WorldState.FutureTime(5.3f); // when Hawk Blaster is baited
                CurrentState++;
            }
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID.Enumeration && CurrentState == State.BeforeEnum)
            CurrentState++;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.EyeOfTheChakram && CurrentState == State.BlasterBait)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.PhotonAOE && CurrentState == State.Photon)
            CurrentState++;

        if ((AID)spell.Action.ID is AID.CrashingThunder or AID.CrashingWave && CurrentState == State.Water1)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.Enumeration && CurrentState == State.Enum)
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

            case State.Water1:
                BossPosition.DesiredCC = (Arena.Center + new WDir(0, 10), 0.Degrees());
                BossPosition.DesiredBJ = (Arena.Center - new WDir(0, 10), 180.Degrees());
                break;

            case State.Enum:
                BossPosition.DesiredCC = default;
                break;
        }
    }
}
