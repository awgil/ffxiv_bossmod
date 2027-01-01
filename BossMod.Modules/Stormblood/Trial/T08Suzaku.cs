namespace BossMod.Stormblood.Trial.T08Suzaku;

public enum OID : uint
{
    Boss = 0x2459, // R2.800, x1
    Helper = 0x233C, // R0.500, x8, Helper type
    ScarletLady = 0x245A, // R1.120, adds
    ScarletPlume = 0x245B, // R1.500, feathers
    RapturousEcho = 0x245C, // R1.500, musical notes
    SuzakuClone = 0x245F, // R2.100, x4
    SongOfFire = 0x2460, // R1.500
    SongOfSorrow = 0x2461, // R1.500
    SongOfOblivion = 0x2462, // R1.500
    SongOfDurance = 0x2463, // R1.500
    Tower = 0x1EA9FF, // R0.500, EventObj type
    NoteTile = 0x1EA1A1,
}

public enum AID : uint
{
    AshesToAshes = 12831, // ScarletLady->self, 2.7s cast, raidwide
    Cremate = 12832, // Boss->player, 2.7s cast, tankbuster
    ScreamsOfTheDamned = 12833, // Boss->self, 2.7s cast, raidwide
    EternalFlame = 12834, // Boss->self, 2.7s cast, visual
    FleetingSummer = 12835, // Boss->self, 2.7s cast, range 40 90-degree cone
    PhoenixDown = 12836, // Boss->self, 2.7s cast, visual
    WingAndAPrayer = 12837, // ScarletPlume->self, 14.7s cast, range 9 circle
    ScarletHymn = 12840, // RapturousEcho->players, no cast, note caught by a player
    ScarletHymnMissed = 12841, // RapturousEcho->self, no cast, note reached the center
    ScarletFever = 12844, // Helper->self, 6.7s cast, raidwide
    RuthlessRefrain = 12848, // Boss->self, 3.7s cast, raidwide
    PhantomFlurry = 12849, // Boss->self, 3.7s cast, tankbuster
    PhantomFlurryHits = 12850, // Helper->player, no cast, multi-hit on tank
    PhantomFlurryCleave = 12851, // Helper->self, 5.7s cast, range 41 180-degree cone
    SouthronStar = 12852, // Boss->self, 3.7s cast, raidwide
    Rekindle = 12853, // Helper->players, no cast, range 6 circle spread
    WellOfFlame = 12854, // Boss->self, 3.7s cast, range 41 width 20 rect
    Hotspot = 12856, // Helper->self, 0.6s cast, range 21 90-degree cone
    Swoop = 12859, // SuzakuClone->self, 2.7s cast, range 55 width 6 rect
    IncandescentInterlude = 12860, // Boss->self, 3.7s cast, towers
    Burn = 12861, // Helper->self, no cast, range 4 circle tower
}

public enum TetherID : uint
{
    SuzakuFlight = 79, // SuzakuClone->Boss
}

public enum IconID : uint
{
    Rekindle = 139, // player
}

class Cremate(BossModule module) : Components.SingleTargetCast(module, AID.Cremate);
class PhantomFlurry(BossModule module) : Components.SingleTargetCast(module, AID.PhantomFlurry);
class AshesToAshes(BossModule module) : Components.RaidwideCast(module, AID.AshesToAshes);
class ScreamsOfTheDamned(BossModule module) : Components.RaidwideCast(module, AID.ScreamsOfTheDamned);
class ScarletFever(BossModule module) : Components.RaidwideCast(module, AID.ScarletFever);
class RuthlessRefrain(BossModule module) : Components.RaidwideCast(module, AID.RuthlessRefrain);
class SouthronStar(BossModule module) : Components.RaidwideCast(module, AID.SouthronStar);
class FleetingSummer(BossModule module) : Components.StandardAOEs(module, AID.FleetingSummer, new AOEShapeCone(40, 45.Degrees()));
class WingAndAPrayer(BossModule module) : Components.StandardAOEs(module, AID.WingAndAPrayer, 9)
{
    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
        => base.ActiveAOEs(slot, actor).Select(a => a.Origin.AlmostEqual(Module.Center, 1) && a.Activation > WorldState.FutureTime(4) ? a with { Color = ArenaColor.SafeFromAOE, Risky = false } : a);
}
class PhantomFlurryCleave(BossModule module) : Components.StandardAOEs(module, AID.PhantomFlurryCleave, new AOEShapeCone(41, 90.Degrees()));
class WellOfFlame(BossModule module) : Components.StandardAOEs(module, AID.WellOfFlame, new AOEShapeRect(41, 10));
class Hotspot(BossModule module) : Components.GenericAOEs(module, AID.Hotspot)
{
    private readonly List<(Angle Rotation, DateTime Activation)> _next = [];
    private Actor? _bird;
    private Angle _start;
    private DateTime _startTime;

