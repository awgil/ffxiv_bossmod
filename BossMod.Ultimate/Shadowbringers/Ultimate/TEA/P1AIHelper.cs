using static BossMod.PartyRolesConfig;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1AIHelper(BossModule module) : BossComponent(module)
{
    enum Stage
    {
        Idle,
        HandSpawn,
        Exhaust1,
        Exhaust2
    }

    Stage CurrentStage;

    Angle RelSouth;
    WPos MtStandHere;

    public BitMask ProteanBaiters;

    public override void AddAIHints(int slot, Actor actor, Assignment assignment, AIHints hints)
    {
        if (CurrentStage is >= Stage.HandSpawn and < Stage.Exhaust2)
        {
            var assigned = false;

            // MT pull boss to south
            if (assignment == Assignment.MT)
            {
                assigned = true;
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
                assigned = true;
                var tornadoLocation = Arena.Center + tornadoDir * 15;
                hints.GoalZones.AddSimple((
                    ShapeDistance.Cone(tornadoLocation, 9, tornadoDir.ToAngle(), 120.Degrees()) &
                    ShapeDistance.Cone(tornadoLocation, 100, RelSouth + 180.Degrees(), 45.Degrees())
                ).Discretize(), 0.5f);
            }

            if (!assigned)
            {
                // avoid stealing baits
                // TODO: needs to turn off when protean bait isn't active
                // foreach (var p in Module.Enemies(OID.LiquidRage))
                // hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, 10), DateTime.MaxValue);
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Exhaust && CurrentStage == Stage.Exhaust1)
        {
            CurrentStage = Stage.Exhaust2;

            Module.FindComponent<P1BossPositioning>()?.DesiredHand = (Arena.Center, RelSouth - 45.Degrees());
            Module.FindComponent<P1BossPositioning>()?.DesiredLiquid = (Arena.Center, RelSouth + 45.Degrees());
        }
    }

    public override void Update()
    {
        if (CurrentStage == Stage.Idle && Module.FindComponent<P1LiquidRage>() is { RelativeSouth: { } relS })
        {
            RelSouth = relS;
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
