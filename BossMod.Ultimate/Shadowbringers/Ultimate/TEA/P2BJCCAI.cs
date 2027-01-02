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
    private P2Nisi? Nisi;

    // already tested with 1 unit, which is too close by a miniscule amount (only a single accidental pass while both players were moving along grid lines)
    public const float NisiPassCushion = 1.25f;

    public P2BJCCAI(BossModule module) : base(module)
    {
        var partyRolesConfig = Service.Config.Get<PartyRolesConfig>();

        BossPosition = module.FindComponent<P2BossPositioning>()!;

        AssignmentsPerSlot = partyRolesConfig.TryAssignmentsPerSlot(module.WorldState.Party);
        SlotsPerAssignment = partyRolesConfig.SlotsPerAssignment(module.WorldState.Party);
        if (SlotsPerAssignment.Length == 0)
            SlotsPerAssignment = Utils.MakeArray(PartyState.MaxPartySize, -1);
    }

#if DEBUG
    readonly uint[] ColorCode = [0xFF0000FF, 0xFF0080FF, 0xFF00FFFF, 0xFF00FF80, 0xFF00FF00, 0xFF80FF00, 0xFFFFFF00, 0xFFFF8000];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (slot, player) in Raid.WithSlot(true))
        {
            if (GetNextDestination(slot, player) is { } decision)
            {
                var label = AssignmentsPerSlot[slot].ToString();
                if (decision.Priority > 0)
                    label += string.Join("", Enumerable.Repeat("!", decision.Priority));
                else if (decision.Priority < 0)
                    label += string.Join("", Enumerable.Repeat("?", -decision.Priority));
                var color = ColorCode[slot];
                // Arena.AddCircle(player.Position, 0.5f, color);
                Arena.AddCircle(decision.Destination, 0.5f, color);
                Arena.AddLine(player.Position, decision.Destination, color, decision.ForceStraightLine ? 3 : 1);
                Arena.TextWorld(WPos.Lerp(player.Position, decision.Destination, 0.5f), label, color);
            }
        }
    }