    private static readonly AOEShapeCone _cone = new(21, 45.Degrees());

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
        => _next.Take(2).Select((a, i) => new AOEInstance(_cone, Module.Center, a.Rotation, a.Activation, i == 0 ? ArenaColor.Danger : ArenaColor.AOE, i == 0));

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if ((OID)source.OID != OID.SuzakuClone || tether.ID != (uint)TetherID.SuzakuFlight)
            return;
        _bird = source;
        _start = Angle.FromDirection(source.Position - Module.Center);
        _startTime = WorldState.CurrentTime;
        _next.Clear();
    }

    public override void Update()
    {
        if (_bird == null)
            return;
        var moved = (Angle.FromDirection(_bird.Position - Module.Center) - _start).Normalized().Deg;
        if (MathF.Abs(moved) < 1)
            return;
        _bird = null;

        var sign = MathF.Sign(moved);
        foreach (var (oid, rotation) in new[] { (OID.SongOfFire, 135), (OID.SongOfSorrow, 45), (OID.SongOfOblivion, -45), (OID.SongOfDurance, -135) })
        {
            foreach (var song in Module.Enemies(oid).Where(a => !a.IsDeadOrDestroyed))
            {
                var delta = sign * (Angle.FromDirection(song.Position - Module.Center) - _start).Normalized().Deg;
                if (delta < 0)
                    delta += 360;
                _next.Add((rotation.Degrees(), _startTime.AddSeconds(5.6f + delta / 5.66f)));
            }
        }
        _next.Sort((a, b) => a.Activation.CompareTo(b.Activation));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action != WatchedAction)
            return;
        Remove(spell.Rotation);
        _next.Insert(0, (spell.Rotation, Module.CastFinishAt(spell)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action != WatchedAction)
            return;
        ++NumCasts;
        Remove(spell.Rotation);
    }

    private void Remove(Angle rotation)
    {
        var index = _next.FindIndex(a => a.Rotation.AlmostEqual(rotation, 0.1f));
        if (index >= 0)
            _next.RemoveAt(index);
    }
}
class Swoop(BossModule module) : Components.StandardAOEs(module, AID.Swoop, new AOEShapeRect(55, 3));

class ScarletHymn(BossModule module) : BossComponent(module)
{
    private readonly HashSet<ulong> _caught = [];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var note in Module.Enemies(OID.RapturousEcho).Where(n => !n.IsDestroyed && !_caught.Contains(n.InstanceID)))
        {
            Arena.AddCircle(note.Position, 1, ArenaColor.Object);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.ScarletHymn or AID.ScarletHymnMissed)
            _caught.Add(caster.InstanceID);
    }
}

class ScarletHymnTiles(BossModule module) : Components.GenericTowers(module, damageType: AIHints.PredictedDamageType.None)
{
    private readonly Dictionary<ulong, (WPos Position, Angle Facing)> _arrows = [];
    private bool _done;

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (_done || (OID)actor.OID != OID.NoteTile)
            return;

