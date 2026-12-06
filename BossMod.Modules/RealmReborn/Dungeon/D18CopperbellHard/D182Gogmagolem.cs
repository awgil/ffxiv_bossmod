namespace BossMod.RealmReborn.Dungeon.D18CopperbellHard.D182Gogmagolem;

public enum OID : uint
{
    Boss = 0x94D, // R2.200, x1
    Biggy = 0x94E, // R0.600, x1, spawns dead where Gogmagolem died, gets up ~8s later and must be killed before the room unseals
    ImprovedBlastingDevice = 0xA65, // R1.500, x1, spawns with Biggy, who smashes it
    BlastingCap = 0x94F, // R0.600, x4
    KindlingSprite = 0x951, // R0.800, x6
    ShatteringCap = 0x950, // R1.500, appears when Biggy smashes the Improved Blasting Device
    WaymakerBomb = 0xA7B, // R0.500, x1
    WaymakerBomb1 = 0x1E8FB7, // R0.500, x6, EventObj type
    BlastingDeviceObj = 0x1E8FB6, // R0.500, EventObj type, the Improved Blasting Device at (39.6,113.6): targetable when it can make a bomb
    EarthenHeartFire = 0x1E8FEA, // R0.500, EventObj type, left where Earthen Heart lands ~2s after, for ~23s
}

public enum SID : uint
{
    Carrying = 404, // player, carrying something: extra 1 a Waymaker Bomb (this fight), 3 a Crystallized Rock (Ouranos)
}

public enum AID : uint
{
    Romp = 399, // Biggy->self, 2.5s cast, range 6+R 90-degree cone
    StoneSkull = 443, // Boss->player, no cast, single-target
    AutoAttack = 872, // Boss->player, no cast, single-target
    Fire = 966, // KindlingSprite->player, 1.0s cast, single-target
    Rockslide = 1681, // Boss->self, no cast, range 45+R width 8 rect
    Plaincracker = 1682, // Boss->self, 1.0s cast, range 6+R circle
    EarthenHeart = 1683, // Boss->location, 2.5s cast, range 6 circle
    DarkFireIII = 1685, // KindlingSprite->location, no cast, range 5 circle
    Burst = 1691, // WaymakerBomb->location, no cast, range 6 circle
    SelfDestruct = 1693, // BlastingCap->self, 2.0s cast, range 6+R circle
    ShatteringSelfDestruct = 1684, // ShatteringCap->self, 3.7s cast, range 20 circle
}

public enum IconID : uint
{
    Icon1 = 1, // player
}

class Plaincracker(BossModule module) : Components.StandardAOEs(module, AID.Plaincracker, 8.2f);
class EarthenHeart(BossModule module) : Components.StandardAOEs(module, AID.EarthenHeart, 6);
class SelfDestruct(BossModule module) : Components.StandardAOEs(module, AID.SelfDestruct, 6.6f);
class EarthenHeartFire(BossModule module) : Components.Voidzone(module, 6, (uint)OID.EarthenHeartFire);
class ShatteringSelfDestruct(BossModule module) : Components.StandardAOEs(module, AID.ShatteringSelfDestruct, 21.5f);
class ShatteringCap(BossModule module) : Components.Adds(module, (uint)OID.ShatteringCap, 2);
class Romp(BossModule module) : Components.StandardAOEs(module, AID.Romp, new AOEShapeCone(6.6f, 45.Degrees()));

class WaymakerBomb(BossModule module) : Components.GenericAOEs(module, AID.Burst)
{
    private static readonly AOEShapeCircle _shape = new(7);
    private const float Fuse = 14.8f;
    private DateTime _burst;
    private DateTime _lastDrop;
    private ulong _lastDropper;
    private readonly Dictionary<ulong, ulong> _setDownBy = [];

    private IEnumerable<Actor> Lying => WorldState.Actors.Where(a => a.OID == (uint)OID.WaymakerBomb1 && a.IsTargetable);
    private float Left => _burst == default ? float.MaxValue : (float)(_burst - WorldState.CurrentTime).TotalSeconds;
    private readonly List<(WPos Spot, DateTime Until)> _hearts = [];
    private bool InFire(WPos p) => Module.Enemies(OID.EarthenHeartFire).Any(f => p.InCircle(f.Position, 6.5f)) || _hearts.Any(h => p.InCircle(h.Spot, 6.5f));

