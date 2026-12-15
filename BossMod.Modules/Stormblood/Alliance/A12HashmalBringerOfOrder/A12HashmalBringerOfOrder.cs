namespace BossMod.Stormblood.Alliance.A12HashmalBringerOfOrder;

public enum OID : uint
{
    Boss = 0x1F83, // R6.000, x1
    Helper = 0x18D6, // R0.500, x24 (spawn during fight), mixed types
    CommandTower = 0x1F86, // R7.300, x0 (spawn during fight)
    PennantstoneGolem = 0x1F85, // R1.100-3.300, x0 (spawn during fight)

    ControlTower = 0x1EA7DF,
    EarthHammer = 0x1EA7E1,
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    QuakeIV = 9688, // Boss->self, 4.0s cast, range 60 circle
    JaggedEdge = 9677, // 18D6->location, 3.3s cast, range 8 circle
    ControlTowerRaidwide = 9665, // Boss->self, 3.0s cast, range 60 circle
    ControlTowerSpawn = 9666, // 18D6->self, 4.0s cast, range 6 circle
    Sanction = 9667, // Boss->self, no cast, range 60 circle
    Towerfall = 9668, // 18D6->self, no cast, range 40+R width 10 rect
    ExtremeEdge1 = 9678, // Boss->self, 6.0s cast, range 60+R width 36 rect
    ExtremeEdge2 = 9680, // Boss->self, 6.0s cast, range 60+R width 36 rect
    EarthHammer = 9675, // Boss->self, 5.0s cast, single-target
    Hammerfall = 9676, // 18D6->self, 1.0s cast, range 40 circle
    CommandTowerRaidwide = 9660, // Boss->self, 3.0s cast, range 60 circle
    CommandTowerSpawn = 9838, // 18D6->self, 5.5s cast, range 10 circle
    EarthShaker = 9672, // 18D6->self, 5.0s cast, range 60+R 60-degree cone
    Impact = 9671, // 18D6->self, no cast, range 60 circle
    FallingRock = 9683, // 18D6->players, 5.0s cast, range 8 circle
    LandwasterCast = 9669, // Boss->self, 5.0s cast, single-target
    Landwaster = 9670, // 18D6->self, 7.0s cast, range 60 circle
    RockCutter = 9687, // Boss->self/players, 4.0s cast, range 4+R 120?-degree cone
    Summon = 9684, // Boss->self, 3.0s cast, single-target
    GolemAutoAttack = 872, // 1F85->player, no cast, single-target
    Demolish = 9686, // 1F85->self, 4.0s cast, range 60 circle
    Might = 9685, // 1F85->self, no cast, single-target
    SubmissionTower = 9837, // Boss->self, 6.0s cast, range 60 circle
}

public enum SID : uint
{
    FleshWound = 264, // Boss->player, extra=0x0
    DamageUp = 443, // 1F85->1F85, extra=0x1/0x2/0x3
}

public enum IconID : uint
{
    Spread = 120, // player->self
    Tankbuster = 230, // player->self
}

