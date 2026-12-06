namespace BossMod.RealmReborn.Dungeon.D28QarnHard.D283VicegerentToTheWarden;

public enum OID : uint
{
    Boss = 0xD15, // R4.600, x1
    MummyFlamen = 0xD3A, // R1.300, rows of 5 along a wall every ~24s, march across the room
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    SmiteOfFury = 3108, // Boss->player, no cast, range 8 width 4 rect, at the tank
    FlurryOfRage = 3109, // Boss->player, no cast, single-target, at a non-tank
    LightOfAnathema = 3110, // Boss->self, 2.0s cast, range 40+R width 4 rect, gives Curse of the Mummy
    WhispersOfIre = 3116, // Boss->self, no cast, single-target, Damage Up
}

public enum TetherID : uint
{
    Chain = 26, // Boss->player, ~4s after icon 22: a Curse stack every 2-3s until four
}

public enum SID : uint
{
    CurseOfTheMummy = 602, // stacks, 4 = Mummification
    Mummification = 603,
}

class LightOfAnathema(BossModule module) : Components.StandardAOEs(module, AID.LightOfAnathema, new AOEShapeRect(44.6f, 2));

class Mummies(BossModule module) : Components.GenericAOEs(module)
{
    private const float Crossing = 40;
    public const float HalfWidth = 3;
    private static readonly AOEShapeRect _row = new(Crossing, 4.8f + HalfWidth);
    private readonly List<(WPos origin, Angle dir, DateTime opened)> _rows = [];
    private readonly List<(Actor mummy, WPos start, DateTime walk)> _mummies = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (origin, dir, opened) in _rows)
            yield return new(_row, origin, dir, opened.AddSeconds(3));
        foreach (var (m, start, walk) in _mummies)
        {
            if (m.IsDestroyed || walk > WorldState.CurrentTime)
                continue;
            var left = Crossing - 3 - (m.Position - start).Length();
            if (left > 0)
                yield return new(new AOEShapeRect(left, HalfWidth), m.Position, m.Rotation, walk);
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        var deg = actor.Rotation.Deg;
        if (state == 0x00040008 && actor.Type == ActorType.EventObj && actor.Position.InCircle(Arena.Center, 25) && Math.Abs(deg - 90 * MathF.Round(deg / 90)) < 5)
            _rows.Add((actor.Position, actor.Rotation, WorldState.CurrentTime));
    }

    public override void Update()
    {
        _rows.RemoveAll(r => r.opened.AddSeconds(8.5f) < WorldState.CurrentTime);
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.MummyFlamen)
            _mummies.Add((actor, actor.Position, WorldState.FutureTime(4.75f)));
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if (actor.OID == (uint)OID.MummyFlamen)
            _mummies.RemoveAll(m => m.mummy == actor);
    }
}

class MummifiedPlayers(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly WPos[] _corners = [new(100.3f, -15), new(130.3f, 15.5f), new(100, 15.9f), new(130.5f, -14.9f)];
    private readonly Dictionary<ulong, (WPos from, WPos to)> _paths = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (id, (from, to)) in _paths)
            if (id != actor.InstanceID)
                yield return new(new AOEShapeRect((to - from).Length(), Mummies.HalfWidth), from, Angle.FromDirection(to - from));
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Mummification)
        {
            var i = Array.FindIndex(_corners, c => c == _corners.MinBy(c => (c - actor.Position).LengthSq()));
            _paths[actor.InstanceID] = (_corners[i], _corners[i ^ 1]);
        }
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Mummification)
            _paths.Remove(actor.InstanceID);
    }
}

class Chain(BossModule module) : BossComponent(module)
{
    private Actor? _target;

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Chain)
            _target = WorldState.Actors.Find(tether.Target);
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Chain)
            _target = null;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_target != null)
            hints.Add($"Chain on {_target.Name}: stun the boss to break it!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_target != null && hints.FindEnemy(Module.PrimaryActor) is { } boss)
            boss.ShouldBeStunned = true;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_target != null)
            Arena.AddLine(Module.PrimaryActor.Position, _target.Position, ArenaColor.Danger);
    }
}

class Curse(BossModule module) : BossComponent(module)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus(SID.CurseOfTheMummy) is { } s)
            hints.Add($"Curse of the Mummy {s.Extra}/4: stay clear of the mummies", s.Extra >= 3);
    }
}

class D283VicegerentToTheWardenStates : StateMachineBuilder
{
    public D283VicegerentToTheWardenStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<LightOfAnathema>()
            .ActivateOnEnter<Mummies>()
            .ActivateOnEnter<MummifiedPlayers>()
            .ActivateOnEnter<Chain>()
            .ActivateOnEnter<Curse>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 26, NameID = 3075)]
public class D283VicegerentToTheWarden(ModuleInit init) : BossModule(init, new(115, 0), new ArenaBoundsSquare(20));