        Angle? facing = state switch
        {
            0x00080004 => 180.Degrees(),
            0x00400020 => 0.Degrees(),
            0x02000100 => 90.Degrees(),
            0x10000800 => -90.Degrees(),
            _ => null
        };
        if (facing != null)
        {
            _arrows[actor.InstanceID] = (actor.Position, facing.Value);
            if (!Towers.Any(t => t.Position.AlmostEqual(actor.Position, 1)))
                Towers.Add(new(actor.Position, 1.5f, activation: WorldState.FutureTime(6.7f)));
        }
        else if (state == 0x00010002)
        {
            _arrows.Remove(actor.InstanceID);
        }
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (!_done && (OID)actor.OID == OID.Boss && id == 0x0C9A && Towers.Count == 0)
            for (var i = 0; i < 8; ++i)
                Towers.Add(new(Module.Center + 8 * (45 * i).Degrees().ToDirection(), 1.5f, activation: WorldState.FutureTime(31.8f)));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.ScarletFever)
        {
            _done = true;
            _arrows.Clear();
            Towers.Clear();
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        foreach (var (position, facing) in _arrows.Values)
            if (actor.Position.InCircle(position, 1.5f) && !actor.Rotation.AlmostEqual(facing, MathF.PI / 4))
                hints.Add("Face the arrow direction!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var (position, facing) in _arrows.Values)
            if (actor.Position.InCircle(position, 1.5f))
                hints.ForbiddenDirections.Add((facing + 180.Degrees(), 135.Degrees(), WorldState.CurrentTime));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var t in Towers)
            DrawTower(Arena, t.Position, t.Radius, t.IsInside(pc) || t.NumInside(Module) < t.MinSoakers);
        foreach (var (position, facing) in _arrows.Values)
        {
            Arena.Actor(position, facing, ArenaColor.Object);
            if (pc.Position.InCircle(position, 1.5f))
            {
                Arena.PathArcTo(pc.Position, 1.5f, (facing - 45.Degrees()).Rad, (facing + 45.Degrees()).Rad);
                Arena.PathStroke(false, ArenaColor.Safe);
            }
        }
    }
}

class Rekindle(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Rekindle, AID.Rekindle, 6, 5.1f);

class Burn(BossModule module) : Components.GenericTowers(module, AID.Burn)
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Tower)
            Towers.Add(new(actor.Position, 4, 1, 8, default, WorldState.FutureTime(10)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Burn)
        {
            ++NumCasts;
            Towers.Clear();
        }
    }
}

class ScarletPlume(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets.Where(e => (OID)e.Actor.OID == OID.ScarletPlume))
            e.Priority = e.Actor.Position.InCircle(Module.Center, 1) ? 2 : 1;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc) => Arena.Actors(Module.Enemies(OID.ScarletPlume), ArenaColor.Enemy);
}

class ArenaChange(BossModule module) : BossComponent(module)
{
    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.ScarletFever)
            Arena.Bounds = new ArenaBoundsCustom(20, new(CurveApprox.Donut(3, 20, 1 / 90f)));
    }
}

class T08SuzakuStates : StateMachineBuilder
{
    public T08SuzakuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Cremate>()
            .ActivateOnEnter<PhantomFlurry>()
            .ActivateOnEnter<AshesToAshes>()
            .ActivateOnEnter<ScreamsOfTheDamned>()
            .ActivateOnEnter<ScarletFever>()
            .ActivateOnEnter<RuthlessRefrain>()
            .ActivateOnEnter<SouthronStar>()
            .ActivateOnEnter<FleetingSummer>()
            .ActivateOnEnter<WingAndAPrayer>()
            .ActivateOnEnter<PhantomFlurryCleave>()
            .ActivateOnEnter<WellOfFlame>()
            .ActivateOnEnter<Hotspot>()
            .ActivateOnEnter<Swoop>()
            .ActivateOnEnter<ScarletHymn>()
            .ActivateOnEnter<ScarletHymnTiles>()
            .ActivateOnEnter<Rekindle>()
            .ActivateOnEnter<ScarletPlume>()
            .ActivateOnEnter<ArenaChange>()
            .ActivateOnEnter<Burn>();
    }
}

[ModuleInfo(Contributors = "Censored", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 596, NameID = 7702)]
public class T08Suzaku(ModuleInit init) : BossModule(init, new(100, 100), new ArenaBoundsCircle(20));
