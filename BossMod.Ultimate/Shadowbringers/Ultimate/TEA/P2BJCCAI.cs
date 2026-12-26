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
        ShieldFlare,
        Water3,
        End,
    }

    DateTime NextDeadline;

    private readonly P2BossPositioning BossPosition;
    private readonly Assignment[] AssignmentsPerSlot;
    private readonly int[] SlotsPerAssignment;
    private P2Nisi? Nisi;

    public P2BJCCAI(BossModule module) : base(module)
    {
        BossPosition = module.FindComponent<P2BossPositioning>()!;
        AssignmentsPerSlot = Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(module.WorldState.Party).OrUnassigned();
        SlotsPerAssignment = Service.Config.Get<PartyRolesConfig>().SlotsPerAssignment(module.WorldState.Party);
        if (SlotsPerAssignment.Length == 0)
            SlotsPerAssignment = Utils.MakeArray(8, -1);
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
            if (GetNextDestination(slot, actor, out var myPriority) is { } dest)
                hints.AddDestinationForced(dest, actor.Position, DateTime.MaxValue);

            foreach (var (pSlot, pActor) in Raid.WithSlot().Exclude(actor))
            {
                if (Nisi?.Current[pSlot] == Nisi?.Current[slot])
                    continue;

                if (GetNextDestination(pSlot, pActor, out var theirPriority) is { } theirDest && theirPriority > myPriority)
                    hints.AddForbiddenZone(ShapeDistance.Rect(pActor.Position, theirDest, 0).Grow(1));
            }
        }
    }

    public WPos? GetNextDestination(int slot, Actor actor, out int movementPriority)
    {
        movementPriority = 0;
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

        if (CurrentState == State.BlasterBait)
        {
            switch (assignment)
            {
                case Assignment.MT:
                    movementPriority = 1;
                    return Arena.Center + ChakramMeleeNorth.ToDirection() * 16;
                case Assignment.M1:
                    return Arena.Center + (ChakramMeleeNorth + 10.Degrees()).ToDirection() * 15;
                case Assignment.M2:
                    return Arena.Center + (ChakramMeleeNorth - 10.Degrees()).ToDirection() * 15;
            }
        }

        if (CurrentState == State.Photon)
        {
            if (assignment is Assignment.M1 or Assignment.M2)
                movementPriority = 1;
            return clockSpot.ToDirection() * 4 + Arena.Center;
        }

        if (CurrentState == State.Water1)
        {
            if (Nisi.PassPartnerSlot(slot) >= 0)
                return (180 + Nisi.PairNumber[slot] * 90).Degrees().ToDirection() * 4 + Arena.Center;

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack)
            {
                if (stack.WaterTarget == actor)
                {
                    movementPriority = 10;
                    return new(86.25f, 100);
                }

                if (stack.LightningTarget == actor)
                {
                    movementPriority = -10;
                    return new(105, 89);
                }

                switch (assignment)
                {
                    case Assignment.MT:
                        movementPriority = 9;
                        return new(100, 88);
                    case Assignment.OT:
                        movementPriority = 9;
                        return new(100, 111);
                    case Assignment.M1:
                        return new(96, 90);
                    case Assignment.M2:
                        return new(100, 97);
                    case Assignment.R1:
                        return new(85.5f, 104);
                    case Assignment.R2:
                        movementPriority = 3;
                        return new(92, 103.5f);
                    case Assignment.H1:
                        movementPriority = 5;
                        return new(91, 96);
                    case Assignment.H2:
                        movementPriority = 4;
                        return new(93, 100);
                }
            }
        }

        if (CurrentState is State.MissileBait or State.EnumAssign)
        {
            switch (assignment)
            {
                case Assignment.M1:
                    movementPriority = 3;
                    return new(96, 97);
                case Assignment.M2:
                    movementPriority = 4;
                    return new(99, 100);
                case Assignment.H1:
                    movementPriority = 2;
                    return new(96, 100);
                case Assignment.H2:
                    movementPriority = 5;
                    return new(103, 97);
                case Assignment.R2:
                    movementPriority = 6;
                    return new(106, 97);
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
                    movementPriority = -1;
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
            if (assignment == Assignment.OT)
                movementPriority = -1;

            if (Module.FindComponent<P2Enumeration>() is not { } en)
                return null;

            var targetRoles = en.EnumTargets.SetBits().Select(b => AssignmentsPerSlot[b]).ToArray();
            var flex = targetRoles.Contains(Assignment.M1) && targetRoles.Contains(Assignment.M2) || targetRoles.Contains(Assignment.R1) && targetRoles.Contains(Assignment.R2);

            WPos m2 = new(98.5f, 100);
            WPos r1 = new(106, 100);

            switch (assignment)
            {
                case Assignment.M1:
                    return new(96, 97);
                case Assignment.M2:
                    return flex ? r1 : m2;
                case Assignment.H1:
                    return new(96, 100);
                case Assignment.H2:
                    return new(103.5f, 97);
                case Assignment.R1:
                    return flex ? m2 : r1;
                case Assignment.R2:
                    return new(106, 97);
            }
        }

        if (CurrentState == State.Water2)
        {
            if (Nisi.PassPartnerSlot(slot) >= 0)
            {
                switch (Nisi.PairNumber[slot])
                {
                    case 0:
                        movementPriority = -1;
                        return new(100, 90);
                    case 1:
                        return new(96, 100);
                    case 2:
                        return new(103, 105);
                    case 3:
                        movementPriority = -1;
                        return new(103, 97);
                }
            }

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack && stack.WaterTarget == actor)
            {
                movementPriority = 5;
                return new(113.75f, 91.75f);
            }

            switch (assignment)
            {
                case Assignment.MT:
                    return new(100, 90);
                case Assignment.M1:
                    movementPriority = 5;
                    return new(96, 99);
                case Assignment.M2:
                    movementPriority = 6;
                    return new(100, 99);
                case Assignment.R1:
                    movementPriority = 3;
                    return new(116.5f, 95.5f);
                case Assignment.R2:
                    movementPriority = 4;
                    return new(113, 98);
                case Assignment.H1:
                case Assignment.H2:
                    if (actor.FindStatus(SID.WaterResistanceDownP2) != null)
                    {
                        movementPriority = 1;
                        return new(103, 87.5f);
                    }

                    movementPriority = 2;
                    return new(110.5f, 95);
            }
        }

        if (CurrentState == State.ShieldFlare)
        {
            switch (assignment)
            {
                case Assignment.MT:
                    movementPriority = 10;
                    if (Module.Enemies(OID.BruteJustice).FirstOrDefault() is not { } bj)
                        return null;
                    if (Module.Enemies(OID.LiquidRage).FirstOrDefault() is not { } tornado)
                        return null;
                    var dir = bj.AngleTo(tornado) + 30.Degrees();
                    return bj.Position + dir.ToDirection();
                case Assignment.OT:
                    movementPriority = 2;
                    return new(100, 104.5f);
                case Assignment.H1:
                case Assignment.H2:
                    if (actor.FindStatus(SID.CompressedLightning, DateTime.MaxValue) != null)
                    {
                        movementPriority = 3;
                        return new(100, 97);
                    }

                    movementPriority = 1;
                    return new(100, 101);
                case Assignment.M1:
                    movementPriority = -1;
                    return new(95, 99);
                case Assignment.M2:
                    movementPriority = -2;
                    return new(95, 95);
                case Assignment.R2:
                    movementPriority = -1;
                    return new(104, 97);
                case Assignment.R1:
                    movementPriority = -2;
                    return new(104, 101);
            }
        }

        if (CurrentState == State.Water3)
        {
            if (Nisi.PassPartnerSlot(slot) is >= 0 and var partner)
            {
                var isLightning = actor.FindStatus(SID.CompressedLightning) != null || Raid[partner]?.FindStatus(SID.CompressedLightning) != null;

                switch (Nisi.PairNumber[slot])
                {
                    // MT
                    case 0:
                        return new(100, 93);
                    case 1:
                    case 3:
                        return isLightning ? new(100, 97) : new(100, 101);
                    // OT pair positions slightly east to be within shield zone
                    case 2:
                        return new(101, 104);
                }
            }

            if (Module.FindComponent<P2CompressedWaterLightning>() is { } stack)
            {
                if (stack.WaterTarget == actor)
                {
                    movementPriority = 5;
                    return new(113.75f, 91.75f);
                }
            }
        }

        return null;
    }

    readonly uint[] ColorCode = [0xFF0000FF, 0xFF0080FF, 0xFF00FFFF, 0xFF00FF80, 0xFF00FF00, 0xFF80FF00, 0xFFFFFF00, 0xFFFF8000];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (slot, player) in Raid.WithSlot(true))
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

        if ((AID)spell.Action.ID is AID.CrashingThunder or AID.CrashingWave && CurrentState is State.Water1 or State.Water2)
        {
            if (CurrentState == State.Water2)
                NextDeadline = WorldState.FutureTime(8.8f); // flarethrower bait deadline

            CurrentState++;
        }

        if ((AID)spell.Action.ID == AID.Enumeration && CurrentState == State.EnumResolve)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.FlarethrowerP2AOE && CurrentState == State.ShieldFlare)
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
        switch (CurrentState)
        {
            case State.BlasterBait:
                BossPosition.DesiredBJ = default;
                BossPosition.DesiredCC = default;
                break;
            case State.Water2:
                BossPosition.DesiredCC = (new(97, 108), 150.Degrees());
                break;
            case State.Water3:
                BossPosition.DesiredBJ = (new(100, 92), null);
                break;
        }
    }
}
