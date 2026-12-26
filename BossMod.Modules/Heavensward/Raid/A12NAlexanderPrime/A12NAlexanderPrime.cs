namespace BossMod.Heavensward.Raid.A12NAlexanderPrime;

public enum OID : uint
{
    Boss = 0x180E, // R8.000, x1
    Helper = 0x1813, // R0.500, x28, mixed types
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    TimegatePortal = 0x1EA1AC, // R0.500, x5, EventObj type
    Floor = 0x1EA1A1, // R2.000, x8, EventObj type, also Alexander in the background
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    ArrhidaeussLanner1 = 0x180F, // R1.275, x0 (spawn during fight)
    TheGeneralsMight = 0x1810, // R2.040, x0 (spawn during fight)
    TheGeneralsWing = 0x1811, // R1.700, x0 (spawn during fight)
    ArrhidaeussLanner2 = 0x1812, // R1.275, x0 (spawn during fight), one on each Timegate platform
    Actor1ea1ee = 0x1EA1EE, // R0.500, x0 (spawn during fight), EventObj type
    Actor17c2 = 0x17C2, // R0.750, x0 (spawn during fight)
    Alexander = 0x17C1, // R8.000, x0 (spawn during fight)
    Actor17f6 = 0x17F6, // R0.750, x0 (spawn during fight)
    Actor17f8 = 0x17F8, // R1.000, x0 (spawn during fight)
    Actor17f7 = 0x17F7, // R0.750, x0 (spawn during fight)
    CommunionVoidzone = 0x1EA1CB, // R0.500, x0 (spawn during fight), EventObj type
}

public enum AID : uint
{
    AutoAttack = 6882, // Boss->player, no cast, single-target
    DivineSpear = 6883, // Boss->self, no cast, range 17+R ?-degree cone
    MegaHoly = 6887, // Boss->self, 4.0s cast, range 80+R circle
    PunishingHeat = 6884, // Boss->player, 4.0s cast, range 5 circle
    SacramentVisual = 6885, // Boss->self, 5.0s cast, single-target
    Sacrament = 6886, // Helper->self, no cast, range 60+R width 16 rect
    BlazingScourgeVisual = 6888, // Boss->self, 3.0s cast, single-target
    BlazingScourge = 6889, // Helper->player, no cast, range 4 circle
    AutoAttackAdd = 872, // ArrhidaeussLanner1/TheGeneralsMight->player, no cast, single-target
    Smash = 6892, // TheGeneralsMight->player, no cast, single-target
    AlmostHoly = 6893, // TheGeneralsWing->self, 3.0s cast, range 80+R circle
    DivineJudgmentVisual = 6680, // Helper->location, no cast, range 80 circle
    DivineJudgment = 6895, // Helper->self, no cast, range 80+R circle
    Chronofoil = 6650, // Boss->self, 3.0s cast, single-target
    TemporalStasis = 6896, // Boss->self, 5.0s cast, single-target
    PlaintOfSolidarity = 6898, // Helper->players, no cast, range 4 circle
    PlaintOfSeverity = 6897, // Helper->player, no cast, single-target, deadly with the vulnerability from the stack
    IncineratingHeat = 6899, // Boss->players, 5.0s cast, range 5 circle, stack, same marker as the Temporal Stasis one
    Timegate = 6659, // Boss->self, 4.0s cast, single-target
    AutoAttackLanner = 6499, // ArrhidaeussLanner2->player, no cast, single-target
    GravitationalAnomalyVisual = 6890, // Boss->self, 3.0s cast, single-target
    GravitationalAnomaly = 6891, // Helper->location, 5.0s cast, range 8 circle
    SummonAlexander = 6666, // Boss->self, 3.0s cast, single-target
    Communion = 6908, // Helper->player, no cast, range 4 circle
}
public enum SID : uint
{
    Prey = 562, // none->player, extra=0x0
    AggravatedAssault = 1121, // none->player, extra=0x0
    SharedSentence = 1122, // none->player, extra=0x0
    TemporalDisplacement = 1119, // none->player/17C2, extra=0x0
    MagicVulnerabilityUp = 1138, // Helper->player, extra=0x0
    DamageDown = 1016, // Helper->player, extra=0x1
    VulnerabilityUp = 202, // Helper->player, extra=0x1
    Invincibility = 776, // none->player, extra=0x0
    Bleeding = 1074, // none->player, extra=0x1
}

public enum IconID : uint
{
    BlazingScourge = 30, // player->self
    AggravatedAssault = 16, // player->self
    SharedSentence = 62, // player->self
}

public enum TetherID : uint
{
    Communion = 54, // Helper->player
}

class DivineSpear : Components.Cleave
{
    private const float Lead = 2.5f;
    private DateTime _from, _to;
    private bool _lastWasSpear;

