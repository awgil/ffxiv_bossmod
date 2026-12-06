namespace BossMod.RealmReborn.Dungeon.D18CopperbellHard.D183Ouranos;

public enum OID : uint
{
    Boss = 0x952, // R3.420, x1
    AbyssWorm = 0x953, // R4.500, x2
    AbyssWorm1 = 0x954, // R0.500, x3
    HecatoncheirRocksplitter = 0xA7A, // R1.900, x4
    Actor1E9004 = 0x1E9004, // R2.000, x6, EventObj type
    CrystallizedRock = 0x1E90CE, // R0.500, x2, EventObj type, round the room's edge, five at once (CE-D2)
    CrystallizedRock3 = 0x1E90CF, // R0.500, EventObj type
    CrystallizedRock4 = 0x1E90D0, // R0.500, EventObj type
    CrystallizedRock1 = 0x1E90D1, // R0.500, x2, EventObj type
    CrystallizedRock2 = 0x1E90D2, // R0.500, x2, EventObj type
}

public enum SID : uint
{
    Carrying = 404, // player, extra 3 while carrying a Crystallized Rock
}

public enum AID : uint
{
    SmiteOfRage = 421, // HecatoncheirRocksplitter->self, no cast, single-target
    TrueThrust = 722, // HecatoncheirRocksplitter->player, no cast, single-target
    AutoAttack = 871, // HecatoncheirRocksplitter->player, no cast, single-target
    AutoAttack1 = 872, // Boss->player, no cast, single-target
    GrandSlam = 989, // Boss->self, no cast, range 6+R ?-degree cone
    MercurialStrike = 1686, // Boss->self, 3.0s cast, range 6+R circle
    PowerAttack = 1687, // Boss->location, 2.0s cast, range 8 circle
    ImpactRoar = 1688, // Boss->self, 4.0s cast, range 40 ???
    SandPillar = 1689, // AbyssWorm1->location, no cast, range 4 circle
    Earthbreak = 1835, // AbyssWorm->self, no cast, range 6+R circle
    BottomlessDesert = 1838, // AbyssWorm1->self, no cast, pulls everyone in, heavy raidwide
}

public enum IconID : uint
{
    CrystallizedRock = 1, // player, carrying a Crystallized Rock
}

class ImpactRoar(BossModule module) : Components.RaidwideCast(module, AID.ImpactRoar);
class MercurialStrike(BossModule module) : Components.StandardAOEs(module, AID.MercurialStrike, 9.42f);
class PowerAttack(BossModule module) : Components.StandardAOEs(module, AID.PowerAttack, 8);

class SandPillar(BossModule module) : Components.GenericAOEs(module, AID.SandPillar)
{
    private static readonly AOEShapeCircle _shape = new(4);
    public static readonly WPos[] Path = [new(-100.7f, 11.0f), new(-100.7f, 14.5f), new(-100.8f, 18.2f), new(-100.0f, 20.2f), new(-96.4f, 19.1f), new(-92.5f, 18.0f), new(-90.5f, 16.0f), new(-88.8f, 13.0f), new(-87.0f, 9.8f), new(-85.4f, 6.9f), new(-86.2f, 3.6f), new(-87.1f, 0.2f), new(-88.0f, -3.2f), new(-90.9f, -4.9f), new(-93.8f, -6.5f), new(-96.7f, -8.0f), new(-99.7f, -9.6f), new(-102.5f, -8.6f), new(-106.1f, -7.4f), new(-109.5f, -6.2f), new(-112.0f, -4.5f), new(-113.5f, -1.2f), new(-115.0f, 2.0f), new(-116.5f, 5.2f), new(-115.3f, 8.3f), new(-113.8f, 11.6f), new(-112.5f, 14.9f), new(-110.5f, 17.0f), new(-107.1f, 18.5f), new(-103.9f, 19.9f), new(-100.9f, 20.7f), new(-97.6f, 19.7f), new(-93.9f, 18.4f), new(-91.2f, 17.4f), new(-89.4f, 14.2f), new(-87.7f, 11.1f), new(-85.9f, 7.9f), new(-85.9f, 5.1f), new(-86.8f, 1.4f), new(-87.7f, -1.9f), new(-89.5f, -4.2f), new(-92.7f, -5.8f), new(-95.5f, -7.4f), new(-98.6f, -9.0f), new(-101.0f, -9.2f), new(-104.8f, -7.8f), new(-108.1f, -6.7f), new(-111.5f, -5.4f), new(-112.8f, -2.5f), new(-114.4f, 0.9f), new(-115.9f, 4.0f), new(-115.8f, 7.1f), new(-114.4f, 10.3f), new(-113.0f, 13.6f), new(-111.7f, 16.4f), new(-108.4f, 17.9f), new(-105.1f, 19.4f), new(-102.0f, 20.9f), new(-98.9f, 20.1f), new(-95.6f, 19.0f), new(-92.0f, 17.9f), new(-90.2f, 15.6f), new(-88.5f, 12.4f), new(-86.7f, 9.3f), new(-85.5f, 6.5f), new(-86.4f, 3.0f), new(-87.3f, -0.5f), new(-88.3f, -3.6f), new(-91.5f, -5.2f), new(-94.6f, -6.8f), new(-97.4f, -8.3f), new(-99.8f, -9.6f), new(-103.3f, -8.3f), new(-106.8f, -7.1f), new(-110.2f, -6.0f), new(-112.3f, -3.8f), new(-113.8f, -0.5f), new(-115.3f, 2.8f), new(-116.3f, 5.7f), new(-114.9f, 9.0f), new(-113.5f, 12.3f), new(-112.2f, 15.7f), new(-109.7f, 17.4f), new(-107.6f, 15.7f), new(-105.3f, 12.9f), new(-103.2f, 10.0f)];
    private const float Step = 0.6f;
    private WPos _last;
    private DateTime _prevAt, _lastAt, _resurface;
    private int _index = -1;
    private readonly List<WPos> _trail = [];

