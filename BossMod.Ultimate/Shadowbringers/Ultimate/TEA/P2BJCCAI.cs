using static BossMod.PartyRolesConfig;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2BJCCAI : Components.StateMachineComponent<P2BJCCAI.State>
{
    public enum State
    {
        Idle,
        Spawn,
        NisiAssign,
        ChakramBait,
        BlasterBait,
        Photon,
        Water1,
        MissileBait,
        EnumAssign,
        EnumResolve,
        Water2,
        Flare,
        Shield,
        Water3,
        Propeller,
        Gavel,
        DoubleRocketPunch,
        End,
    }

    DateTime NextDeadline;

    private readonly P2BossPositioning BossPosition;
    private readonly Assignment[] AssignmentsPerSlot;
    private readonly int[] SlotsPerAssignment;
    bool PassForced;
    private P2Nisi? Nisi;

    public P2BJCCAI(BossModule module) : base(module)
    {
        var partyRolesConfig = Service.Config.Get<PartyRolesConfig>();

        BossPosition = module.FindComponent<P2BossPositioning>()!;

        AssignmentsPerSlot = partyRolesConfig.AssignmentsPerSlot(module.WorldState.Party).OrUnassigned();
        SlotsPerAssignment = partyRolesConfig.SlotsPerAssignment(module.WorldState.Party);
        if (SlotsPerAssignment.Length == 0)
            SlotsPerAssignment = Utils.MakeArray(PartyState.MaxPartySize, -1);
    }

    readonly uint[] ColorCode = [0xFF0000FF, 0xFF0080FF, 0xFF00FFFF, 0xFF00FF80, 0xFF00FF00, 0xFF80FF00, 0xFFFFFF00, 0xFFFF8000];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (slot, player) in Raid.WithSlot(true))
        {
            if (GetNextDestination(slot, player, out var prio) is { } dest)
            {
                var label = AssignmentsPerSlot[slot].ToString();
                if (prio > 0)
                    label += string.Join("", Enumerable.Repeat("!", prio));
                else if (prio < 0)
                    label += string.Join("", Enumerable.Repeat("?", -prio));
                var color = ColorCode[slot];
                // Arena.AddCircle(player.Position, 0.5f, color);
                Arena.AddCircle(dest, 0.5f, color);
                Arena.AddLine(player.Position, dest, color);
                Arena.TextWorld(WPos.Lerp(player.Position, dest, 0.5f), label, color);
            }
        }
    }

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
            hints.AddDestinationForced(Arena.Center + clockSpot.ToDirection() * 4, actor.Position, DateTime.MaxValue);

        if (CurrentState == State.BlasterBait && assignment is not (Assignment.MT or Assignment.M1 or Assignment.M2))
            hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 15), NextDeadline);

        // for the remainder of the phase until judgment, all actors need to not only have a destination but also know where all of their party members intend to go - naive pathfinding will give us accidental passes
        if (CurrentState >= State.BlasterBait)
        {
            var myPartner = Nisi?.PassPartnerSlot(slot) ?? -1;
            var passNeeded = Nisi?.PassesPending == true;

            if (GetNextDestination(slot, actor, out var myPrio) is { } dest)
            {
                if (myPartner >= 0 && PassForced)
                    hints.AddDestinationForced(dest, actor.Position, DateTime.MaxValue);
                else
                    hints.AddDestinationGoal(dest, actor.Position, 5);

                // extra work to make sure paths don't cross during water 3 lineup
                if (CurrentState == State.Water3)
                {
                    var forceStraightLine = passNeeded
                        ? assignment.GetRole() is Role.Ranged or Role.Melee
                        : assignment.GetRole() is Role.Ranged or Role.Healer;

                    if (forceStraightLine)
                        hints.AddForbiddenZone(ShapeDistance.Rect(actor.Position, dest, 0).Grow(1).Inverted());
                }
            }

            foreach (var (pSlot, pActor) in Raid.WithSlot().Exclude(actor))
            {
                if (Nisi?.IsSameAndNotExpiring(slot, pSlot) == true || myPartner == pSlot)
                    continue;

                hints.AddForbiddenZone(ShapeDistance.Circle(pActor.Position, 1));

                var theirDest = GetNextDestination(pSlot, pActor, out var theirPrio);

                if (theirDest is { } dest2 && theirPrio > myPrio)
                    hints.AddForbiddenZone(ShapeDistance.Rect(pActor.Position, dest2, 0).Grow(1));
            }
        }
    }

    public WPos? GetNextDestination(int slot, Actor actor, out int movementPriority)
    {
        movementPriority = -1;

        if (Nisi == null)
            return null;

        var assignment = AssignmentsPerSlot[slot];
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

        if (CurrentState is >= State.NisiAssign and < State.BlasterBait or State.Photon)
            return clockSpot.ToDirection() * 4 + Arena.Center;

        if (CurrentState == State.BlasterBait)
        {
            switch (assignment)
            {
                case Assignment.MT:
                    movementPriority = 3;
                    return Arena.Center + ChakramMeleeNorth.ToDirection() * 16;
                case Assignment.M1:
                    movementPriority = 2;
                    return Arena.Center + (ChakramMeleeNorth + 10.Degrees()).ToDirection() * 15;
                case Assignment.M2:
                    movementPriority = 1;
                    return Arena.Center + (ChakramMeleeNorth - 10.Degrees()).ToDirection() * 15;
                default:
                    var spotAdj = clockSpot;
                    if (ChakramSafetyList.Forbidden.Contains(spotAdj.Rad))
                        spotAdj -= 22.5f.Degrees();
                    return Arena.Center + spotAdj.ToDirection() * 16;
            }
        }

        if (CurrentState == State.Water1)
        {
            if (Nisi.PassPartnerSlot(slot) >= 0 || Nisi.PassesPending)
                return (180 + Nisi.PairNumber[slot] * 90).Degrees().ToDirection() * 4 + Arena.Center;

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack)
            {
                WPos? destOverride = null;
                if (stack.WaterTarget == actor)
                    destOverride = new(86.25f, 100);

                if (stack.LightningTarget == actor)
                {
                    movementPriority = -2;
                    return new(105, 89);
                }

                switch (assignment)
                {
                    default: return null;
                    case Assignment.MT:
                        movementPriority = 8;
                        return new(100, 88);
                    case Assignment.OT:
                        movementPriority = 8;
                        return new(100, 111);
                    case Assignment.M1:
                        movementPriority = 8;
                        return new(96, 90);
                    case Assignment.M2:
                        movementPriority = 8;
                        return new(100, 97);
                    case Assignment.R1:
                        movementPriority = 6;
                        return new(85.5f, 104);
                    case Assignment.R2:
                        movementPriority = 2;
                        return new(92, 103.5f);
                    case Assignment.H1:
                        movementPriority = 7;
                        return destOverride ?? new(91, 96);
                    case Assignment.H2:
                        movementPriority = 1;
                        return destOverride ?? new(93, 100);
                }
            }
        }

        WPos enumM1 = new(96, 97);
        WPos enumM2 = new(98.5f, 97);
        WPos enumH1 = new(96, 100);
        WPos enumR1 = new(104, 97);
        WPos enumR2 = new(106.5f, 97);
        WPos enumH2 = new(106.5f, 100);

        if (CurrentState is State.MissileBait or State.EnumAssign)
        {
            int prioOverride = actor.FindStatus(SID.WaterResistanceDownP2, DateTime.MaxValue) != null ? -1 : 20;

            switch (assignment)
            {
                case Assignment.M1:
                    movementPriority = Math.Min(prioOverride, 1);
                    return enumM1;
                case Assignment.M2:
                    movementPriority = Math.Min(prioOverride, 2);
                    return enumM2;
                case Assignment.H1:
                    movementPriority = Math.Min(prioOverride, 5);
                    return enumH1;
                case Assignment.H2:
                    movementPriority = Math.Min(prioOverride, 4);
                    return enumH2;
                // case Assignment.R1: // goes south with OT
                case Assignment.R2:
                    movementPriority = Math.Min(prioOverride, 3);
                    return enumR2;
            }
        }

        if (CurrentState == State.MissileBait)
        {
            switch (assignment)
            {
                case Assignment.OT:
                    movementPriority = 1;
                    return new(97, 116.5f);
                case Assignment.R1:
                    movementPriority = -2;
                    return new(103, 116.5f);
            }
        }

        if (CurrentState == State.EnumAssign)
        {
            switch (assignment)
            {
                case Assignment.OT:
                    return new(97, 110.5f);
                case Assignment.R1:
                    return new(103, 110.5f);
            }
        }

        if (CurrentState == State.EnumResolve)
        {
            if (Module.FindComponent<P2Enumeration>() is not { } en)
                return null;

            var targetRoles = en.EnumTargets.SetBits().Select(b => AssignmentsPerSlot[b]).ToArray();
            var flex = targetRoles.Contains(Assignment.M1) && targetRoles.Contains(Assignment.M2) || targetRoles.Contains(Assignment.R1) && targetRoles.Contains(Assignment.R2);

            if (flex)
                (enumR1, enumM2) = (enumM2, enumR1);

            return assignment switch
            {
                Assignment.M1 => enumM1,
                Assignment.M2 => enumM2,
                Assignment.H1 => enumH1,
                Assignment.H2 => enumH2,
                Assignment.R1 => enumR1,
                Assignment.R2 => enumR2,
                _ => null,
            };
        }

        if (CurrentState == State.Water2)
        {
            if (Nisi.PassPartnerSlot(slot) >= 0)
            {
                switch (Nisi.PairNumber[slot])
                {
                    case 0:
                        movementPriority = 2;
                        return new(100, 90);
                    case 2:
                        movementPriority = 7;
                        return new(103, 105);
                    case 1:
                        return enumH1;
                    case 3:
                        return enumH2;
                }
            }

            WPos? destOverride = null;
            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack && stack.WaterTarget == actor)
                destOverride = new(113.75f, 91.75f);

            switch (assignment)
            {
                case Assignment.MT:
                    movementPriority = -3;
                    return new(100, 90);
                case Assignment.M1:
                    return new(96, 99);
                case Assignment.M2:
                    return new(100, 99);
                case Assignment.R1:
                    movementPriority = 5;
                    return destOverride ?? new(116.5f, 95.5f);
                case Assignment.R2:
                    movementPriority = 6;
                    return destOverride ?? new(113, 98);
                case Assignment.H1:
                    if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
                    {
                        movementPriority = -2;
                        return new(103, 87.5f);
                    }

                    movementPriority = 3;
                    return destOverride ?? new(110.5f, 95);
                case Assignment.H2:
                    if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
                    {
                        movementPriority = -2;
                        return new(103, 87.5f);
                    }

                    movementPriority = 4;
                    return destOverride ?? new(110.5f, 95);
            }
        }

        if (CurrentState == State.Flare && assignment == Assignment.MT && Module.Enemies(OID.BruteJustice).FirstOrDefault() is { } bj && bj.CastInfo != null)
        {
            if (Module.Enemies(OID.LiquidRage).FirstOrDefault() is not { } tornado)
                return null;
            var dir = bj.AngleTo(tornado) + 30.Degrees();
            return bj.Position + dir.ToDirection();
        }

        if (CurrentState is State.Flare or State.Shield)
        {
            switch (assignment)
            {
                case Assignment.OT:
                    return new(100, 104.5f);
                case Assignment.H1:
                    movementPriority = 2;
                    if (actor.FindStatus(SID.CompressedLightning, DateTime.MaxValue) != null)
                        return new(100, 97);

                    return new(100, 101);
                case Assignment.H2:
                    movementPriority = 1;
                    if (actor.FindStatus(SID.CompressedLightning, DateTime.MaxValue) != null)
                        return new(100, 97);

                    return new(100, 101);
                case Assignment.M1:
                    movementPriority = 1;
                    return new(93, 95);
                case Assignment.M2:
                    movementPriority = 2;
                    return new(96, 95);
                case Assignment.R1:
                    movementPriority = 1;
                    return new(106, 103);
                case Assignment.R2:
                    movementPriority = 2;
                    return new(103, 103);
            }
        }

        if (CurrentState == State.Water3)
        {
            var partner = Nisi.PassPartnerSlot(slot);
            if (partner < 0 && Nisi.PassesPending)
                partner = Nisi.MatchingSlot(slot);
            if (partner >= 0)
            {
                var isLightning = actor.FindStatus(SID.CompressedLightning) != null || Raid[partner]?.FindStatus(SID.CompressedLightning) != null;

                if (assignment is Assignment.M2 or Assignment.R2)
                    movementPriority = 1;

                var partnerAssignment = AssignmentsPerSlot[partner];

                if (assignment == Assignment.MT || partnerAssignment == Assignment.MT)
                    return new(100, 93);

                if (assignment == Assignment.OT || partnerAssignment == Assignment.OT)
                    return new(100, 105);

                if (isLightning)
                    return new(100, 97);

                return new(100, 101);
            }

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack)
            {
                if (stack.WaterTarget == actor)
                {
                    // water stack is always on a ranged player so they should move asap
                    movementPriority = 5;
                    return new(113.75f, 91.75f);
                }

                if (stack.LightningTarget == actor)
                {
                    movementPriority = 2;
                    return new(108, 108);
                }
            }

            // lightning and non water take waters SE
            if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
            {
                movementPriority = 1;
                return new(104, 108);
            }

            switch (assignment)
            {
                // three of these players will have a higher prio assignment
                // one H/R has water, one H has lightning, one H/R has water vuln and stacks with lightning
                case Assignment.H1:
                case Assignment.H2:
                case Assignment.R1:
                case Assignment.R2:
                    movementPriority = 4;
                    return new(111, 97);
                case Assignment.M1:
                    return new(107, 93.75f);
                case Assignment.M2:
                    movementPriority = -2;
                    return new(107, 89.75f);
                case Assignment.MT:
                    movementPriority = 2;
                    return new(98, 92);
            }
        }

        var (lineup, lineupPrio) = Nisi.Judgment[slot] switch
        {
            P2Nisi.Nisi.Alpha => (new(87.25f, 100), 1),
            P2Nisi.Nisi.Beta => (new(90.25f, 100), 2),
            P2Nisi.Nisi.Gamma => (new(93.25f, 100), 3),
            P2Nisi.Nisi.Delta => ((WPos, int))(new(96.25f, 100), 4),
            _ => default
        };

        if (CurrentState == State.Propeller)
        {
            // can't move until cast starts
            if (assignment == Assignment.OT)
                return null;

            movementPriority = lineupPrio;

            if (assignment is Assignment.M1 or Assignment.M2)
            {
                movementPriority -= 4;
                lineup.Z -= 3;
            }
            if (assignment is Assignment.R1 or Assignment.R2)
            {
                movementPriority -= 4;
                lineup.Z += 3;
            }

            return lineup;
        }

        if (CurrentState == State.Gavel)
        {
            if (assignment == Assignment.OT)
                movementPriority = -3;

            return lineup;
        }

        return null;
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (CurrentState == State.NisiAssign && status.ID == (uint)SID.FinalDecreeNisiAlpha)
            CurrentState++;
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.DirectionalInvincibility && CurrentState == State.Shield)
            CurrentState++;
    }

    readonly ArcList ChakramSafetyList = new(new(100, 100), 16);
    Angle ChakramMeleeNorth;
    static readonly Angle ChakramMeleeSafeZoneHalfAngle = 20.Degrees();

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.JudgmentNisi && CurrentState == State.Spawn)
            CurrentState++;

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

        if ((AID)spell.Action.ID == AID.EarthMissileBaited && CurrentState == State.MissileBait)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.PropellerWind && CurrentState == State.Propeller)
            CurrentState++;
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID.Enumeration && CurrentState == State.EnumAssign)
            CurrentState++;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.EyeOfTheChakram && CurrentState == State.BlasterBait)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.PhotonAOE && CurrentState == State.Photon)
            CurrentState++;

        if ((AID)spell.Action.ID is AID.CrashingThunder or AID.CrashingWave && CurrentState is State.Water1 or State.Water2 or State.Water3)
        {
            if (CurrentState == State.Water2)
                NextDeadline = WorldState.FutureTime(8.8f); // flarethrower bait deadline

            CurrentState++;
        }

        if ((AID)spell.Action.ID == AID.FlarethrowerP2AOE && CurrentState == State.Flare)
            CurrentState++;
    }

    public override void Update()
    {
        if (CurrentState == State.Idle && Module.Enemies(OID.BruteJustice).Any(b => b.IsTargetable) && Module.Enemies(OID.CruiseChaser).Any(b => b.IsTargetable))
            CurrentState++;

        Nisi ??= Module.FindComponent<P2Nisi>();
    }

    protected override void OnStateChange(State prevState)
    {
        PassForced = false;
        switch (CurrentState)
        {
            case State.BlasterBait:
                BossPosition.DesiredBJ = default;
                BossPosition.DesiredCC = default;
                break;
            case State.Water2:
                PassForced = true;
                BossPosition.DesiredBJ = (new(100, 92), null);
                BossPosition.DesiredCC = (new WPos(99, 105) + (-45.Degrees()).ToDirection() * 4.25f, 135.Degrees());
                break;
            case State.Water3:
                PassForced = true;
                BossPosition.DesiredCC = (new(84, 100), null);
                BossPosition.ArcPull = true;
                break;
            case State.Propeller:
                BossPosition.DesiredBJ = (new(92, 95.5f), null);
                break;
            case State.Gavel:
                BossPosition.DesiredCC = default;
                BossPosition.ArcPull = false;
                break;
            case State.DoubleRocketPunch:
                BossPosition.DesiredCC = (new(92, 98), null);
                break;
        }
    }

    public void Advance()
    {
        CurrentState++;
    }
}