    public DivineSpear(BossModule module) : base(module, AID.DivineSpear, new AOEShapeCone(25f, 45f.Degrees())) => Expect(6.1f, 6.1f);

    private bool Active(Actor actor) => WorldState.CurrentTime >= _from && WorldState.CurrentTime < _to && Module.PrimaryActor.CastInfo == null && !Timegate.OnPlatform(actor.Position);

    private void Expect(float earliest, float latest)
    {
        NextExpected = WorldState.FutureTime(earliest);
        _from = WorldState.FutureTime(earliest - Lead);
        _to = WorldState.FutureTime(latest + 0.6f);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active(actor))
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active(actor))
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active(pc))
            base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (caster != Module.PrimaryActor || (AID)spell.Action.ID == AID.AutoAttack)
            return;

        var spear = (AID)spell.Action.ID == AID.DivineSpear;
        switch ((AID)spell.Action.ID)
        {
            case AID.MegaHoly when !_lastWasSpear:
            case AID.PunishingHeat or AID.SacramentVisual or AID.BlazingScourgeVisual:
                Expect(4.1f, 5.2f);
                break;
            case AID.MegaHoly:
            case AID.SummonAlexander:
                Expect(10.2f, 10.3f);
                break;
            case AID.Timegate:
                Expect(19.6f, 19.6f);
                break;
            default:
                _to = default;
                break;
        }
        _lastWasSpear = spear;
    }
}
class PunishingHeat(BossModule module) : Components.BaitAwayCast(module, AID.PunishingHeat, new AOEShapeCircle(5f), true);
class Sacrament(BossModule module) : Components.SimpleGenericAOE(module, AID.Sacrament, new AOEShapeCross(60.5f, 8f))
{
    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Timegate.OnPlatform(actor.Position) ? [] : base.ActiveAOEs(slot, actor);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.SacramentVisual)
            Predict(spell.LocXZ, spell.Rotation, Module.CastFinishAt(spell, 0.6f));
    }
}

class MegaHoly(BossModule module) : Components.RaidwideCast(module, AID.MegaHoly);
class BlazingScourge(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.BlazingScourge, AID.BlazingScourge, 4f, 5.1f)
{
    public override void Update()
    {
        Spreads.RemoveAll(s => s.Target.IsDeadOrDestroyed || s.Activation.AddSeconds(2) < WorldState.CurrentTime);
        base.Update();
    }
}
class IncineratingHeat(BossModule module) : Components.StackWithCastTargets(module, AID.IncineratingHeat, 5f, 4);
class GravitationalAnomaly(BossModule module) : Components.StandardAOEs(module, AID.GravitationalAnomaly, 8f);
class AlmostHoly(BossModule module) : Components.CastHint(module, AID.AlmostHoly, "Raidwide unless the wings are killed");

class Communion : Components.BaitAwayTethers
{
    private const int Hits = 4;
    private readonly Dictionary<ulong, int> _hits = [];

    public Communion(BossModule module) : base(module, new AOEShapeCircle(4f), (uint)TetherID.Communion, AID.Communion, true)
    {
        DrawTethers = false;
        DamageType = default;
    }

