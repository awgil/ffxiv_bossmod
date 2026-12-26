namespace BossMod.Heavensward.Raid.A10NLamebrix;

public enum OID : uint
{
    Boss = 0x1802, // R1.750, x1
    Helper = 0x1807, // R0.500, x19 (spawn during fight), mixed types
    Floor = 0x1EA1A1, // R0.500-2.000, x12, EventObj type: the three buttons, their traps and the saws, told apart by layout id
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Ingress = 0x1EA1AF, // R0.500, x1, EventObj type
    ExhaustVent = 0x1EA1AE, // R2.000, x1, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x1, EventObj type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x1, EventObj type
    Exit = 0x1E9CDB, // R0.500, x1, EventObj type
    BlizzardArrow = 0x1804, // R3.800, x2
    Gobpress = 0x1803, // R9.000, x0 (spawn during fight)
    Actor1ea209 = 0x1EA209 // R0.500, x0 (spawn during fight), EventObj type
}

public enum AID : uint
{
    BombToss = 6862, // Boss->players, no cast, range 6 circle (stack, measured from our logs)
    AutoAttack = 870, // Boss->player, no cast, single-target
    GoblinRush = 6679, // Boss->players, no cast, single-target
    GobswayRumblerocks = 6864, // Boss->self, no cast, range 50 circle
    IlluminatiHandCannon = 6866, // Boss->self, 3.0s cast, range 50+R width 6 rect
    TrapFrostbite = 6833, // Boss->location, 2.8s cast, jumps on the north button
    Jump = 6818, // Boss->location, no cast, ???
    Frostbite = 6855, // BlizzardArrow->self, no cast, range 50+R width 4 rect
    TrapImpact = 6832, // Boss->location, 2.8s cast, jumps on the middle button
    Impact = 6854, // Helper->location, no cast, range 4 circle
    CriticalWrathVisual = 6812, // Boss->self, no cast, single-target
    CriticalWrath = 6861, // Helper->players, no cast, range 4 circle
    SteamRollerVisual = 6857, // Gobpress->self, 14.0s cast, single-target
    SteamRollerCrush = 6836, // Helper->self, 14.7s cast, range 15+R width 20 rect
    SteamRollerPush = 6858, // Helper->self, no cast, range 23+R width 20 rect
    GobrushRushgob = 6863, // Boss->players, 5.0s cast, single-target
    Weaponskill1 = 6841, // Helper->self, no cast, single-target
    SingleCharge = 6807, // Boss->self, 4.3s cast, single-target
    GobspinWhooshdrops = 6860, // Boss->self, no cast, range 8 circle
    Weaponskill2 = 6840, // Helper->self, no cast, single-target
    GobswipeConklops = 6859, // Boss->self, no cast, range 50 circle
    Laceration = 6856, // Helper->self, no cast, range 10+R width 4 rect
    GobslashSlicetops = 6865, // Boss->self, no cast, range 50+R width 4 rect, everyone in the line but the target
    GobslashSlicetopsHit = 7629, // Helper->player, no cast, single-target, the tether target
}

public enum SID : uint
{
    Frostbite = 268, // BlizzardArrow->player, extra=0x0
    VulnerabilityUp = 202, // Helper/Boss->player, extra=0x1/0x2/0x3
    Stun = 149, // none->player, extra=0x0
    Paralysis = 216, // none->player, extra=0x0
    Electrocution = 288, // none->player, extra=0x0
    Bind = 280, // none->player, extra=0x0, floor spikes
    StabWound = 1117, // none->player, extra=0x0, floor spikes
    Prey = 562, // none->player, extra=0x0, Gobslash Slicetops target
}

public enum IconID : uint
{
    BombToss = 62, // player
    CriticalWrath = 25, // player->self
    Prey = 23,
}
public enum TetherID : uint
{
    GobslashSlicetops = 57,
}

class IlluminatiHandCannon(BossModule module) : Components.StandardAOEs(module, AID.IlluminatiHandCannon, new AOEShapeRect(51.8f, 3f));

class BehindGobpress(BossModule module) : Components.GenericAOEs(module, default, "Get in front of Gobpress!")
{
    public const float Front = 9f;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var g in Module.Enemies(OID.Gobpress).Where(g => !g.IsDeadOrDestroyed))
            yield return new(new AOEShapeRect(Front, A10NLamebrix.HalfWidth, 50f), g.Position, g.Rotation);
    }
}