    private IEnumerable<WPos> Guess(int count)
    {
        if (_trail.Count < 2)
            yield break;
        var step = _trail[^1] - _trail[^2];
        if (step.LengthSq() > 36)
            yield break;
        var turns = new List<float>();
        for (var i = Math.Max(2, _trail.Count - 6); i < _trail.Count; ++i)
            turns.Add(Angle.FromDirection(_trail[i] - _trail[i - 1]).Rad - Angle.FromDirection(_trail[i - 1] - _trail[i - 2]).Rad);
        var turn = turns.Count >= 2 ? Math.Clamp(turns.Average(t => new Angle(t).Normalized().Rad), -0.6f, 0.6f).Radians() : 15.Degrees();
        var p = _trail[^1];
        for (var k = 0; k < count; ++k)
        {
            step = step.Rotate(turn);
            p += step;
            yield return p;
        }
    }

    public WPos? LastPillar => Running ? _last : null;

    private bool Running => _lastAt != default && (WorldState.CurrentTime - _lastAt).TotalSeconds < 1.5;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_resurface != default)
        {
            for (var k = 0; k < 3; ++k)
                yield return new(_shape, Path[k], default, _resurface.AddSeconds(Step * k));
            yield break;
        }
        if (!Running)
            yield break;
        if (_index >= 0)
        {
            for (var k = 1; k <= 3 && _index + k < Path.Length; ++k)
                yield return new(_shape, Path[_index + k], default, _lastAt.AddSeconds(Step * k));
            if (_index + 3 < Path.Length)
                yield break;
        }
        var n = 0;
        foreach (var p in Guess(3))
            yield return new(_shape, p, default, _lastAt.AddSeconds(Step * ++n));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_resurface == default && !Running)
            return;
        var from = _resurface != default ? 0 : _index >= 0 ? _index + 3 : -1;
        if (from >= 0 && from < Path.Length - 1)
        {
            for (var i = from; i < Math.Min(from + 12, Path.Length - 1); ++i)
                Arena.AddLine(Path[i], Path[i + 1], ArenaColor.Danger);
            return;
        }
        var guess = Guess(15).ToList();
        for (var i = 3; i < guess.Count - 1; ++i)
            Arena.AddLine(guess[i], guess[i + 1], ArenaColor.Danger);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _resurface = default;
            _prevAt = _lastAt;
            (_last, _lastAt) = (spell.TargetXZ, WorldState.CurrentTime);
            var newTrail = _prevAt == default || (_lastAt - _prevAt).TotalSeconds > 1.5;
            if (newTrail)
                _trail.Clear();
            _trail.Add(_last);
            if (_trail.Count > 8)
                _trail.RemoveAt(0);
            var next = _index + 1;
            if (_index >= 0 && next < Path.Length && Path[next].InCircle(_last, 1.5f))
                _index = next;
            else
                _index = newTrail && Path[0].InCircle(_last, 1.5f) ? 0 : -1;
        }
        else if (spell.Action.ID == (uint)AID.BottomlessDesert)
        {
            _resurface = WorldState.FutureTime(3.2f);
            _index = -1;
        }
    }
}

