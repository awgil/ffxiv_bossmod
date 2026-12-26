namespace BossMod.Heavensward.Raid.A7NQuickthinx;

public enum OID : uint
{
    Boss = 0x1505, // R4.000, x1
    Helper = 0x1B2, // R0.500, x21
    Actor1e9fb8 = 0x1E9FB8, // R2.000, x4, EventObj type
    SpikeFloor = 0x1E9FAA, // R2.000, x2, EventObj type; timeline 0x00040008 lowers the edge spikes, 0x00100020/0x00010002 raise them
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x1, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x1, EventObj type
    Actor1e9fb9 = 0x1E9FB9, // R2.000, x1, EventObj type
    CageWall = 0x1E9FB4, // R2.000, x1 (spawn during fight), EventObj type; one per corner, timeline 0x00010000 when the cage opens
    Actor1e9fab = 0x1E9FAB, // R2.000, x1, EventObj type
    Exit = 0x1E850B, // R0.500, x0 (spawn during fight), EventObj type
    Exit1 = 0x1E9941, // R2.000, x0 (spawn during fight), EventObj type
    PyreticCage = 0x1E9E53, // R0.500, x0 (spawn during fight), EventObj type
    Alarum = 0x1509, // R?, x0 (spawn during fight), in the purple cage; the caged player dies when Throttle runs out unless it's dead
    ThrottleCage = 0x1E9EAA, // R0.500, x0 (spawn during fight), EventObj type; the NE (23,-23) purple cage
    PanzerDoll = 0x150A, // R1.000, x0 (spawn during fight)
    Padlock = 0x150D, // R0.500, x0 (spawn during fight)
    Shanoa = 0x1507, // R2.000, x0 (spawn during fight)
    TrueHeart = 0x1508, // R1.000, x0 (spawn during fight)
    WeightOfTheWorld = 0x150C, // R4.800, x0 (spawn during fight)
    FrostCage = 0x1E9E54, // R0.500, x0 (spawn during fight), EventObj type
    SturmDoll = 0x150B, // R2.500, x0 (spawn during fight)
    Vangob = 0x1506, // R2.100, x0 (spawn during fight)
    PoisonVent = 0x1E9FAE, // R0.500, x0 (spawn during fight), EventObj type; the caged player stands on it or the whole party is poisoned; timeline 0x00040008 gas out, 0x00100020 covered, 0x00010002 over
    PoisonCage = 0x1E9E7A // R0.500, x0 (spawn during fight), EventObj type
}

public enum AID : uint
{
    AutoAttack = 5565, // Boss->player, no cast, single-target
    Sizzlebeam = 5614, // Boss->self/players, 2.0s cast, range 60+R width 6 rect
    Zoomdoom = 5566, // Boss->self, 3.0s cast, range 6 circle
    Flashthoom = 5567, // Boss->players, no cast, range 6 circle
    GobbieGrab = 5568, // Boss->self, no cast, range 6 circle, everyone hit is carried to a cage
    AutoAttackPanzer = 5933, // PanzerDoll->player, no cast, single-target
    Panzerfaust = 5813, // PanzerDoll->player, no cast, single-target
    GobbieLob = 5569, // Boss->self, no cast, drops the grabbed players in a corner cage
    PerfectLanding = 5570, // Boss->self, no cast, single-target
    UplanderDoomFirst = 3821, // Boss->player, 2.0s cast, single-target
    UplanderDoomRest = 5616, // Boss->player, no cast, single-target
    Sizzlespark = 5615, // Boss->self, 4.0s cast, range 80 circle
    UndyingAffection = 5612, // Shanoa->Boss, 3.0s cast, single-target
    AutoAttackAdd = 871, // SturmDoll/Vangob->player, no cast, single-target
    Kugelblitz = 5815, // SturmDoll->self, 4.0s cast, range 100 circle
    CorporalPunishment = 5613, // Helper->location, range 8 circle
    CermetDrill = 5812 // Vangob->self, range 8+R width 5 rect
}

public enum SID : uint
{
    Electrocution = 666, // Boss->player, extra=0x0
    Prey = 1051, // none->player, extra=0x0
    Stun = 149, // Boss->player, extra=0x0
    Fetters = 1010, // Boss->player, extra=0x18/0xC/0xD/0xE
    Pyretic = 1049, // none->player, extra=0x0
    FleshWound = 624, // none->player, extra=0x0
    VulnerabilityUp = 1054, // none->player, extra=0x0
    PhysicalVulnerabilityUp = 657, // Boss->player, extra=0x1/0x2/0x3/0x4/0x5
    Frostbite = 285, // none->player, extra=0x0
    DirectAttack = 1042, // none->player, extra=0x0
    DeepFreeze = 3479, // none->player, extra=0x1
    Throttle = 938, // none->player, extra=0x0, 20s, KO when it runs out; comes with Direct Attack 1028 (lets you hit the Alarum)
    ConcentratedPoison = 677 // none->player, extra=0x0
}

public enum IconID : uint
{
    Sizzlebeam = 24, // player->self
    Prey = 41 // player->self
}