#endif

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

        if (CurrentState == State.Water1)
        {
            switch (assignment)
            {
                case Assignment.M1:
                    hints.GoalZones.AddSimple(ShapeDistance.Cone(Arena.Center, 15, -90.Degrees(), 90.Degrees()).Discretize(), 0.75f);
                    break;
                case Assignment.M2:
                    hints.GoalZones.AddSimple(ShapeDistance.Cone(Arena.Center, 15, 90.Degrees(), 90.Degrees()).Discretize(), 0.75f);
                    break;
            }
        }

        // for the remainder of the phase until judgment, all actors need to not only have a destination but also know where all of their party members intend to go - naive pathfinding will give us accidental passes
        if (CurrentState is >= State.BlasterBait and <= State.Gavel)
        {
            var myPartner = Nisi?.PassPartnerSlot(slot) ?? -1;

            var myDecision = GetNextDestination(slot, actor);
            var myPrio = myDecision?.Priority ?? -1;
            if (myDecision is { } decision)
            {
                // hack: in case OT got ice, OT/R1 pass will be slow, so R1 should preposition close to minimize delay; otherwise subsequent passes can get risky (<2s of leeway)
                if (assignment == Assignment.R1 && CurrentState == State.Water2)
                    hints.GoalZones.Add(AIHints.GoalProximity(decision.Destination, 10, 2));

                if (decision.UseForbiddenZone)
                {
                    if (decision.DestinationRadius > 0)
                        hints.AddForbiddenZone(ShapeDistance.InvertedCircle(decision.Destination, decision.DestinationRadius.Value), decision.Deadline ?? DateTime.MaxValue);
                    else
                        hints.AddDestinationForced(decision.Destination, actor.Position, decision.Deadline ?? DateTime.MaxValue);
                }
                else
                {
                    if (decision.DestinationRadius > 0)
                        hints.GoalZones.Add(AIHints.GoalSingleTarget(decision.Destination, decision.DestinationRadius.Value, 5));
                    else
                        hints.AddDestinationGoal(decision.Destination, actor.Position, 5);
                }

                if (decision.ForceStraightLine)
                    hints.AddForbiddenZone(ShapeDistance.Rect(actor.Position, decision.Destination, 0).Grow(1.75f).Inverted());
            }

            foreach (var (pSlot, pActor) in Raid.WithSlot().Exclude(actor))
            {
                if (Nisi?.IsSameAndNotExpiring(slot, pSlot) == true || myPartner == pSlot)
                    continue;

                hints.AddForbiddenZone(ShapeDistance.Circle(pActor.Position, NisiPassCushion));

                var theirDecision = GetNextDestination(pSlot, pActor);

                if (theirDecision is { } otherDecision && otherDecision.Priority > myPrio)
                {
                    hints.AddForbiddenZone(ShapeDistance.Rect(pActor.Position, otherDecision.Destination, 0).Grow(NisiPassCushion));
                    if (otherDecision.DestinationRadius > 0)
                        hints.AddForbiddenZone(ShapeDistance.Circle(otherDecision.Destination, otherDecision.DestinationRadius.Value), DateTime.MaxValue);
                }
            }
        }
    }

    public record MovementDecision(WPos Destination, int Priority = -1, bool ForceStraightLine = false, bool UseForbiddenZone = false, float? DestinationRadius = null, DateTime? Deadline = null);

    private readonly int[] LineupOrder = Utils.MakeArray(PartyState.MaxPartySize, 8);

    public MovementDecision? GetNextDestination(int slot, Actor actor)
    {
        if (Nisi == null)
            return null;

        var myPartner = Nisi.PassPartnerSlot(slot);
        if (myPartner < 0 && Nisi.PassesPending)
            myPartner = Nisi.MatchingSlot(slot);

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
            return new(clockSpot.ToDirection() * 4 + Arena.Center);

        if (CurrentState == State.BlasterBait)
        {
            switch (assignment)
            {
                case Assignment.MT:
                    return new(Arena.Center + ChakramMeleeNorth.ToDirection() * 16, 3);
                case Assignment.M1:
                    return new(Arena.Center + (ChakramMeleeNorth + 10.Degrees()).ToDirection() * 15, 2, UseForbiddenZone: true);
                case Assignment.M2:
                    return new(Arena.Center + (ChakramMeleeNorth - 10.Degrees()).ToDirection() * 15, 1);
                default:
                    var spotAdj = clockSpot;
                    if (ChakramSafetyList.Forbidden.Contains(spotAdj.Rad))
                        spotAdj -= 22.5f.Degrees();
                    return new(Arena.Center + spotAdj.ToDirection() * 16);
            }
        }

        if (CurrentState == State.Water1)
        {
            if (myPartner >= 0)
                return new((180 + Nisi.PairNumber[slot] * 90).Degrees().ToDirection() * 4 + Arena.Center, UseForbiddenZone: true);

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack)
            {
                WPos? destOverride = null;
                if (stack.WaterTarget == actor)
                    destOverride = new(86.25f, 100);

                var lightningIsMelee = AssignmentsPerSlot[Raid.FindSlot(stack.LightningTarget?.InstanceID ?? 0)] is Assignment.M1 or Assignment.M2;

                if (stack.LightningTarget == actor)
                {
                    if (lightningIsMelee)
                        return new((BossPosition.DesiredBJ.Position ?? new(100, 96)) + 45.Degrees().ToDirection() * 4, -2, DestinationRadius: 1);
                    else
                        return new(new(105, 89), -2);
                }

                return assignment switch
                {
                    Assignment.MT => new(new(100, lightningIsMelee ? 92.5f : 88), 5),
                    Assignment.OT => new(new(100, 108), 5),
                    Assignment.R1 => new(new(85.5f, 104), 3, true),
                    Assignment.R2 => new(new(92, 103.5f), 2, true),
                    Assignment.H1 => new(destOverride ?? new(85.5f, 96), 4, true),
                    Assignment.H2 => new(destOverride ?? new(92, 96.5f), 1, true),
                    _ => null,
                };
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
            int? prioOverride = null;
            if (actor.FindStatus(SID.WaterResistanceDownP2, DateTime.MaxValue) != null)
                prioOverride = -1;

            switch (assignment)
            {
                case Assignment.M1:
                    return new(enumM1, prioOverride ?? 1);
                case Assignment.M2:
                    return new(enumM2, prioOverride ?? 2);
                case Assignment.H1:
                    return new(enumH1, prioOverride ?? 5);
                case Assignment.H2:
                    return new(enumH2, prioOverride ?? 4);
                // case Assignment.R1: // goes south with OT
                case Assignment.R2:
                    return new(enumR2, prioOverride ?? 3);
            }
        }

        if (CurrentState == State.MissileBait)
        {
            switch (assignment)
            {
                case Assignment.OT:
                    return new(new(97, 116.5f), 1);
                case Assignment.R1:
                    return new(new(103, 116.5f), -2);
            }
        }

        if (CurrentState == State.EnumAssign)
        {
            switch (assignment)
            {
                case Assignment.OT:
                    return new(new(97, 110.5f));
                case Assignment.R1:
                    return new(new(103, 110.5f));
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
                Assignment.M1 => new(enumM1),
                Assignment.M2 => new(enumM2),
                Assignment.H1 => new(enumH1),
                Assignment.H2 => new(enumH2),
                Assignment.R1 => new(enumR1),
                Assignment.R2 => new(enumR2),
                _ => null,
            };
        }

        if (CurrentState == State.Water2)
        {
            if (myPartner >= 0)
            {
                switch (Nisi.PairNumber[slot])
                {
                    case 0:
                        return new(new(100, 90), 2, UseForbiddenZone: true);
                    case 2:
                        return new(new(103, 105), 7, UseForbiddenZone: true);
                    case 1:
                        return new(enumH1);
                    case 3:
                        return new(enumH2);
                }
            }

            WPos? destOverride = null;
            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack && stack.WaterTarget == actor)
                destOverride = new(113.75f, 91.75f);

            switch (assignment)
            {
                case Assignment.MT:
                    return new(new(100, 90), -3);
                case Assignment.M1:
                    return new(new(96, 99), -2);
                case Assignment.M2:
                    return new(new(100, 99), -1);
                case Assignment.R1:
                    return new(destOverride ?? new(116.5f, 95.5f), 3, true);
                case Assignment.R2:
                    return new(destOverride ?? new(113, 98), 6);
                case Assignment.H1:
                    if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
                        return new(new(97, 86), 4, true);

                    return new(destOverride ?? new(110.5f, 95), -2);
                case Assignment.H2:
                    if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
                        return new(new(103, 86), 4, true);

                    return new(destOverride ?? new(110.5f, 95), 5);
            }
        }

        if (CurrentState == State.Flare && assignment == Assignment.MT && Module.Enemies(OID.BruteJustice).FirstOrDefault() is { } bj && bj.CastInfo != null)
        {
            if (Module.Enemies(OID.LiquidRage).FirstOrDefault() is not { } tornado)
                return null;
            var dir = bj.AngleTo(tornado) + 30.Degrees();
            return new(bj.Position + dir.ToDirection());
        }

        if (CurrentState is State.Flare or State.Shield)
        {
            switch (assignment)
            {
                case Assignment.OT:
                    return new(new(100, 104.5f), 3);
                case Assignment.H1:
                    if (actor.FindStatus(SID.CompressedLightning, DateTime.MaxValue) != null)
                        return new(new(100, 97), 2);

                    return new(new(100, 101), 5);
                case Assignment.H2:
                    if (actor.FindStatus(SID.CompressedLightning, DateTime.MaxValue) != null)
                        return new(new(100, 97), 1);

                    return new(new(100, 101), 4);
                case Assignment.M1:
                    return new(new(93, 95), 1);
                case Assignment.M2:
                    return new(new(96, 95), 2);
                case Assignment.R1:
                    return new(new(106, 103), 1);
                case Assignment.R2:
                    return new(new(103, 103), 2);
            }
        }

        if (CurrentState == State.Water3)
        {
            if (myPartner >= 0)
            {
                var isLightning = actor.FindStatus(SID.CompressedLightning) != null || Raid[myPartner]?.FindStatus(SID.CompressedLightning) != null;

                var partnerAssignment = AssignmentsPerSlot[myPartner];
                var closePrio = assignment is Assignment.M2 or Assignment.R2 ? 1 : -1;
                var straight = assignment.GetRole() is Role.Melee or Role.Ranged;

                if (assignment == Assignment.MT || partnerAssignment == Assignment.MT)
                {
                    LineupOrder[slot] = LineupOrder[myPartner] = 0;
                    return new(new(100, 93), closePrio, straight);
                }

                if (assignment == Assignment.OT)
                {
                    LineupOrder[slot] = 3;
                    // forbidden zone used to prevent OT from running away with CC
                    return new(new(100, 105), closePrio, UseForbiddenZone: true, Deadline: WorldState.CurrentTime);
                }
                else if (partnerAssignment == Assignment.OT)
                {
                    LineupOrder[slot] = 3;
                    return new(new(100, 105), closePrio, straight);
                }

                if (isLightning)
                {
                    LineupOrder[slot] = 1;
                    return new(new(100, 97), closePrio, straight);
                }

                LineupOrder[slot] = 2;
                return new(new(100, 101), closePrio, straight);
            }

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack)
            {
                if (stack.WaterTarget == actor)
                    // water stack is always on a ranged player so they should move asap
                    return new(new(113.75f, 91.75f), 6, true);

                if (stack.LightningTarget == actor)
                    return new(new(108, 108), 2, true);
            }

            // lightning and non water take waters SE
            if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
                return new(new(104, 108), 1, true);

            int buddyOrderNS;
            int myOrderNS;

            // one would assume that melees should have max prio since they can quickly move to their destination without stopping to cast, but in reality, due to movement interpolation, melee's position is effectively random
            MovementDecision meleeTop = new(new(107, 89.75f), 0, true);
            MovementDecision meleeBottom = new(new(107, 93.75f), 0, true);

            switch (assignment)
            {
                // three of these players will have a higher prio assignment
                // one H/R has water, one H has lightning, one H/R has water vuln and stacks with lightning
                case Assignment.H1:
                case Assignment.H2:
                case Assignment.R1:
                case Assignment.R2:
                    return new(new(111, 97), 4, true);
                case Assignment.M1:
                    buddyOrderNS = LineupOrder[SlotsPerAssignment[(int)Assignment.M2]];
                    myOrderNS = LineupOrder[slot];
                    return myOrderNS < buddyOrderNS ? meleeTop : meleeBottom;
                case Assignment.M2:
                    buddyOrderNS = LineupOrder[SlotsPerAssignment[(int)Assignment.M1]];
                    myOrderNS = LineupOrder[slot];
                    return myOrderNS < buddyOrderNS ? meleeTop : meleeBottom;
                case Assignment.MT:
                    return new(new(98, 92), 2);
            }
        }

        var (lineup, lineupPrio) = Nisi.Judgment[slot] switch
        {
            P2Nisi.Nisi.Alpha => (new(87.25f, 100), 4),
            P2Nisi.Nisi.Beta => (new(90.25f, 100), 3),
            P2Nisi.Nisi.Gamma => (new(93.25f, 100), 2),
            P2Nisi.Nisi.Delta => ((WPos, int))(new(96.25f, 100), 1),
            _ => default
        };

        if (CurrentState == State.Propeller)
        {
            // can't move until cast starts
            if (assignment == Assignment.OT)
                return null;

            if (assignment == Assignment.MT && Module.Enemies(OID.BruteJustice).FirstOrDefault()?.Position.AlmostEqual(BossPosition.DesiredBJ.Position ?? default, 0.5f) == true)
                lineupPrio = -2;

            if (actor.FindStatus(SID.WaterResistanceDownP2, WorldState.FutureTime(30))?.ExpireAt > WorldState.FutureTime(10))
                lineupPrio = -3;

            var isDps = assignment.GetRole() is Role.Melee or Role.Ranged;

            if (isDps)
            {
                if (MathF.Abs(actor.Position.X - lineup.X) > 1.5f)
                    return new(lineup with { Z = BpogLineupZ[slot] }, 0, true);
                else
                    return new(lineup with { Z = 97 }, -1, true);
            }

            return new(lineup, lineupPrio);
        }

        if (CurrentState == State.Gavel)
        {
            return assignment == Assignment.OT ? new(lineup, -3) : new(lineup);
        }

        return null;
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if (CurrentState == State.NisiAssign && status.ID == (uint)SID.FinalDecreeNisiAlpha)
            CurrentState++;
    }

    public override void OnStatusLose(Actor actor, ActorStatus status)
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

        if (CurrentState == State.Water2 && Module.Enemies(OID.BruteJustice).FirstOrDefault() is { } bj && bj.Position.Z <= 92)
            BossPosition.DesiredBJ.Position = new(100, bj.Position.Z);

        if (CurrentState == State.Propeller && Module.Enemies(OID.CruiseChaser).FirstOrDefault() is { } cc && cc.Position.X <= 84)
            BossPosition.DesiredCC.Position = new(cc.Position.X, 100);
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
                BossPosition.DesiredBJ.Position = new(100, 96);
                break;
            case State.Water2:
                BossPosition.DesiredBJ = (new(100, 92), null);
                BossPosition.DesiredCC = (new WPos(99, 105) + (-45.Degrees()).ToDirection() * 4.25f, 135.Degrees());
                break;
            case State.Water3:
                BossPosition.DesiredCC = (new(84, 100), null);
                BossPosition.ArcPull = true;
                break;
            case State.Propeller:
                BossPosition.DesiredBJ = (new(92, 95.5f), null);
                foreach (var (slot, player) in Raid.WithSlot(true))
                    BpogLineupZ[slot] = player.Position.Z;
                break;
            case State.Gavel:
                BossPosition.DesiredCC = default;
                BossPosition.ArcPull = false;
                break;
            case State.DoubleRocketPunch:
                BossPosition.DesiredCC = (new(92, 98), null);
                BossPosition.DesiredBJ = default;
                break;
        }
    }

    private readonly float[] BpogLineupZ = Utils.MakeArray(PartyState.MaxPartySize, 0f);

    public void Advance()
    {
        CurrentState++;
    }
}
