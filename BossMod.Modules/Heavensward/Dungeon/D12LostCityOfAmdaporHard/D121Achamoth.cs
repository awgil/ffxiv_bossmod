namespace BossMod.Heavensward.Dungeon.D12LostCityOfAmdaporHard.D121Achamoth;

public enum OID : uint
{
    Boss = 0x14CF,
    WhisperOfExistence = 0x1510,
    ToxicSquama = 0x14D0,
    PollenPuddle = 0x1E9F40
}

public enum AID : uint
{
    AutoAttack = 872,

    Proboscis = 5572,
    NeuroSquama = 5573,
    PsychoSquama = 5574,
    ToxicSquamaVisual = 5575,
    Dissipate = 5576,
    Enthrallment = 5571
}

public enum SID : uint
{
    VulnerabilityUp = 714,
    Heavy = 240
}

public enum IconID : uint
{
    ToxicSquama = 1
}

public enum TetherID : uint
{
    ToxicSquama = 17
}

class NeuroSquama(BossModule module) : Components.RaidwideCast(module, AID.NeuroSquama);
class Enthrallment(BossModule module) : Components.StandardAOEs(module, AID.Enthrallment, new AOEShapeCone(30.5f, 45f.Degrees()));
class PsychoSquama(BossModule module) : Components.StandardAOEs(module, AID.PsychoSquama, new AOEShapeCone(33.6f, 45f.Degrees()));

class NeuroSquamaFacing(BossModule module) : Components.CastCounter(module, AID.NeuroSquama)
{
    private DateTime _activation;
    private DateTime _expire = DateTime.MaxValue;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _activation = Module.CastFinishAt(spell);
            _expire = DateTime.MaxValue;
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _expire = WorldState.FutureTime(2.5f);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.WhisperOfExistence)
        {
            _activation = default;
        }
    }

    public override void Update()
    {
        if (WorldState.CurrentTime > _expire)
        {
            _activation = default;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_activation != default)
        {
            hints.Add("Go to the wall and face out so your ghost's cone points away!");
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_activation != default)
        {
            hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 15), _activation);
            hints.ForbiddenDirections.Add((Angle.FromDirection(Arena.Center - actor.Position), 135.Degrees(), _activation));
        }
    }
}

class ToxicCloud(BossModule module) : Components.GenericAOEs(module, AID.Dissipate)
{
    private readonly IReadOnlyList<Actor> _clouds = module.Enemies(OID.ToxicSquama);
    private readonly Dictionary<ulong, ulong> _targets = [];
    private static readonly AOEShapeCircle _circle = new(4);

    private Actor? Target(Actor cloud) => _targets.TryGetValue(cloud.InstanceID, out var t) ? WorldState.Actors.Find(t) : null;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var c in _clouds.Where(c => !c.IsDead))
        {
            yield return new(_circle, c.Position);
            if (Target(c) is Actor t && t != actor && (t.Position - c.Position).Length() is var len && len > 0.5f)
                yield return new(new AOEShapeRect(len, 4), c.Position, Angle.FromDirection(t.Position - c.Position));
        }
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID != (uint)TetherID.ToxicSquama)
            return;
        if ((OID)source.OID == OID.ToxicSquama)
            _targets[source.InstanceID] = tether.Target;
        else if (WorldState.Actors.Find(tether.Target) is Actor cloud && (OID)cloud.OID == OID.ToxicSquama)
            _targets[cloud.InstanceID] = source.InstanceID;
    }

    public override void OnActorDestroyed(Actor actor) => _targets.Remove(actor.InstanceID);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_clouds.Any(c => !c.IsDead && Target(c) == actor))
            hints.Add("Kite the cloud away from the party!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var c in _clouds.Where(c => !c.IsDead && Target(c) == actor))
            hints.AddForbiddenZone(ShapeDistance.Circle(c.Position, 9), WorldState.FutureTime(1));
    }
}

class GhostCones(BossModule module) : Components.GenericAOEs(module)
{
    private const float Lead = 1.5f;

    private readonly IReadOnlyList<Actor> _ghosts = module.Enemies(OID.WhisperOfExistence);
    private static readonly AOEShapeCone _cone = new(30.5f, 45.Degrees());
    private int _sets;
    private DateTime _lastSpawn;
    private DateTime _nextCast;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var risky = _nextCast != default && WorldState.FutureTime(Lead) >= _nextCast;
        return _ghosts.Where(g => !g.IsDead && g.CastInfo == null).Select(g => new AOEInstance(_cone, g.Position, g.Rotation, _nextCast.AddSeconds(3), Risky: risky));
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID != OID.WhisperOfExistence)
            return;
        if (WorldState.CurrentTime > _lastSpawn.AddSeconds(2))
        {
            ++_sets;
            _nextCast = WorldState.FutureTime(_sets == 1 ? 8.3f : 5.7f);
        }
        _lastSpawn = WorldState.CurrentTime;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Enthrallment)
            _nextCast = WorldState.FutureTime(_sets == 1 ? 10 : 21);
    }
}

class PollenPuddle(BossModule module) : Components.Voidzone(module, 6f, (uint)OID.PollenPuddle, a => a.EventState == 7);

class D121AchamothStates : StateMachineBuilder
{
    public D121AchamothStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<NeuroSquama>()
            .ActivateOnEnter<NeuroSquamaFacing>()
            .ActivateOnEnter<Enthrallment>()
            .ActivateOnEnter<PsychoSquama>()
            .ActivateOnEnter<PollenPuddle>()
            .ActivateOnEnter<ToxicCloud>()
            .ActivateOnEnter<GhostCones>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 140, NameID = 4744)]
public class D121Achamoth(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(-220f, -259.5f), new(-212.7f, -260.9f), new(-205.1f, -266.1f), new(-201f, -272.2f), new(-200.7f, -286.2f), new(-201.1f, -287.9f),
        new(-206.1f, -294.9f), new(-211.8f, -298.7f), new(-220f, -300.5f), new(-228.2f, -298.7f), new(-233.9f, -294.9f), new(-235.1f, -293.6f), new(-238.9f, -287.9f), new(-239.1f, -274f),
        new(-239f, -272.2f), new(-234.9f, -266.1f), new(-233.5f, -264.9f), new(-227.3f, -260.9f)];
    private static readonly WPos ArenaCenter = new(-219.9f, -280.0f);
    private static readonly ArenaBoundsCustom arena = new(20.6f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));
}