class UplanderDoom(BossModule module) : Components.SingleTargetCast(module, AID.UplanderDoomFirst);
class Zoomdoom(BossModule module) : Components.StandardAOEs(module, AID.Zoomdoom, 6f);
class CorporalPunishment(BossModule module) : Components.StandardAOEs(module, AID.CorporalPunishment, 8f);
class Sizzlebeam(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeRect(64f, 3f), (uint)IconID.Sizzlebeam, AID.Sizzlebeam, 5.6f);
class Sizzlespark(BossModule module) : Components.RaidwideCast(module, AID.Sizzlespark);
class CermetDrill(BossModule module) : Components.Cleave(module, AID.CermetDrill, new AOEShapeRect(8.1f, 2.5f), (uint)OID.Vangob);
class Kugelblitz(BossModule module) : Components.CastInterruptHint(module, AID.Kugelblitz);

class Prey(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Prey, null, 7f, 12.4f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.GobbieGrab)
            Spreads.Clear();
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!IsSpreadTarget(actor))
            base.AddAIHints(slot, actor, assignment, hints);
    }
}

class Spikes(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCustom _shape = new(BuildShape());
    private const float CrossTime = 8f;
    private bool _up = true;
    private DateTime _rising;
    private BitMask _crossing;

    private static RelSimplifiedComplexPolygon BuildShape()
    {
        var safe = new PolygonClipper.Operand(CurveApprox.Circle(15f, 0.05f));
        foreach (var (x, z) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
            safe.AddContour(CurveApprox.Rect(new WDir(23.4f * x, 23.4f * z), new WDir(7.1f, 0f), new WDir(0f, 7.1f)));
        return new PolygonClipper().Difference(new(CurveApprox.Rect(new WDir(31f, 0f), new WDir(0f, 31f))), safe);
    }

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_up)
            yield return new(_shape, Arena.Center, Color: ArenaColor.Danger, Risky: !MustCross(slot));
        else if (_rising != default)
            yield return new(_shape, Arena.Center, default, _rising, ArenaColor.AOE, false);
    }

    private bool MustCross(int slot) => (_up || _rising != default) && _crossing[slot] && Module.FindComponent<Cage>()?.IsCaged(slot) != true;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (MustCross(slot))
            hints.Add("Run across the spikes to the centre!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (MustCross(slot))
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Arena.Center, 15f), WorldState.FutureTime(CrossTime));
    }

    public override void Update()
    {
        foreach (var (slot, player) in Raid.WithSlot())
        {
            var off = (player.Position - Arena.Center).Abs();
            if (off.X > 16.3f && off.Z > 16.3f)
                _crossing.Set(slot);
            else if (off.Length() < 15f)
                _crossing.Clear(slot);
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID != (uint)OID.SpikeFloor)
            return;
        switch (state)
        {
            case 0x00040008:
                _up = false;
                _rising = default;
                break;
            case 0x00100020:
                _rising = WorldState.FutureTime(2f);
                break;
            case 0x00010002:
                _up = true;
                _rising = default;
                break;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_rising != default)
            hints.Add("Spikes rising: get inside the centre circle!");
    }
}

class WeightOfTheWorld(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeRect _shape = new(60f, 5.5f, 5.5f);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var b in Module.Enemies(OID.WeightOfTheWorld))
            if (!b.IsDestroyed)
                yield return new(_shape, b.Position, b.Rotation);
    }
}

class Pyretic(BossModule module) : Components.StayMove(module)
{
    private const float HitCost = 900f;
    private BitMask _affected;

    public bool IsAffected(int slot) => _affected[slot];
    public bool CanAttack(int slot) => _affected[slot] && !PlayerStates[slot].Requirement.HasFlag(Requirement.NoActions);

    public override void Update()
    {
        var padlock = Module.Enemies(OID.Padlock).FirstOrDefault(p => p.IsTargetable && !p.IsDead);
        foreach (var (slot, player) in Raid.WithSlot().IncludedInMask(_affected))
            PlayerStates[slot] = new(Allowed(player, padlock), WorldState.CurrentTime);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (CanAttack(slot))
            hints.Add("Break the Padlock, stop at half HP!", false);
    }

    private static Requirement Allowed(Actor player, Actor? padlock)
    {
        var spare = player.HPMP.CurHP - player.HPMP.MaxHP * 0.5f;
        if (padlock == null || spare < HitCost)
            return Requirement.Stay;
        var mustWalk = player.Role is Role.Tank or Role.Melee && player.DistanceToHitbox(padlock) > 3f;
        return mustWalk && spare >= 3 * HitCost ? Requirement.None : Requirement.NoMove;
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Pyretic && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
            _affected.Set(slot);
            SetState(slot, new(Requirement.Stay, WorldState.CurrentTime));
        }
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Pyretic && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
            _affected.Clear(slot);
            ClearState(slot);
        }
    }
}

class Cage(BossModule module) : BossComponent(module)
{
    private const float HalfSize = 6.85f;
    private const float VentRadius = 0.2f;
    private WPos? _center;
    private BitMask _caged;
    private bool _gas;