class SteamRoller(BossModule module) : Components.StandardAOEs(module, AID.SteamRollerCrush, new AOEShapeRect(Length, A10NLamebrix.HalfWidth))
{
    private const float Length = 15.5f;
    private const float LeaveBefore = 3f;

    private bool Imminent(Actor caster) => Module.CastFinishAt(caster.CastInfo) < WorldState.FutureTime(LeaveBefore);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Casters.Any(Imminent) ? base.ActiveAOEs(slot, actor) : [];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var c in Casters.Where(c => !Imminent(c)))
        {
            var dir = c.CastInfo!.Rotation.ToDirection();
            var start = Math.Max(BehindGobpress.Front, -A10NLamebrix.HalfLength - dir.Dot(c.CastInfo.LocXZ - Module.Center));
            Arena.AddRect(c.CastInfo.LocXZ, dir, Length, -start, A10NLamebrix.HalfWidth, ArenaColor.Danger, 2);
        }
    }
}

class GobrushRushgob(BossModule module) : Components.SingleTargetCast(module, AID.GobrushRushgob);
class CriticalWrath(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.CriticalWrath, AID.CriticalWrath, 4f, 5f);
class Gobpress(BossModule module) : Components.Adds(module, (uint)OID.Gobpress, 1);

class GobslashSlicetops(BossModule module) : Components.BaitAwayTethers(module, new AOEShapeRect(51.8f, 2f), (uint)TetherID.GobslashSlicetops, AID.GobslashSlicetops)
{
    private static readonly AOEShapeCircle _tooClose = new(15f);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (ActiveBaits.Any(b => b.Target == actor))
            hints.Add("Tether: get away from the boss!", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var b in ActiveBaitsOn(actor))
            hints.AddForbiddenZone(_tooClose, b.Source.Position, default, b.Activation);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        base.OnTethered(source, tether);
        if (tether.ID == TID)
            foreach (ref var b in CurrentBaits.AsSpan())
                b.Activation = WorldState.FutureTime(6.2f);
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether) { }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
            CurrentBaits.Clear();
    }
}

class SingleCharge(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _out = new(8f);
    private static readonly AOEShapeDonut _in = new(5f, 50f);
    private AOEShape? _shape;
    private DateTime _activation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_shape != null)
            yield return new(_shape, Module.PrimaryActor.Position, default, _activation);
    }

    public override void OnActorNpcYell(Actor actor, ushort id)
    {
        AOEShape? shape = id switch
        {
            4224 => _out,
            4225 => _in,
            _ => null
        };
        if (shape != null)
        {
            _shape = shape;
            _activation = WorldState.FutureTime(5.2f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.GobswipeConklops or AID.GobspinWhooshdrops)
            _shape = null;
    }
}

enum Trap { Arrows, Weights, Spikes }

class Buttons(BossModule module) : Components.GenericAOEs(module, default, "Get off the button!")
{
    private const float Rearm = 2f;
    private static readonly AOEShapeCircle _shape = new(1);
    private static readonly AOEShapeCircle _shapeAI = new(1.5f);
    private readonly DateTime[] _live = new DateTime[3];

    public static WPos Position(Trap trap) => new(0, trap switch
    {
        Trap.Arrows => -12,
        Trap.Weights => 0,
        _ => 12
    });

    public static Trap? Find(Actor actor) => actor.OID != (uint)OID.Floor ? null : actor.LayoutID switch
    {
        0x62FCED => Trap.Arrows,
        0x62FCEC => Trap.Weights,
        0x62FCEB => Trap.Spikes,
        _ => null
    };

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        for (var i = 0; i < _live.Length; ++i)
            if (_live[i] != default)
                yield return new(_shape, Position((Trap)i), default, _live[i]);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var b in ActiveAOEs(slot, actor))
            hints.AddForbiddenZone(_shapeAI, b.Origin, default, b.Activation);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (Find(actor) is { } trap)
            _live[(int)trap] = (state & 0xFFFF) == 0x0008 ? WorldState.FutureTime(Rearm) : default;
    }
}

class Traps(BossModule module) : Components.GenericAOEs(module, invertedText: "Spikes! Stand on the south button!")
{
    private const float Delay = 4.1f;
    private const float DelaySpikes = 4.9f;
    private const float SpikesUp = 5.1f;
    private static readonly AOEShapeRect _arrow = new(53.8f, 2f);
    private static readonly AOEShapeCircle _impact = new(4f);
    private static readonly AOEShapeCircle _button = new(1f);
    private readonly DateTime[] _activation = new DateTime[3];