    private readonly Queue<(DateTime At, WPos Pos)> _track = [];
    private WPos Ahead()
    {
        var boss = Module.PrimaryActor;
        var (at, pos) = _track.Count > 0 ? _track.Peek() : (WorldState.CurrentTime, boss.Position);
        var dt = (float)(WorldState.CurrentTime - at).TotalSeconds;
        var v = dt > 0.3f ? (boss.Position - pos) / dt : default;
        var ahead = v.LengthSq() > 0.25f ? v * Math.Clamp(Left, 0, 4) : boss.Rotation.ToDirection() * 2;
        return Arena.ClampToBounds(boss.Position + ahead);
    }

    public override void Update()
    {
        _track.Enqueue((WorldState.CurrentTime, Module.PrimaryActor.Position));
        while (_track.Count > 0 && (WorldState.CurrentTime - _track.Peek().At).TotalSeconds > 1)
            _track.Dequeue();
        _hearts.RemoveAll(h => h.Until < WorldState.CurrentTime);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EarthenHeart)
            _hearts.Add((spell.LocXZ, Module.CastFinishAt(spell, 4)));
    }

    private bool Runner(Actor actor, WPos at)
        => actor.Role != Role.Healer && Raid.WithoutSlot().Where(p => p.Role != Role.Healer).MinBy(p => (p.Position - at).LengthSq()) == actor;

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Carrying && actor.Type == ActorType.Player)
        {
            _lastDrop = WorldState.CurrentTime;
            _lastDropper = actor.InstanceID;
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID != (uint)OID.WaymakerBomb1)
            return;
        if ((WorldState.CurrentTime - _lastDrop).TotalSeconds > 1)
            _burst = WorldState.FutureTime(Fuse);
        else
            _setDownBy[actor.InstanceID] = _lastDropper;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _burst = default;
        }
    }

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (Left > 5)
            yield break;
        foreach (var b in Lying)
            yield return new(_shape, b.Position, default, _burst);
        foreach (var p in Raid.WithoutSlot().Where(p => p != actor && p.FindStatus(SID.Carrying) != null))
            yield return new(_shape, p.Position, default, _burst);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        var boss = Module.PrimaryActor;
        if (boss.IsDead || !boss.IsTargetable)
            return;

        if (actor.FindStatus(SID.Carrying) != null)
        {
            var spot = Ahead();
            hints.GoalZones.Add(AIHints.GoalProximity(spot, 2, 10));
            if (Left <= 2.5f || Left <= 4.5f && actor.Position.InCircle(spot, 2.5f) && !InFire(actor.Position))
                hints.ActionsToExecute.Push(ActionDefinitions.IDGeneralSetDown, actor, ActionQueue.Priority.High);
            return;
        }
        if (Left < 6 || Raid.WithoutSlot().Any(p => p.FindStatus(SID.Carrying) != null))
            return;

        bool TheirsToLeave(Actor b) => _setDownBy.TryGetValue(b.InstanceID, out var by) && by != actor.InstanceID && b.Position.InCircle(boss.Position, 20);
        if (Lying.Where(b => !InFire(b.Position) && !TheirsToLeave(b)).MinBy(b => (b.Position - actor.Position).LengthSq()) is { } bomb)
        {
            if (Runner(actor, bomb.Position))
                hints.InteractWithTarget = bomb;
        }
        else if (!Lying.Any() && WorldState.Actors.FirstOrDefault(a => a.OID == (uint)OID.BlastingDeviceObj && a.IsTargetable) is { } device && !InFire(device.Position) && Runner(actor, device.Position))
        {
            hints.InteractWithTarget = device;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (actor.FindStatus(SID.Carrying) != null)
            hints.Add(Left <= 4.5f ? "Set Down next to Gogmagolem now and get 7y away!" : $"Take the bomb to Gogmagolem, Set Down with ~4s left ({Left:f0}s)", Left <= 4.5f);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var b in Lying)
            Arena.AddCircle(b.Position, _shape.Radius, ArenaColor.Object);
        foreach (var p in Raid.WithoutSlot().Where(p => p.FindStatus(SID.Carrying) != null))
            Arena.AddCircle(p.Position, _shape.Radius, ArenaColor.Object);
    }
}

class KindlingSpriteAdds(BossModule module) : Components.Adds(module, (uint)OID.KindlingSprite, 1);

class Biggy(BossModule module) : Components.Adds(module, (uint)OID.Biggy, 1);