    private void SetActivation(ulong target, float delay)
    {
        foreach (ref var b in CurrentBaits.AsSpan())
            if (b.Target.InstanceID == target)
                b.Activation = WorldState.FutureTime(delay);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (ActiveBaitsOn(actor).Any() && _hits.GetValueOrDefault(actor.InstanceID) is var done && done < Hits)
            hints.Add($"{done + 1} of {Hits} puddles on you", false);
        base.AddHints(slot, actor, hints);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        base.OnTethered(source, tether);
        if (tether.ID == TID)
        {
            _hits[tether.Target] = 0;
            SetActivation(tether.Target, 5.1f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
        {
            _hits[spell.MainTargetID] = _hits.GetValueOrDefault(spell.MainTargetID) + 1;
            SetActivation(spell.MainTargetID, 1.6f);
        }
    }
}
class CommunionVoidzone(BossModule module) : Components.Voidzone(module, 4f, OID.CommunionVoidzone);

class DivineJudgment(BossModule module) : Components.CastCounter(module, AID.DivineJudgment)
{
    private enum State { Adds, Charging, Now, Covered, Done }
    private const float PressBefore = 7f;
    private State _state;
    private DateTime _activation;
    private int _gauge;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_state == State.Now && actor.Role == Role.Tank)
            hints.Add("Tank limit break NOW!");
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        switch (_state)
        {
            case State.Adds when Module.Enemies(OID.ArrhidaeussLanner1).Count > 0:
                hints.Add("Save the limit break for the tanks!");
                break;
            case State.Charging or State.Now:
                hints.Add($"Divine Judgment in {Math.Max(0, (_activation - WorldState.CurrentTime).TotalSeconds):f0}s, needs a level 3 tank limit break!");
                break;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_activation != default)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), _activation);

        if (_state == State.Now && WorldState.Party.LimitBreakLevel >= 3)
        {
            ActionID? limitBreak = actor.Class switch
            {
                Class.GLA or Class.PLD => ActionID.MakeSpell(PLD.AID.LastBastion),
                Class.MRD or Class.WAR => ActionID.MakeSpell(WAR.AID.LandWaker),
                Class.DRK => ActionID.MakeSpell(DRK.AID.DarkForce),
                Class.GNB => ActionID.MakeSpell(GNB.AID.GunmetalSoul),
                _ => null
            };
            if (limitBreak != null)
                hints.ActionsToExecute.Push(limitBreak.Value, actor, ActionQueue.Priority.VeryHigh);
        }
    }

    public override void Update()
    {
        if (_state == State.Charging && _activation < WorldState.FutureTime(PressBefore))
            _state = State.Now;

        var gauge = WorldState.Party.LimitBreakCur;
        if (_state is State.Charging or State.Now && gauge < _gauge)
            _state = State.Covered;
        _gauge = gauge;
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (_state == State.Adds && (OID)actor.OID == OID.Floor && actor.Position.Z < -150 && (state & 0xFFFF) == 0x0008)
            Start(29.8f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (_state == State.Done)
            return;

        if ((AID)spell.Action.ID == AID.DivineJudgmentVisual)
        {
            if (_state != State.Covered)
                Start(9.7f);
        }
        else if (spell.Action == WatchedAction)
        {
            _state = State.Done;
            _activation = default;
        }
    }

    private void Start(float delay)
    {
        _state = State.Charging;
        _activation = WorldState.FutureTime(delay);
    }
}

class TemporalStasis(BossModule module) : Components.UniformStackSpread(module, 4f, 4f, 3)
{
    private const float Freeze = 6.1f;

    public override void Update()
    {
        Stacks.RemoveAll(s => s.Activation.AddSeconds(5) < WorldState.CurrentTime);
        Spreads.RemoveAll(s => s.Target.IsDeadOrDestroyed || s.Activation.AddSeconds(10) < WorldState.CurrentTime);
        base.Update();
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch ((IconID)iconID)
        {
            case IconID.SharedSentence:
                AddStack(actor, WorldState.FutureTime(Freeze));
                break;
            case IconID.AggravatedAssault:
                AddSpread(actor, WorldState.FutureTime(Freeze));
                break;
            default:
                return;
        }

        var marked = Raid.WithSlot().WhereActor(IsSpreadTarget).Mask();
        foreach (ref var s in Stacks.AsSpan())
            s.ForbiddenPlayers = marked;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.IncineratingHeat)
            Stacks.Clear();
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.PlaintOfSolidarity:
                Stacks.Clear();
                break;
            case AID.PlaintOfSeverity:
                Spreads.RemoveAll(s => s.Target.InstanceID == spell.MainTargetID);
                break;
        }
    }
}

class Timegate(BossModule module) : BossComponent(module)
{
    private const float PortalRadius = 1.5f;
    private const float GateRadius = 1f;
    private const float GateOffset = 9f;
    private static readonly ArenaBoundsCircle _platformBounds = new(9f);
    private static readonly ArenaBoundsCircle _platformGateBounds = new(9.5f);
    private static readonly WPos[] _platforms = [new(39, 13), new(39, 91), new(-39, 13), new(-39, 91)];
    private static readonly WPos _middle = new(0, 52);
    private readonly List<WPos> _portals = [];
    private DateTime _portalsActive;
    private WPos? _platform;

    public static WPos? PlatformAt(WPos position) => _platforms.FirstOrNull(p => position.InCircle(p, 12));
    public static bool OnPlatform(WPos position) => PlatformAt(position) != null;
    private bool HasLanner(WPos platform) => Module.Enemies(OID.ArrhidaeussLanner2).Any(l => !l.IsDeadOrDestroyed && l.Position.InCircle(platform, 12));

    private WPos? NextGate(Actor actor)
    {
        if (PlatformAt(actor.Position) is not { } platform || HasLanner(platform) || !_platforms.Any(HasLanner))
            return null;

        var off = platform - _middle;
        WPos acrossX = new(-platform.X, platform.Z), acrossZ = new(platform.X, 2 * _middle.Z - platform.Z);
        WPos gateX = new(platform.X - GateOffset * MathF.Sign(off.X), platform.Z), gateZ = new(platform.X, platform.Z - GateOffset * MathF.Sign(off.Z));
        bool liveX = HasLanner(acrossX), liveZ = HasLanner(acrossZ);
        return liveX == liveZ ? (actor.DistanceToPoint(gateX) < actor.DistanceToPoint(gateZ) ? gateX : gateZ) : liveX ? gateX : gateZ;
    }