class BottomlessDesert(BossModule module) : BossComponent(module)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        var at = ((D183Ouranos)Module).FodderSearch;
        var left = (at.AddSeconds(22.1f) - WorldState.CurrentTime).TotalSeconds;
        if (at != default && left > -1)
            hints.Add($"Put a Crystallized Rock in the sand! Bottomless Desert in {Math.Max(0, left):f0}s");
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.BottomlessDesert)
            ((D183Ouranos)Module).FodderSearch = default;
    }
}

class Fodder(BossModule module) : BossComponent(module)
{
    private static readonly uint[] _rocks = [(uint)OID.CrystallizedRock, (uint)OID.CrystallizedRock1, (uint)OID.CrystallizedRock2, (uint)OID.CrystallizedRock3, (uint)OID.CrystallizedRock4];
    private readonly List<Actor> _placed = [];
    private DateTime _lastDrop;
    private WPos? _spot;

    private bool Searching => ((D183Ouranos)Module).FodderSearch is var at && at != default && at.AddSeconds(22.1f) > WorldState.CurrentTime && _fedAt < at;
    private DateTime _fedAt;
    private IEnumerable<Actor> Rocks => WorldState.Actors.Where(a => _rocks.Contains(a.OID) && a.IsTargetable && !_placed.Contains(a));

    private WPos FeedSpot(Actor actor)
    {
        var last = Module.FindComponent<SandPillar>()?.LastPillar;
        return SandPillar.Path.Where(p => last == null || !p.InCircle(last.Value, 10)).MinBy(p => (p - actor.Position).LengthSq());
    }

    private bool Runner(Actor actor, WPos at)
        => actor.Role != Role.Healer && Raid.WithoutSlot().Where(p => p.Role != Role.Healer).MinBy(p => (p.Position - at).LengthSq()) == actor;

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Carrying && actor.Type == ActorType.Player)
            _spot = FeedSpot(actor);
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Carrying && actor.Type == ActorType.Player)
        {
            _lastDrop = WorldState.CurrentTime;
            _spot = null;
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (_rocks.Contains(actor.OID) && (WorldState.CurrentTime - _lastDrop).TotalSeconds < 1)
        {
            _placed.Add(actor);
            _fedAt = WorldState.CurrentTime;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.FindStatus(SID.Carrying) != null)
        {
            var spot = _spot ??= FeedSpot(actor);
            hints.GoalZones.Add(AIHints.GoalProximity(spot, 2, 10));
            if (actor.Position.InCircle(spot, 2.5f))
                hints.ActionsToExecute.Push(ActionDefinitions.IDGeneralSetDown, actor, ActionQueue.Priority.High);
            return;
        }
        if (!Searching || Raid.WithoutSlot().Any(p => p.FindStatus(SID.Carrying) != null))
            return;
        if (Rocks.MinBy(r => (r.Position - actor.Position).LengthSq()) is { } rock && Runner(actor, rock.Position))
            hints.InteractWithTarget = rock;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus(SID.Carrying) != null && _spot is { } spot)
            hints.Add(actor.Position.InCircle(spot, 2.5f) ? "Set Down the rock now!" : "Carry the rock to the green circle on the worm's sand", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (pc.FindStatus(SID.Carrying) != null && _spot is { } spot)
            Arena.AddCircle(spot, 2, ArenaColor.Safe);
        foreach (var r in Rocks)
            Arena.Actor(r, Searching ? ArenaColor.Safe : ArenaColor.Object, true);
    }
}