    private bool Active(Trap trap) => _activation[(int)trap].AddSeconds(trap == Trap.Spikes ? SpikesUp : 1) > WorldState.CurrentTime;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (Active(Trap.Arrows))
        {
            yield return new(_arrow, new(6f, 25f), 180f.Degrees(), _activation[(int)Trap.Arrows]);
            yield return new(_arrow, new(-6f, -25f), default, _activation[(int)Trap.Arrows]);
        }
        if (Active(Trap.Weights))
        {
            for (var i = -1; i <= 1; ++i)
                yield return new(_impact, new(0f, 12f * i), default, _activation[(int)Trap.Weights]);
        }
        if (Active(Trap.Spikes))
            yield return new(_button, Buttons.Position(Trap.Spikes), default, _activation[(int)Trap.Spikes], Inverted: true);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        Trap? trap = (AID)spell.Action.ID switch
        {
            AID.TrapFrostbite => Trap.Arrows,
            AID.TrapImpact => Trap.Weights,
            _ => null
        };
        if (trap is { } t)
            _activation[(int)t] = Module.CastFinishAt(spell, 1f + Delay);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (Buttons.Find(actor) is { } trap && (state & 0xFFFF) == 0x0020)
            _activation[(int)trap] = WorldState.FutureTime(trap == Trap.Spikes ? DelaySpikes : Delay);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Frostbite:
                _activation[(int)Trap.Arrows] = default;
                break;
            case AID.Impact:
                _activation[(int)Trap.Weights] = default;
                break;
        }
    }
}

class Laceration(BossModule module) : Components.GenericAOEs(module, AID.Laceration)
{
    private static readonly AOEShapeRect _shape = new(10f, 2f, 10f);
    private static readonly AOEShapeRect _shapeAI = new(10f, 2.5f, 10f);
    private DateTime _next;
    private int _cuts;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_next == default)
            yield break;
        for (var i = -1; i <= 1; ++i)
            yield return new(_shape, new(0f, 12f * i), 90f.Degrees(), _next);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var c in ActiveAOEs(slot, actor))
            hints.AddForbiddenZone(_shapeAI, c.Origin, c.Rotation, c.Activation);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID != (uint)OID.Floor || actor.LayoutID != 0x62FCF3)
            return;
        switch (state)
        {
            case 0x00040008:
                _next = WorldState.FutureTime(6.1f);
                _cuts = 0;
                break;
            case 0x00040020:
                _next = ++_cuts < 3 ? WorldState.FutureTime(3f) : default;
                break;
            case 0x00010002:
                _next = default;
                break;
        }
    }
}

class BombTossStack(BossModule module) : Components.StackWithIcon(module, (uint)IconID.BombToss, AID.BombToss, 6, 5.2f);

class A10NLamebrixStates : StateMachineBuilder
{
    public A10NLamebrixStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BombTossStack>()
            .ActivateOnEnter<IlluminatiHandCannon>()
            .ActivateOnEnter<BehindGobpress>()
            .ActivateOnEnter<SteamRoller>()
            .ActivateOnEnter<GobrushRushgob>()
            .ActivateOnEnter<CriticalWrath>()
            .ActivateOnEnter<Gobpress>()
            .ActivateOnEnter<GobslashSlicetops>()
            .ActivateOnEnter<SingleCharge>()
            .ActivateOnEnter<Buttons>()
            .ActivateOnEnter<Traps>()
            .ActivateOnEnter<Laceration>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 187, NameID = 5180)]
public class A10NLamebrix(ModuleInit init) : BossModule(init, default, new ArenaBoundsRect(HalfWidth, HalfLength))
{
    public const float HalfWidth = 7.75f;
    public const float HalfLength = 19.5f;

    private static readonly ArenaBoundsRect _walkable = new(9.5f, HalfLength);
    private static readonly AOEShapeRect _edge = new(HalfLength, 1, HalfLength);

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        hints.PathfindMapBounds = _walkable;
        hints.AddForbiddenZone(_edge, new(-HalfWidth - 1, 0));
        hints.AddForbiddenZone(_edge, new(HalfWidth + 1, 0));
    }
}