    public bool Active => _center != null;
    public bool IsCaged(int slot) => _caged[slot];
    private Actor? Vent => _center is WPos c ? Module.Enemies(OID.PoisonVent).FirstOrDefault(v => !v.IsDestroyed && v.Position.InCircle(c, 9f)) : null;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.GobbieLob)
        {
            _center = new(caster.Position.X < 0 ? -23f : 23f, caster.Position.Z < 0 ? -23f : 23f);
            _caged.Reset();
            foreach (var t in spell.Targets)
                _caged.Set(Raid.FindSlot(t.ID));
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID == (uint)OID.PoisonVent)
            _gas = state == 0x00040008;
        if (actor.OID == (uint)OID.CageWall && state == 0x00010000 && _center != null && actor.Position.InCircle(_center.Value, 3f))
        {
            _center = null;
            _caged.Reset();
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_center == null || !_caged[slot])
            return;
        hints.Add("Stay off the cage walls!", false);
        if (Vent is Actor vent)
            hints.Add("Stand exactly on the vent!", _gas && !actor.Position.InCircle(vent.Position, VentRadius));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_center is not WPos c)
            return;
        if (!_caged[slot])
        {
            hints.AddForbiddenZone(ShapeDistance.Rect(c, new WDir(0f, 1f), HalfSize + 0.5f, HalfSize + 0.5f, HalfSize + 0.5f));
            return;
        }
        hints.AddForbiddenZone(ShapeDistance.InvertedRect(c, new WDir(0f, 1f), HalfSize - 1.5f, HalfSize - 1.5f, HalfSize - 1.5f));
        if (Vent is Actor vent)
            hints.AddForbiddenZone(ShapeDistance.PrecisePosition(vent.Position, new WDir(0f, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_center is WPos c)
            Arena.AddRect(c, new WDir(0f, 1f), HalfSize, HalfSize, HalfSize, ArenaColor.Border);
        if (_caged[pcSlot] && Vent is Actor vent)
            Arena.AddCircle(vent.Position, 0.5f, _gas ? ArenaColor.Danger : ArenaColor.Safe);
    }
}

class Throttle(BossModule module) : BossComponent(module)
{
    private readonly DateTime[] _expire = new DateTime[PartyState.MaxPartySize];

    public bool IsThrottled(int slot) => slot is >= 0 and < PartyState.MaxPartySize && _expire[slot] != default;
    private Actor? Alarum => Module.Enemies(OID.Alarum).FirstOrDefault(a => a.IsTargetable && !a.IsDead);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (IsThrottled(slot) && Alarum != null)
            hints.Add($"Kill the Alarum! Throttle in {Math.Max(0, (_expire[slot] - WorldState.CurrentTime).TotalSeconds):f0}s");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (IsThrottled(slot) && Alarum is Actor alarum)
            hints.ForcedTarget = alarum;
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Throttle && Raid.TryFindSlot(actor.InstanceID, out var slot))
            _expire[slot] = status.ExpireAt;
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Throttle && Raid.TryFindSlot(actor.InstanceID, out var slot))
            _expire[slot] = default;
    }
}

class A7NQuickthinxStates : StateMachineBuilder
{
    public A7NQuickthinxStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<UplanderDoom>()
            .ActivateOnEnter<Zoomdoom>()
            .ActivateOnEnter<CorporalPunishment>()
            .ActivateOnEnter<Sizzlebeam>()
            .ActivateOnEnter<Sizzlespark>()
            .ActivateOnEnter<Prey>()
            .ActivateOnEnter<CermetDrill>()
            .ActivateOnEnter<Kugelblitz>()
            .ActivateOnEnter<Spikes>()
            .ActivateOnEnter<WeightOfTheWorld>()
            .ActivateOnEnter<Pyretic>()
            .ActivateOnEnter<Cage>()
            .ActivateOnEnter<Throttle>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 138, NameID = 3376)]
public class A7NQuickthinx(ModuleInit init) : BossModule(init, default, new ArenaBoundsSquare(29.5f))
{
    private static readonly uint[] _adds = [(uint)OID.TrueHeart, (uint)OID.Padlock, (uint)OID.SturmDoll, (uint)OID.PanzerDoll, (uint)OID.Vangob, (uint)OID.Alarum];

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var caged = FindComponent<Cage>()?.IsCaged(slot) == true;
        var pyretic = FindComponent<Pyretic>();
        var throttled = FindComponent<Throttle>()?.IsThrottled(slot) == true;
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = (OID)e.Actor.OID switch
            {
                OID.Alarum => throttled ? 10 : AIHints.Enemy.PriorityPointless,
                _ when throttled => AIHints.Enemy.PriorityPointless,
                OID.Padlock when pyretic?.CanAttack(slot) == true => 1,
                _ when pyretic?.IsAffected(slot) == true => AIHints.Enemy.PriorityForbidden,
                OID.Vangob => caged ? 1 : AIHints.Enemy.PriorityPointless,
                OID.TrueHeart or OID.Padlock or OID.SturmDoll or OID.PanzerDoll when caged => AIHints.Enemy.PriorityForbidden,
                OID.TrueHeart => 5,
                OID.Padlock => 4,
                OID.SturmDoll => 3,
                OID.PanzerDoll => 2,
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
