using static BossMod.PartyRolesConfig;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1AIHelper(BossModule module) : BossComponent(module)
{
    enum Stage
    {
        Idle,
        HandSpawn,
        Exhaust1,
        DoubleBuster,
        Proteans2Bait,
        Proteans2Set1,
        Proteans2Set2,
        Drainage,
        IdleEnd
    }

    private DateTime NextDeadline;
    Stage CurrentStage;
    private DateTime TransitionPause;
    Angle RelSouth;
    WPos MtStandHere;

    public BitMask ProteanBaiters;

    public override void AddAIHints(int slot, Actor actor, Assignment assignment, AIHints hints)
    {
        if (CurrentStage is >= Stage.HandSpawn and < Stage.DoubleBuster)
        {
            // MT pull boss to south
            if (assignment == Assignment.MT)
            {
                hints.AddForbiddenZone(ShapeDistance.PrecisePosition(MtStandHere, new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), DateTime.MaxValue);
            }

            // ranged stand near tornadoes
            var tornadoDir = assignment switch
            {
                Assignment.R1 => (RelSouth + 90.Degrees()).ToDirection(),
                Assignment.R2 => (RelSouth - 90.Degrees()).ToDirection(),
                _ => default
            };

            if (tornadoDir != default)
            {
                var tornadoLocation = Arena.Center + tornadoDir * 15;
                hints.GoalZones.AddSimple((
                    ShapeDistance.Cone(tornadoLocation, 9, tornadoDir.ToAngle(), 120.Degrees()) &
                    ShapeDistance.Cone(tornadoLocation, 100, RelSouth + 180.Degrees(), 45.Degrees())
                ).Discretize(), 0.5f);
            }
        }

        if (CurrentStage is Stage.DoubleBuster or Stage.Proteans2Bait)
        {
            if (assignment is not (Assignment.MT or Assignment.OT))
                hints.GoalZones.AddSimple(ShapeDistance.Circle(Arena.Center - RelSouth.ToDirection() * 3, 1).Discretize(), 0.5f);
        }

        // note that for this set and the next set, M1/R1 are paired with T2/H2
        // i don't know if this is standard or if it matters that much, but it does follow the naur raidplan
        if (CurrentStage == Stage.Proteans2Set1)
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
                var destination = Module.PrimaryActor.Position + (RelSouth + dir).ToDirection() * 2;
                hints.AddForbiddenZone(ShapeDistance.PrecisePosition(destination, new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), NextDeadline);
            }
            else
            {
                hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 9), NextDeadline);
            }
        }

        if (CurrentStage == Stage.Proteans2Set2)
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
                var destination = Module.PrimaryActor.Position + (RelSouth + dir).ToDirection() * 2;
                hints.AddForbiddenZone(ShapeDistance.PrecisePosition(destination, new(0, 1), Arena.Bounds.MapResolution, actor.Position, 0.1f), NextDeadline);
            }
            else
            {
                hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 4), NextDeadline);
                hints.AddForbiddenZone(ShapeDistance.Cone(Module.PrimaryActor.Position, 100, RelSouth + 180.Degrees(), 120.Degrees()), NextDeadline);
            }
        }

        if (CurrentStage == Stage.Drainage && assignment is not (Assignment.MT or Assignment.OT))
        {
            // move to relative north to not steal tether
            hints.AddForbiddenZone(ShapeDistance.InvertedCone(Arena.Center, 100, RelSouth + 180.Degrees(), 45.Degrees()), DateTime.MaxValue);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (CurrentStage == Stage.Proteans2Bait && (AID)spell.Action.ID == AID.ProteanWaveLiquidVisHelper)
        {
            NextDeadline = WorldState.FutureTime(5.1f);
            CurrentStage = Stage.Proteans2Set1;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Exhaust && CurrentStage == Stage.Exhaust1)
        {
            CurrentStage = Stage.DoubleBuster;

            Module.FindComponent<P1BossPositioning>()?.DesiredHand = (Arena.Center, RelSouth - 45.Degrees());
            Module.FindComponent<P1BossPositioning>()?.DesiredLiquid = (Arena.Center, RelSouth + 45.Degrees());
        }

        if (CurrentStage == Stage.DoubleBuster && (AID)spell.Action.ID == AID.FluidSwing)
        {
            CurrentStage = Stage.Proteans2Bait;

            Module.FindComponent<P1BossPositioning>()?.DesiredHand.Angle = RelSouth;
            Module.FindComponent<P1BossPositioning>()?.DesiredLiquid.Angle = RelSouth;
        }

        if ((AID)spell.Action.ID == AID.ProteanWaveLiquidInvisHelper)
        {
            if (CurrentStage == Stage.Proteans2Set1)
            {
                CurrentStage = Stage.Proteans2Set2;
                TransitionPause = WorldState.FutureTime(0.5f);
                NextDeadline = WorldState.FutureTime(3);
            }

            if (CurrentStage == Stage.Proteans2Set2 && WorldState.CurrentTime > TransitionPause)
                CurrentStage++;
        }
    }

    public override void Update()
    {
        if (CurrentStage == Stage.Idle && Module.FindComponent<P1LiquidRage>() is { Spawned: true } r)
        {
            RelSouth = r.RelativeSouth;
            CurrentStage = Stage.HandSpawn;

            var pos = Module.FindComponent<P1BossPositioning>()!;

            var mtBaitOffset = new WDir(-8.05f, 17.095f).Rotate(RelSouth);

            MtStandHere = Arena.Center + mtBaitOffset;

            // liquid follows mt
            pos.DesiredLiquid = (null, null);
            var handOffset = (-mtBaitOffset).ToAngle();
            pos.DesiredHand = (Arena.Center + handOffset.ToDirection() * 5, handOffset);

            foreach (var (slot, assignment) in Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(Raid).Index())
                if (assignment is Assignment.R1 or Assignment.R2 or Assignment.MT)
                    ProteanBaiters.Set(slot);
        }

        if (CurrentStage == Stage.HandSpawn && ((TEA)Module).LiquidHand() is { ModelState.ModelState: > 0 })
        {
            CurrentStage = Stage.Exhaust1;
            Module.FindComponent<P1BossPositioning>()?.DesiredHand = default;
        }
    }
}