class WormSurfacing(BossModule module) : Components.GenericAOEs(module, AID.Earthbreak)
{
    private static readonly AOEShapeCircle _shape = new(11);
    private static readonly uint[] _rocks = [(uint)OID.CrystallizedRock, (uint)OID.CrystallizedRock1, (uint)OID.CrystallizedRock2, (uint)OID.CrystallizedRock3, (uint)OID.CrystallizedRock4];
    private readonly List<(WPos Spot, DateTime Placed)> _spots = [];
    private DateTime _lastDrop;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _spots.Select(s => new AOEInstance(_shape, s.Spot, default, s.Placed.AddSeconds(5)));

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Carrying && actor.Type == ActorType.Player)
            _lastDrop = WorldState.CurrentTime;
    }

    public override void OnActorCreated(Actor actor)
    {
        if (_rocks.Contains(actor.OID) && (WorldState.CurrentTime - _lastDrop).TotalSeconds < 1)
            _spots.Add((actor.Position, WorldState.CurrentTime));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _spots.RemoveAll(s => s.Spot.InCircle(caster.Position, 4));
        }
    }

    public override void Update() => _spots.RemoveAll(s => s.Placed.AddSeconds(9) < WorldState.CurrentTime);
}

class HecatoncheirRocksplitterAdds(BossModule module) : Components.Adds(module, (uint)OID.HecatoncheirRocksplitter, 1);

class D183OuranosStates : StateMachineBuilder
{
    public D183OuranosStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<HecatoncheirRocksplitterAdds>()
            .ActivateOnEnter<ImpactRoar>()
            .ActivateOnEnter<MercurialStrike>()
            .ActivateOnEnter<PowerAttack>()
            .ActivateOnEnter<SandPillar>()
            .ActivateOnEnter<BottomlessDesert>()
            .ActivateOnEnter<Fodder>()
            .ActivateOnEnter<WormSurfacing>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 18, NameID = 2289)]
public class D183Ouranos : BossModule
{
    private static readonly WPos ArenaCenter = new(-95.9f, 13.6f);
    private static readonly ArenaBoundsCustom ArenaShape = new(46, new([new RelPolygonWithHoles([new(0.9f, -42.28f), new(1.27f, -36.54f), new(4.83f, -36.85f), new(5.26f, -33.87f), new(8.42f, -31.54f), new(8.18f, -28.67f), new(10.85f, -24.85f), new(15.27f, -25.37f), new(19.46f, -19.6f), new(18.38f, -17.06f), new(21.4f, -15.6f), new(19.65f, -6.75f), new(21.14f, -3.85f), new(24.01f, -3.85f), new(25.31f, -0.11f), new(32f, 4.14f), new(35.9f, 3.57f), new(35.9f, 7.45f), new(38.03f, 9.58f), new(34.42f, 15.27f), new(34.73f, 17.73f), new(22.2f, 12.68f), new(20.66f, 14.21f), new(20.94f, 17.37f), new(16.61f, 17.63f), new(15.43f, 18.81f), new(16.9f, 21.42f), new(21.88f, 21.92f), new(23.4f, 25.93f), new(19.23f, 26.9f), new(16.32f, 30.42f), new(16.3f, 33.43f), new(12.78f, 33.16f), new(9.94f, 36.26f), new(10.8f, 40.85f), new(12.03f, 42.35f), new(0.4f, 42.35f), new(-2.97f, 38.77f), new(0.08f, 37.87f), new(-0.12f, 36.86f), new(0.59f, 34.9f), new(-4.67f, 32.71f), new(-4.47f, 27.53f), new(-2.49f, 25.72f), new(-5.06f, 24.9f), new(-6.16f, 23.93f), new(-7.75f, 23.15f), new(-15.03f, 23.94f), new(-16.19f, 26.21f), new(-18.64f, 25.86f), new(-20.34f, 25.15f), new(-22.6f, 23.04f), new(-27.58f, 24.5f), new(-29.62f, 21f), new(-26.62f, 17.53f), new(-28.81f, 11.88f), new(-31.18f, 10.85f), new(-30.6f, 4.09f), new(-34.88f, 0.48f), new(-28.85f, -5.47f), new(-29.55f, -7.56f), new(-37.57f, -10.84f), new(-38f, -14.6f), new(-35.38f, -14.68f), new(-35.69f, -16.9f), new(-27.11f, -17.18f), new(-19.39f, -24.84f), new(-15.42f, -41.56f)])]));

    private readonly EventSubscription _log;
    public DateTime FodderSearch;

    public D183Ouranos(ModuleInit init) : base(init, ArenaCenter, ArenaShape)
    {
        _log = WorldState.SystemLogMessage.Subscribe(m =>
        {
            if (m.MessageId == 2217)
                FodderSearch = WorldState.CurrentTime;
        });
    }

    protected override void Dispose(bool disposing)
    {
        _log.Dispose();
        base.Dispose(disposing);
    }
}