    public override void Update()
    {
        if (_portalsActive != default && _portalsActive.AddSeconds(12) < WorldState.CurrentTime)
        {
            _portals.Clear();
            _portalsActive = default;
        }

        if (Raid.Player() is not { } player)
            return;

        var platform = PlatformAt(player.Position);
        if (platform != null && platform != _platform)
        {
            _platform = platform;
            Arena.Center = platform.Value;
            Arena.Bounds = _platformBounds;
        }
        else if (_platform != null && player.Position.InCircle(default, A12NAlexanderPrime.ArenaRadius + 2))
        {
            _platform = null;
            Arena.Center = default;
            Arena.Bounds = A12NAlexanderPrime.ArenaBounds;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (NextGate(actor) != null)
            hints.Add("Take the gate and help the others!");
        else if (_portals.Count > 0 && PlatformAt(actor.Position) == null)
            hints.Add("One player into each portal!", false);
    }

    private bool ShouldTakePortal(Actor actor) => _portals.Count > 0 && PlatformAt(actor.Position) == null && (actor.Class.IsDD() || actor.Role switch
    {
        Role.Tank => Module.PrimaryActor.TargetID != actor.InstanceID && PortalsOpenFor(2),
        Role.Healer => PortalsOpenFor(4) && !Raid.WithoutSlot().Any(p => p.Role == Role.Healer && PlatformAt(p.Position) != null),
        _ => false
    });

    private bool PortalsOpenFor(float seconds) => _portalsActive != default && _portalsActive.AddSeconds(seconds) < WorldState.CurrentTime;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (NextGate(actor) is { } gate)
        {
            hints.PathfindMapBounds = _platformGateBounds;
            hints.GoalZones.Add(AIHints.GoalSingleTarget(gate, GateRadius * 0.8f, 10));
        }
        else if (ShouldTakePortal(actor))
        {
            var free = _portals.Where(p => !Raid.WithoutSlot().Exclude(actor).InRadius(p, 3).Any()).ToList();
            if (free.Count > 0)
                hints.GoalZones.Add(AIHints.GoalSingleTarget(free.MinBy(actor.DistanceToPoint), PortalRadius * 0.5f, 10));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (NextGate(pc) is { } gate)
            Arena.AddCircle(gate, GateRadius, ArenaColor.Safe, 2);
        foreach (var p in _portals)
            Arena.AddCircle(p, PortalRadius, ArenaColor.Safe, 2);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID != OID.TimegatePortal)
            return;
        switch (state & 0xFFFF)
        {
            case 0x0008:
                _portals.Add(actor.Position);
                _portalsActive = default;
                break;
            case 0x0020:
                _portalsActive = WorldState.CurrentTime;
                break;
            case 0x0002:
            case 0x0000:
                _portals.RemoveAll(p => p.AlmostEqual(actor.Position, 1));
                break;
        }
    }
}

class A12NAlexanderPrimeStates : StateMachineBuilder
{
    public A12NAlexanderPrimeStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DivineSpear>()
            .ActivateOnEnter<PunishingHeat>()
            .ActivateOnEnter<Sacrament>()
            .ActivateOnEnter<MegaHoly>()
            .ActivateOnEnter<BlazingScourge>()
            .ActivateOnEnter<GravitationalAnomaly>()
            .ActivateOnEnter<AlmostHoly>()
            .ActivateOnEnter<DivineJudgment>()
            .ActivateOnEnter<TemporalStasis>()
            .ActivateOnEnter<IncineratingHeat>()
            .ActivateOnEnter<Timegate>()
            .ActivateOnEnter<Communion>()
            .ActivateOnEnter<CommunionVoidzone>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 189, NameID = 5193)]
public class A12NAlexanderPrime(ModuleInit init) : BossModule(init, default, ArenaBounds)
{
    public const float ArenaRadius = 26f;
    public static readonly ArenaBoundsCircle ArenaBounds = new(ArenaRadius);

    private static readonly uint[] _adds = [(uint)OID.ArrhidaeussLanner1, (uint)OID.ArrhidaeussLanner2, (uint)OID.TheGeneralsMight, (uint)OID.TheGeneralsWing];

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var platform = Timegate.PlatformAt(actor.Position);
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = e.Actor.OID switch
            {
                (uint)OID.TheGeneralsWing => 3,
                (uint)OID.ArrhidaeussLanner2 => platform != null && e.Actor.Position.InCircle(platform.Value, 12) ? 2 : AIHints.Enemy.PriorityPointless,
                (uint)OID.ArrhidaeussLanner1 => 2,
                (uint)OID.TheGeneralsMight => 1,
                _ => e.Priority
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(_adds.SelectMany(Enemies), ArenaColor.Enemy);
    }
}