class D182GogmagolemStates : StateMachineBuilder
{
    public D182GogmagolemStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<KindlingSpriteAdds>()
            .ActivateOnEnter<Biggy>()
            .ActivateOnEnter<WaymakerBomb>()
            .ActivateOnEnter<Plaincracker>()
            .ActivateOnEnter<EarthenHeart>()
            .ActivateOnEnter<SelfDestruct>()
            .ActivateOnEnter<EarthenHeartFire>()
            .ActivateOnEnter<ShatteringSelfDestruct>()
            .ActivateOnEnter<ShatteringCap>()
            .ActivateOnEnter<Romp>()
            .Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed && ((D182Gogmagolem)module).BiggyDone;
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 18, NameID = 2285)]
public class D182Gogmagolem(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private bool _biggyUp;
    private DateTime _bossDied;
    public bool BiggyDone { get; private set; }

    protected override void UpdateModule()
    {
        if (!PrimaryActor.IsDeadOrDestroyed)
            return;
        if (_bossDied == default)
            _bossDied = WorldState.CurrentTime;
        var biggy = Enemies(OID.Biggy).FirstOrDefault();
        if (biggy != null && biggy.IsTargetable && !biggy.IsDead)
            _biggyUp = true;
        BiggyDone = _biggyUp ? biggy == null || biggy.IsDead : (WorldState.CurrentTime - _bossDied).TotalSeconds > 15;
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.Biggy), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.ShatteringCap), ArenaColor.Enemy);
    }

    private static readonly WPos ArenaCenter = new(28.7f, 111.9f);
    private static readonly ArenaBoundsCustom ArenaShape = new(27, new([new RelPolygonWithHoles([new(11.25f, -22.85f), new(11.94f, -21.48f), new(10.93f, -20.8f), new(10.34f, -19.62f), new(10.7f, -18.73f), new(12.44f, -17.57f), new(11.57f, -15.84f), new(12.74f, -11.42f), new(16.03f, -8.65f), new(16.6f, -3.66f), new(20.9f, -3.92f), new(21.8f, -1.23f), new(21.8f, 0.21f), new(21.05f, 0.45f), new(21.05f, 3.64f), new(22.8f, 5.39f), new(22.8f, 7.6f), new(16.9f, 7.6f), new(19.55f, 5.82f), new(19.55f, 4.8f), new(18.85f, 4.1f), new(17.98f, 4.1f), new(16.8f, 5.08f), new(16.8f, 6.1f), new(14.72f, 6.1f), new(13.99f, 6.63f), new(13.72f, 7.74f), new(13.05f, 7.95f), new(13.05f, 8.56f), new(12.09f, 9.5f), new(12.35f, 10.79f), new(10.8f, 12.08f), new(10.8f, 12.56f), new(12.08f, 13.33f), new(11.55f, 19.02f), new(12.52f, 21.6f), new(10.75f, 21.6f), new(9.71f, 22.64f), new(8.31f, 22.36f), new(4.58f, 23.36f), new(0.92f, 22.8f), new(-0.14f, 19.61f), new(-2.09f, 17.66f), new(-0.9f, 15.87f), new(-0.53f, 14.55f), new(-2.69f, 13.04f), new(-5.19f, 12.13f), new(-6.02f, 12.46f), new(-6.4f, 13.95f), new(-8.37f, 12.47f), new(-6.95f, 10.21f), new(-6.99f, 9.63f), new(-7.34f, 9.75f), new(-7.93f, 10.94f), new(-12.8f, 9.65f), new(-14.24f, 11.45f), new(-15.06f, 10.21f), new(-16.64f, 9.31f), new(-20.05f, 8.37f), new(-21.45f, 7.98f), new(-21.76f, 6.1f), new(-22.76f, 4.77f), new(-22.74f, -3.07f), new(-22.32f, -3.58f), new(-21.7f, -4.32f), new(-21.7f, -5.89f), new(-20.05f, -5.9f), new(-19.34f, -5.9f), new(-14.24f, -9.05f), new(-14.51f, -10.38f), new(-13.75f, -10.88f), new(-14.02f, -12.18f), new(-12.88f, -12.74f), new(-12.15f, -15.67f), new(-10.16f, -17.41f), new(-9.9f, -19.3f), new(-7.74f, -19.84f), new(-6.48f, -21.62f), new(-0.88f, -22.37f), new(-0.08f, -22.85f), new(0.68f, -23.31f), new(11.04f, -23.27f)])]));
}
