namespace BossMod.RealmReborn.Dungeon.D22BrayfloxHard.D222MagitekVangob;

public enum OID : uint
{
    Boss = 0xAE9, // R3.500, x1
    Helper = 0x1B2, // R0.500, x14, one moves onto each ceruleum puddle and casts its explosion
    IlluminatiGlider = 0xAEA, // R0.700, add
    IlluminatiSoldier = 0xAEB, // R0.700, x1, untargetable, throws the ceruleum barrels
    Ceruleum = 0x1E909F, // R0.500, EventObj type, a puddle where a barrel landed
}

public enum AID : uint
{
    AutoAttack = 870, // IlluminatiGlider->player, no cast, single-target
    AutoAttack1 = 872, // Boss->player, no cast, single-target
    Career = 1918, // Boss->player, no cast, single-target, the rush ~7s after the crosshair icon
    BombToss = 1921, // IlluminatiGlider->location, 3.0s cast, range 6 circle
    NeedleBurst = 1924, // Boss->self, no cast, range 50 circle
    BarrelToss = 1926, // IlluminatiSoldier->location, no cast, range 1 circle, leaves a puddle
    CeruleumExplosion = 1927, // Helper->self, no cast, range 8 circle
    GliderRam = 1929, // IlluminatiGlider->self, no cast, range 2 circle
    CermetDrill = 1939, // Boss->self, no cast, range 6+R width 5 rect, at the tank
    DrillCannons = 1940, // Boss->self, 2.0s cast, range 30+R width 5 rect
    Oversurge = 2177, // Boss->self, 5.0s cast, range 1+R circle (doesn't set off the puddles)
}

public enum IconID : uint
{
    Career = 1, // player
}

class BombToss(BossModule module) : Components.StandardAOEs(module, AID.BombToss, 6);
class DrillCannons(BossModule module) : Components.StandardAOEs(module, AID.DrillCannons, new AOEShapeRect(33.5f, 2.5f));
class Oversurge(BossModule module) : Components.StandardAOEs(module, AID.Oversurge, 4.5f);
class Gliders(BossModule module) : Components.Adds(module, (uint)OID.IlluminatiGlider, 1);

class Ceruleum(BossModule module) : Components.GenericAOEs(module, AID.CeruleumExplosion)
{
    private static readonly AOEShapeCircle _shape = new(8);
    private readonly List<(Actor puddle, DateTime spawn)> _puddles = [];
    private readonly List<Actor> _igniters = [];
    private const float Blast = 6;

    private IEnumerable<Actor> Ready => _puddles.Where(p => !p.puddle.IsDestroyed && p.spawn.AddSeconds(2) <= WorldState.CurrentTime).Select(p => p.puddle);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var ready = Ready.ToList();
        var hit = new HashSet<Actor>();
        var activation = DateTime.MaxValue;
        foreach (var c in _igniters)
        {
            if (c.CastInfo == null)
                continue;
            var at = c.CastInfo.LocXZ;
            foreach (var p in ready.Where(p => p.Position.InCircle(at, Blast + 8)))
                hit.Add(p);
            activation = activation < Module.CastFinishAt(c.CastInfo, 1) ? activation : Module.CastFinishAt(c.CastInfo, 1);
        }
        for (var grew = hit.Count > 0; grew;)
        {
            grew = false;
            foreach (var p in ready.Where(p => !hit.Contains(p) && hit.Any(h => h.Position.InCircle(p.Position, 16))).ToList())
                grew = hit.Add(p);
        }
        foreach (var p in hit)
            yield return new(_shape, p.Position, default, activation);
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.Ceruleum)
            _puddles.Add((actor, WorldState.CurrentTime));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.BombToss)
            _igniters.Add(caster);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.BombToss)
            _igniters.Remove(caster);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _puddles.RemoveAll(p => p.puddle.Position.InCircle(caster.Position, 1));
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        base.DrawArenaBackground(pcSlot, pc);
        foreach (var p in _puddles.Where(p => !p.puddle.IsDestroyed))
            Arena.AddCircle(p.puddle.Position, 8, ArenaColor.Object);
    }
}

class Career(BossModule module) : BossComponent(module)
{
    private Actor? _target;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Career)
            _target = actor;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Career)
            _target = null;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_target != null)
            hints.Add($"Career: the boss rushes {_target.Name}");
    }
}

class D222MagitekVangobStates : StateMachineBuilder
{
    public D222MagitekVangobStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Gliders>()
            .ActivateOnEnter<BombToss>()
            .ActivateOnEnter<DrillCannons>()
            .ActivateOnEnter<Oversurge>()
            .ActivateOnEnter<Ceruleum>()
            .ActivateOnEnter<Career>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 20, NameID = 2549)]
public class D222MagitekVangob(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-10.4f, -162.6f);
    private static readonly ArenaBoundsCustom ArenaShape = new(28, new([new RelPolygonWithHoles([new(-10.73f, -24.15f), new(-10.45f, -23.64f), new(-7.47f, -21.9f), new(-6.14f, -21.9f), new(-3.4f, -22.4f), new(-2.17f, -22.4f), new(-0.34f, -22.92f), new(1.97f, -22.15f), new(3.27f, -22.15f), new(4.15f, -21.71f), new(4.15f, -20.7f), new(6.26f, -20.89f), new(8.25f, -21.89f), new(10.43f, -22.16f), new(12.76f, -21.58f), new(15.13f, -16.3f), new(15.34f, -15.02f), new(16.07f, -14.79f), new(16.25f, -14.04f), new(16.69f, -14.19f), new(18.1f, -13.48f), new(18.6f, -10.45f), new(20.49f, -9.27f), new(21.24f, -8.27f), new(23.07f, -7.23f), new(23.66f, -5.19f), new(23.15f, -1.14f), new(23.41f, 1.93f), new(19.08f, 12.87f), new(16.82f, 15.37f), new(14.99f, 18.25f), new(10.67f, 20.02f), new(7.88f, 22.31f), new(0.96f, 24.1f), new(-0.74f, 24.1f), new(-2.63f, 22.91f), new(-4.29f, 23.75f), new(-5.89f, 21.1f), new(-7.35f, 21.1f), new(-9.69f, 17.97f), new(-11.5f, 16.94f), new(-12.32f, 14.78f), new(-13.3f, 13.07f), new(-15f, 9.17f), new(-16.81f, 7.89f), new(-17.32f, 5.01f), new(-17.82f, 4.04f), new(-18.54f, 1.6f), new(-20.33f, -0.19f), new(-22.7f, -0.72f), new(-23.63f, -2.05f)])]));
}
