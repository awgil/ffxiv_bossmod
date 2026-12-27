namespace BossMod.Heavensward.Dungeon.D07Neverreap.D073Waukkeon;

public enum OID : uint
{
    Boss = 0xF83, // R4.375, x1
    Helper = 0x19A, // R0.500, x38
    DivineWind = 0xF84, // R1.000, x8
    DivineMist = 0xF85, // R0.800, x3
    DivineGale = 0x10DB, // R0.800, x6
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    Water = 971, // DivineMist->player, 1.0s cast, single-target
    StrongWind = 4113, // Helper->self, no cast, range 4 ???
    DeepDepression = 4114, // Boss->self, no cast, single-target
    VacuumWave = 4115, // Helper->self, no cast, range 5 circle
    Turbine = 4116, // Boss->self, 5.0s cast, range 40 circle
    FinRays = 4117, // Boss->self, no cast, range 9+R ?-degree cone
    Ability74Degrees = 4118, // Boss->player, no cast, single-target
    Overflow = 4119, // Boss->self, no cast, range 40 circle
    Aero = 5094, // DivineGale->player, 1.0s cast, single-target
}

public enum IconID : uint
{
    Icon1 = 1, // player
}

class Water(BossModule module) : Components.SingleTargetCast(module, AID.Water);
class Turbine(BossModule module) : Components.RaidwideCast(module, AID.Turbine);
class Aero(BossModule module) : Components.SingleTargetCast(module, AID.Aero);

class Ability74Degrees(BossModule module) : BossComponent(module)
{
    private Actor? _target;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Icon1)
            _target = actor;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Ability74Degrees)
            _target = null;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor == _target)
            hints.Add("Divine Mist appears on you!", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_target != null)
            Arena.AddCircle(_target.Position, 1.5f, ArenaColor.Object);
    }
}

class Mover
{
    private readonly Dictionary<ulong, Queue<(DateTime at, WPos pos)>> _tracks = [];

    public void Sample(DateTime now, IEnumerable<Actor> actors)
    {
        foreach (var a in actors)
        {
            if (!_tracks.TryGetValue(a.InstanceID, out var q))
                _tracks[a.InstanceID] = q = [];
            q.Enqueue((now, a.Position));
            while (q.Count > 1 && (now - q.Peek().at).TotalSeconds > 0.5f)
                q.Dequeue();
        }
    }

    public WDir Velocity(DateTime now, Actor a)
    {
        if (!_tracks.TryGetValue(a.InstanceID, out var q) || q.Count == 0)
            return default;
        var (at, pos) = q.Peek();
        var dt = (float)(now - at).TotalSeconds;
        var v = dt > 0.2f ? (a.Position - pos) / dt : default;
        return v.LengthSq() > 1 ? v : default;
    }
}

class VacuumWave(BossModule module) : Components.GenericAOEs(module, AID.VacuumWave)
{
    private bool _active;
    private readonly Mover _mover = new();
    private const float Radius = 6;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (!_active)
            yield break;
        var boss = Module.PrimaryActor;
        yield return new(new AOEShapeCircle(Radius), boss.Position, default, WorldState.FutureTime(0.5f));
        var v = _mover.Velocity(WorldState.CurrentTime, boss);
        if (v != default)
        {
            var dir = v.Normalized();
            var len = Arena.Bounds.IntersectRay(boss.Position - Arena.Center, dir);
            if (len > 0)
                yield return new(new AOEShapeRect(len, Radius), boss.Position, Angle.FromDirection(dir), WorldState.FutureTime(1));
        }
    }

    public override void Update()
    {
        if (_active)
            _mover.Sample(WorldState.CurrentTime, [Module.PrimaryActor]);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.DeepDepression)
            _active = true;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Turbine)
            _active = false;
    }
}

class DivineWind(BossModule module) : Components.GenericAOEs(module, AID.StrongWind)
{
    private readonly IReadOnlyList<Actor> _winds = module.Enemies(OID.DivineWind);
    private readonly Mover _mover = new();
    private static readonly AOEShapeCircle _shape = new(6);
    private const float Lookahead = 3;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var w in _winds.Where(w => !w.IsDead))
        {
            yield return new(_shape, w.Position);
            var v = _mover.Velocity(WorldState.CurrentTime, w);
            if (v != default)
                yield return new(new AOEShapeRect(v.Length() * Lookahead, _shape.Radius), w.Position, Angle.FromDirection(v), WorldState.FutureTime(1));
        }
    }

    public override void Update() => _mover.Sample(WorldState.CurrentTime, _winds.Where(w => !w.IsDead));
}

class TurbineKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.Turbine, 15);

class DivineMistAdds(BossModule module) : Components.Adds(module, (uint)OID.DivineMist, 2);
class DivineGaleAdds(BossModule module) : Components.Adds(module, (uint)OID.DivineGale, 1);

class D073WaukkeonStates : StateMachineBuilder
{
    public D073WaukkeonStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DivineMistAdds>()
            .ActivateOnEnter<DivineGaleAdds>()
            .ActivateOnEnter<Water>()
            .ActivateOnEnter<Turbine>()
            .ActivateOnEnter<TurbineKnockback>()
            .ActivateOnEnter<Aero>()
            .ActivateOnEnter<Ability74Degrees>()
            .ActivateOnEnter<DivineWind>()
            .ActivateOnEnter<VacuumWave>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 33, NameID = 3740)]
public class D073Waukkeon(ModuleInit init) : BossModule(init, new(171.7f, -341.7f), new ArenaBoundsCircle(18));
