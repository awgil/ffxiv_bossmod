using static BossMod.PartyRolesConfig;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1LivingLiquidAI(BossModule module) : Components.StateMachineComponent<P1LivingLiquidAI.State>(module)
{
    public enum State
    {
        Idle,
        HandSpawn,
        Exhaust1,
        DoubleBuster,
        Proteans2Bait,
        Proteans2Set1,
        Proteans2Set2,
        Drainage,
        Proteans3Bait,
        Proteans3Set1,
        Proteans3Set2,
        Proteans3Set3,
        Parting2Bait,
        Parting2Resolve,
        IdleEnd
    }

    private DateTime NextDeadline;
    private DateTime TransitionPause;
    public Angle RelativeSouth { get; private set; }
    WPos MtStandHere;

    public BitMask ProteanBaiters;
    private int NumTornadoSpawns;
    private int NumHPChecks;
    private readonly P1BossPositioning BossPosition = module.FindComponent<P1BossPositioning>()!;

    public override void AddAIHints(int slot, Actor actor, Assignment assignment, AIHints hints)
    {
        if (CurrentState is >= State.HandSpawn and < State.DoubleBuster)
        {
            switch (assignment)
            {
                // mt stand in cuck corner
                case Assignment.MT:
                    hints.AddForbiddenZone(ShapeDistance.PrecisePosition(MtStandHere, new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), DateTime.MaxValue);
                    break;

                // ranged stand near tornadoes
                case Assignment.R1:
                    AddTornadoBait(hints, 90.Degrees(), clockwise: false);
                    break;
                case Assignment.R2:
                    AddTornadoBait(hints, -90.Degrees());
                    break;
            }
        }

        if (CurrentState is State.DoubleBuster or State.Proteans2Bait)
        {
            if (assignment is not (Assignment.MT or Assignment.OT))
                hints.GoalZones.AddSimple(ShapeDistance.Circle(Arena.Center - RelativeSouth.ToDirection() * 3, 1).Discretize(), 0.5f);
        }

        // note that for this set and the next set, M1/R1 are paired with T2/H2
        // i don't know if this is standard or if it matters that much, but it does follow the naur raidplan
        if (CurrentState == State.Proteans2Set1)
        {
            Angle? relativeBaitDir = assignment switch
            {
                Assignment.MT => 45.Degrees(),
                Assignment.OT => -45.Degrees(),
                Assignment.M1 => -90.Degrees(),
                Assignment.M2 => 90.Degrees(),
                _ => null
            };
            if (relativeBaitDir is { } dir)
            {
                AddProteanBait(hints, actor, dir);
            }
            else
            {
                hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 9), NextDeadline);
            }
        }

        if (CurrentState == State.Proteans2Set2)
        {
            Angle? relativeBaitDir = assignment switch
            {
                Assignment.H1 => -135.Degrees(),
                Assignment.H2 => 135.Degrees(),
                Assignment.R1 => 90.Degrees(),
                Assignment.R2 => -90.Degrees(),
                _ => null
            };
            if (relativeBaitDir is { } dir)
            {
                AddProteanBait(hints, actor, dir);
            }
            else
            {
                hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 4), NextDeadline);
                hints.AddForbiddenZone(ShapeDistance.Cone(Module.PrimaryActor.Position, 100, RelativeSouth + 180.Degrees(), 120.Degrees()), NextDeadline);
            }
        }

        if (CurrentState == State.Drainage && assignment is not (Assignment.MT or Assignment.OT))
        {
            // move to relative north to not steal tether
            hints.AddForbiddenZone(ShapeDistance.InvertedCone(Arena.Center, 100, RelativeSouth + 180.Degrees(), 45.Degrees()), DateTime.MaxValue);
        }

        if (CurrentState is State.Proteans3Bait)
        {
            var standAt = assignment is Assignment.M1 or Assignment.M2 or Assignment.H2 or Assignment.R1 ? default : 180.Degrees();
            hints.GoalZones.AddSimple(ShapeDistance.Circle(Arena.Center + (RelativeSouth + standAt).ToDirection() * 3, 1).Discretize(), 0.5f);
        }

        if (CurrentState == State.Proteans3Set1)
        {
            switch (assignment)
            {
                case Assignment.MT:
                    AddProteanBait(hints, actor, 135.Degrees());
                    break;
                case Assignment.OT:
                    AddProteanBait(hints, actor, -90.Degrees());
                    break;
                case Assignment.M1:
                    AddProteanBait(hints, actor, default);
                    break;
                case Assignment.M2:
                    AddProteanBait(hints, actor, 90.Degrees());
                    break;
                case Assignment.R1:
                    AddTornadoBait(hints, 90.Degrees());
                    break;
                case Assignment.H2:
                    AddTornadoBait(hints, default);
                    break;
                case Assignment.R2:
                case Assignment.H1:
                    AddTornadoBait(hints, -90.Degrees());
                    break;
            }
        }

        if (CurrentState == State.Proteans3Set2)
        {
            void addPreposition(Angle dir) => hints.GoalZones.AddSimple(ShapeDistance.Circle(Arena.Center + (RelativeSouth + dir).ToDirection() * 5, 2).Discretize(), 0.5f);

            switch (assignment)
            {
                case Assignment.R1:
                    AddProteanBait(hints, actor, 90.Degrees());
                    break;
                case Assignment.R2:
                    AddProteanBait(hints, actor, -90.Degrees());
                    break;
                case Assignment.H1:
                    AddProteanBait(hints, actor, -135.Degrees());
                    break;
                case Assignment.H2:
                    AddProteanBait(hints, actor, default);
                    break;
                case Assignment.M1:
                    hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 4), NextDeadline);
                    addPreposition(45.Degrees());
                    break;
                case Assignment.M2:
                case Assignment.MT:
                    hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 4), NextDeadline);
                    addPreposition(135.Degrees());
                    break;
                case Assignment.OT:
                    hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 4), NextDeadline);
                    addPreposition(-45.Degrees());
                    break;
            }
        }

        if (CurrentState == State.Proteans3Set3)
        {
            switch (assignment)
            {
                case Assignment.M1:
                    AddTornadoBait(hints, default, false);
                    break;
                case Assignment.M2:
                    AddTornadoBait(hints, 90.Degrees(), false);
                    break;
                case Assignment.OT:
                    AddTornadoBait(hints, -90.Degrees(), false);
                    break;
            }
        }

        // TODO: make this more configurable
        if (NumHPChecks >= 4)
            hints.SetPriority(((TEA)Module).LiquidHand(), -1);
    }

    void AddProteanBait(AIHints hints, Actor player, Angle angle)
    {
        var destination = Module.PrimaryActor.Position + (RelativeSouth + angle).ToDirection() * 2;
        hints.AddForbiddenZone(ShapeDistance.PrecisePosition(destination, new(0, 1), Arena.Bounds.MapResolution, player.Position, 0.1f), NextDeadline);
    }

    void AddTornadoBait(AIHints hints, Angle angle, bool clockwise = true)
    {
        var tornadoPos = Arena.Center + (RelativeSouth + angle).ToDirection() * 15;
        hints.AddForbiddenZone(ShapeDistance.InvertedCone(tornadoPos, 9.5f, RelativeSouth + angle + (clockwise ? -90.Degrees() : 90.Degrees()), 30.Degrees()), NextDeadline);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (CurrentState is State.Proteans2Bait or State.Proteans3Bait && (AID)spell.Action.ID == AID.ProteanWaveLiquidVisHelper)
        {
            NextDeadline = WorldState.FutureTime(5.1f);
            CurrentState++;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Exhaust && CurrentState == State.Exhaust1)
        {
            CurrentState = State.DoubleBuster;

            BossPosition.DesiredHand = (Arena.Center, RelativeSouth - 45.Degrees());
            BossPosition.DesiredLiquid = (Arena.Center, RelativeSouth + 45.Degrees());
        }

        if (CurrentState == State.DoubleBuster && (AID)spell.Action.ID == AID.FluidSwing)
        {
            CurrentState = State.Proteans2Bait;

            BossPosition.DesiredHand.Angle = RelativeSouth;
            BossPosition.DesiredLiquid.Angle = RelativeSouth;
        }

        if ((AID)spell.Action.ID == AID.ProteanWaveLiquidInvisHelper)
        {
            if (CurrentState is State.Proteans2Set1 or State.Proteans3Set1)
            {
                CurrentState++;
                TransitionPause = WorldState.FutureTime(0.5f);
                NextDeadline = WorldState.FutureTime(3);
            }

            if (CurrentState is State.Proteans2Set2 or State.Proteans3Set2 && WorldState.CurrentTime > TransitionPause)
            {
                CurrentState++;
                TransitionPause = WorldState.FutureTime(0.5f);
                NextDeadline = WorldState.FutureTime(3);
            }
        }

        if ((AID)spell.Action.ID == AID.ProteanWaveTornadoInvis && CurrentState == State.Proteans3Set3 && WorldState.CurrentTime > TransitionPause)
            CurrentState++;

        if ((AID)spell.Action.ID == AID.HandOfPain)
            NumHPChecks++;
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.LiquidRage)
        {
            NumTornadoSpawns++;

            if (NumTornadoSpawns % 3 == 0)
            {
                RelativeSouth = (Module.Enemies(OID.LiquidRage).PositionCentroid() - Arena.Center).ToAngle();
                CurrentState++;
            }
        }
    }

    public override void Update()
    {
        if (CurrentState == State.HandSpawn && ((TEA)Module).LiquidHand() is { ModelState.ModelState: > 0 })
            CurrentState = State.Exhaust1;

        if (CurrentState == State.Parting2Bait && ((TEA)Module).LiquidHand() is { ModelState.ModelState: > 0 })
            CurrentState = State.Parting2Resolve;
    }

    protected override void OnStateChange(State prevState)
    {
        switch (CurrentState)
        {
            case State.HandSpawn:
                var mtBaitOffset = new WDir(-8.05f, 17.095f).Rotate(RelativeSouth);

                MtStandHere = Arena.Center + mtBaitOffset;

                // liquid follows mt
                BossPosition.DesiredLiquid = (null, null);
                var handOffset = (-mtBaitOffset).ToAngle();
                BossPosition.DesiredHand = (Arena.Center + handOffset.ToDirection() * 5, handOffset);

                foreach (var (slot, assignment) in Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(Raid).Index())
                    if (assignment is Assignment.R1 or Assignment.R2 or Assignment.MT)
                        ProteanBaiters.Set(slot);

                NextDeadline = DateTime.MaxValue;
                break;

            case State.Exhaust1:
                BossPosition.DesiredHand = default;
                break;

            case State.Proteans3Bait:
                BossPosition.DesiredHand.Angle = RelativeSouth + 180.Degrees();
                BossPosition.DesiredLiquid.Angle = RelativeSouth + 180.Degrees();
                break;

            case State.Proteans3Set1:
                BossPosition.DesiredHand.Angle = default;
                break;

            case State.Proteans3Set3:
                var r = RelativeSouth + 135.Degrees();
                BossPosition.DesiredLiquid.Angle = r;
                BossPosition.DesiredLiquid.Position = Arena.Center + r.ToDirection() * 13;
                BossPosition.DesiredHand.Angle = RelativeSouth - 45.Degrees();
                BossPosition.DesiredHand.Position = Arena.Center - r.ToDirection() * 5;
                break;

            case State.Parting2Resolve:
                BossPosition.DesiredHand = BossPosition.DesiredLiquid;
                break;
        }
    }
}