class QuakeIV(BossModule module) : Components.RaidwideCast(module, AID.QuakeIV);
class JaggedEdge(BossModule module) : Components.StandardAOEs(module, AID.JaggedEdge, 8);
class ControlTowerRaidwide(BossModule module) : Components.RaidwideCast(module, AID.ControlTowerRaidwide);
class ControlTower(BossModule module) : Components.StandardAOEs(module, AID.ControlTowerSpawn, 6);
// tower is radius 10
class Towerfall(BossModule module) : Components.GenericAOEs(module, AID.Towerfall)
{
    readonly List<(Actor, DateTime?)> Towers = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Towers.Where(t => t.Item2.HasValue).Select(t => new AOEInstance(new AOEShapeRect(40, 5), t.Item1.Position, t.Item1.Rotation, t.Item2!.Value));

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.ControlTower)
            Towers.Add((actor, null));
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.ControlTower && actor.TimelineState == 0x10)
        {
            Towers.RemoveAll(t => t.Item1 == actor);
            Towers.Add((actor, WorldState.FutureTime(6.7f)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            Towers.RemoveAll(t => t.Item1.Position.AlmostEqual(caster.Position, 1));
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        foreach (var (t, _) in Towers)
            hints.TemporaryObstacles.Add(ShapeDistance.Circle(t.Position, 5.5f));
    }
}

class ExtremeEdge(BossModule module) : Components.GroupedAOEs(module, [AID.ExtremeEdge2, AID.ExtremeEdge1], new AOEShapeRect(60, 18));

class Hammerfall(BossModule module) : Components.GenericAOEs(module, AID.Hammerfall)
{
    readonly List<AOEInstance> _predicted = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted;

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.EarthHammer)
            _predicted.Add(new(new AOEShapeCircle(25), actor.Position, actor.Rotation, WorldState.FutureTime(12.8f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            if (_predicted.Count > 0)
                _predicted.RemoveAt(0);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var (i, b) in ActiveAOEs(slot, actor).Index())
        {
            hints.AddForbiddenZone(b.DistV, b.Activation);
            if (i == 0)
                hints.AddPredictedDamage(new(~0ul), b.Activation);
        }
    }
}

class CommandTowerKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.CommandTowerRaidwide, 50, stopAtWall: true);
class CommandTowerSpawn(BossModule module) : Components.StandardAOEs(module, AID.CommandTowerSpawn, 10);
class CommandTower(BossModule module) : Components.Adds(module, (uint)OID.CommandTower)
{
    // radius is 8.3 on spawn when the cap of the tower is on ground level; afterwards the stem is at ground level even during the tower destruction, and radius is 6.04
    float Radius;

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.LayoutID == 0x6BF7ED)
        {
            Radius = actor.TimelineState switch
            {
                4 => 8.3f,
                0x400 => 0,
                _ => 6.04f,
            };
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (Radius > 0)
            hints.TemporaryObstacles.Add(ShapeDistance.Circle(Arena.Center, Radius));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (Radius > 0)
            Arena.ZoneCircle(Arena.Center, Radius, ArenaColor.AOE);
    }
}
class EarthShaker(BossModule module) : Components.StandardAOEs(module, AID.EarthShaker, new AOEShapeCone(60, 30.Degrees()), 3);

class FallingRock(BossModule module) : Components.SpreadFromCastTargets(module, AID.FallingRock, 8);
class Landwaster(BossModule module) : Components.RaidwideCast(module, AID.Landwaster);

class RockCutter(BossModule module) : Components.BaitAwayCast(module, AID.RockCutter, new AOEShapeCone(10, 60.Degrees()));

class Demolish(BossModule module) : Components.RaidwideCast(module, AID.Demolish);

class PennantstoneGolem(BossModule module) : Components.Adds(module, (uint)OID.PennantstoneGolem, 1, true);

class SubmissionTower(BossModule module) : Components.RaidwideCast(module, AID.SubmissionTower);

class A12HashmalBringerOfOrderStates : StateMachineBuilder
{
    public A12HashmalBringerOfOrderStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<QuakeIV>()
            .ActivateOnEnter<JaggedEdge>()
            .ActivateOnEnter<ControlTowerRaidwide>()
            .ActivateOnEnter<ControlTower>()
            .ActivateOnEnter<Towerfall>()
            .ActivateOnEnter<ExtremeEdge>()
            .ActivateOnEnter<Hammerfall>()
            .ActivateOnEnter<CommandTowerKnockback>()
            .ActivateOnEnter<CommandTowerSpawn>()
            .ActivateOnEnter<CommandTower>()
            .ActivateOnEnter<EarthShaker>()
            .ActivateOnEnter<FallingRock>()
            .ActivateOnEnter<Landwaster>()
            .ActivateOnEnter<RockCutter>()
            .ActivateOnEnter<Demolish>()
            .ActivateOnEnter<PennantstoneGolem>()
            .ActivateOnEnter<SubmissionTower>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 281, NameID = 6922)]
public class A12HashmalBringerOfOrder(ModuleInit init) : BossModule(init, new(-320, -46), new ArenaBoundsCircle(29.5f));

