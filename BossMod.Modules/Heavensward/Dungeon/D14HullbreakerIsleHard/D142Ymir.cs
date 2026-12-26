namespace BossMod.Heavensward.Dungeon.D14HullbreakerIsleHard.D142Ymir;

public enum OID : uint
{
    Boss = 0x1643,
    YmirIce = 0x1644,
    Icicle = 0x1645,
    Helper = 0x1679,
    Slime = 0x1EA0D7
}

public enum AID : uint
{
    AutoAttack = 872,

    Submerge = 6113,
    Emerge = 6114,
    HeadSnatch = 6123,
    BlanketThunder = 6124,
    LightningChain = 6125,
    ExcretionVisual = 6115,
    Excretion = 6116,
    MegavoltVisual = 6118,
    Megavolt = 6117,
    FlashFreeze = 6119,
    IcebergVisual = 6120,
    Iceberg = 6121,
    Shardstorm = 6122
}

public enum SID : uint
{
    Fetters = 901,
    ThinIce = 911,
    LightningChain = 1077,
    VulnerabilityUp = 64
}

public enum IconID : uint
{
    Megavolt = 23,
    Iceberg = 67
}

public enum TetherID : uint
{
    LightningChain = 50
}

class BlanketThunder(BossModule module) : Components.RaidwideCast(module, AID.BlanketThunder);
class FlashFreeze(BossModule module) : Components.RaidwideCast(module, AID.FlashFreeze);
class LightningChain(BossModule module) : Components.Chains(module, (uint)TetherID.LightningChain, AID.LightningChain)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Partners[slot].Partner is Actor partner)
            hints.AddForbiddenZone(ShapeDistance.Circle(partner.Position, 15.5f), WorldState.FutureTime(3));
    }
}
class Excretion(BossModule module) : Components.StandardAOEs(module, AID.Excretion, 3f);
class Iceberg(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Iceberg, AID.Iceberg, 6f, 5.4f);

class ThinIce(BossModule module) : Components.Knockback(module, ignoreImmunes: true, stopAtWall: true)
{
    private readonly Megavolt? _megavolt = module.FindComponent<Megavolt>();
    private readonly Iceberg? _iceberg = module.FindComponent<Iceberg>();
    private WPos _stepStart;

    private const float SlideDistance = 10;
    private const int Directions = 72;

    private static bool OnIce(Actor actor) => actor.FindStatus(SID.ThinIce) != null;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (OnIce(actor))
            yield return new(actor.Position, SlideDistance, default, null, actor.Rotation, Kind.DirForward);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (OnIce(actor))
            hints.Add($"Thin ice: each step slides you {SlideDistance:f0}y, move only when you must!", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!OnIce(actor))
            return;

        if (actor.LastFrameMovement == default)
            _stepStart = actor.Position;
        else if (!actor.Position.InCircle(_stepStart, 1))
        {
            hints.ForcedMovement = default(Vector3);
            return;
        }

        var isUnsafe = DestinationUnsafe(slot, actor);
        List<(Angle dir, Angle halfWidth)> steps = [];
        if (_megavolt?.WantsPuddle(slot, actor) == true)
        {
            if (_megavolt.AssignedSlime(slot) is Actor slime)
                steps = StepsToSlime(actor, slime.Position, isUnsafe);
        }
        else if (isUnsafe.CallOnce(actor.Position))
        {
            steps = Steps(actor, p => !isUnsafe.CallOnce(p));
            if (steps.Count == 0)
                return;
        }
        else if (actor.Role is Role.Tank or Role.Melee && _iceberg?.Active != true && Target() is Actor target)
        {
            var range = target.HitboxRadius + actor.HitboxRadius + 2.5f;
            var distance = (target.Position - actor.Position).Length();
            if (distance > range + 0.5f)
                steps = Steps(actor, p => p.InCircle(target.Position, range) && !isUnsafe.CallOnce(p));
            if (distance > range + SlideDistance && steps.Count == 0)
                steps = Steps(actor, p => p.InCircle(target.Position, distance - 8) && !isUnsafe.CallOnce(p));
        }

        if (steps.Count == 0)
        {
            hints.ForcedMovement = default(Vector3);
            return;
        }

        var allowed = ShapeDistance.Union([.. steps.Select(s => ShapeDistance.Cone(actor.Position, 50, s.dir, s.halfWidth))]);
        hints.AddForbiddenZone(allowed.Inverted(), WorldState.CurrentTime);
    }

    private Actor? Target() => Module.Enemies(OID.YmirIce).Concat(Module.Enemies(OID.Boss)).FirstOrDefault(e => e.IsTargetable && !e.IsDead);

    private List<(Angle, Angle)> StepsToSlime(Actor actor, WPos slime, PointTest isUnsafe)
    {
        var distance = (slime - actor.Position).Length();
        if (distance <= SlideDistance + 1)
            return [(Angle.FromDirection(slime - actor.Position), Angle.Asin(Math.Min(1, 1.5f / Math.Max(1.5f, distance))))];
        var steps = Steps(actor, p => p.InCircle(slime, SlideDistance) && !isUnsafe.CallOnce(p));
        return steps.Count > 0 ? steps : Steps(actor, p => (p - slime).Length() < distance - 5 && !isUnsafe.CallOnce(p));
    }

    private List<(Angle, Angle)> Steps(Actor actor, Func<WPos, bool> landing)
    {
        var width = 360.Degrees() / Directions;
        var good = new bool[Directions];
        for (var i = 0; i < Directions; ++i)
        {
            var dir = (i * width).ToDirection();
            var distance = Math.Min(SlideDistance, Arena.IntersectRayBounds(actor.Position, dir) - 0.1f);
            good[i] = distance > 1 && _megavolt?.CrossesSlime(actor.Position, dir, distance) != true && landing(actor.Position + distance * dir);
        }

        List<(Angle, Angle)> steps = [];
        for (var i = 0; i < Directions; ++i)
            if (good[i] && good[(i + 1) % Directions])
                steps.Add(((i + 0.5f) * width, width * 0.5f));
        return steps;
    }
}

class Megavolt(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _slimes = module.Enemies(OID.Slime);
    private BitMask _targets;
    private DateTime _activation;
    private const float SlimeRadius = 2.5f;

    private IEnumerable<Actor> ActiveSlimes => _slimes.Where(s => s.EventState != 7);

    public bool WantsPuddle(int slot, Actor actor) => _targets[slot] && actor.FindStatus(SID.Fetters) == null;

    public bool CrossesSlime(WPos from, WDir dir, float length) => ActiveSlimes.Any(s => s.Position.InRect(from, dir, length, 0, SlimeRadius + 0.5f));

    public Actor? AssignedSlime(int slot)
    {
        var slimes = ActiveSlimes.ToList();
        foreach (var (s, p) in Raid.WithSlot())
        {
            if (!_targets[s] || p.FindStatus(SID.Fetters) != null)
                continue;
            var best = slimes.MinBy(x => (x.Position - p.Position).LengthSq());
            if (s == slot)
                return best;
            if (best != null)
                slimes.Remove(best);
        }
        return null;
    }

    public override void Update()
    {
        if (_targets.Any() && WorldState.CurrentTime > _activation.AddSeconds(3))
            _targets.Reset();
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Megavolt && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
            _targets.Set(slot);
            _activation = WorldState.FutureTime(9.2f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Megavolt && Raid.TryFindSlot(spell.MainTargetID, out var slot))
            _targets.Clear(slot);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_targets[slot] && actor.FindStatus(SID.Fetters) == null)
            hints.Add("Stand in a slime puddle!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.FindStatus(SID.Fetters) != null)
            return;
        if (_targets[slot])
        {
            if (AssignedSlime(slot) is Actor slime)
                hints.GoalZones.Add(AIHints.GoalSingleTarget(slime.Position, 1.5f, 10));
            return;
        }
        foreach (var s in ActiveSlimes)
            hints.AddForbiddenZone(ShapeDistance.Circle(s.Position, SlimeRadius + 0.5f));
        foreach (var (s, p) in Raid.WithSlot().Exclude(slot))
            if (_targets[s])
                hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, 3.5f), _activation);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var s in ActiveSlimes)
            Arena.ZoneCircle(s.Position, SlimeRadius, _targets[pcSlot] ? ArenaColor.SafeFromAOE : ArenaColor.AOE);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (s, p) in Raid.WithSlot())
            if (_targets[s])
                Arena.AddCircle(p.Position, 3, ArenaColor.Danger);
    }
}

class Shardstorm(BossModule module) : Components.GenericAOEs(module, AID.Shardstorm)
{
    private readonly List<(Actor icicle, DateTime activation)> _icicles = [];
    private static readonly AOEShapeCircle _shape = new(15);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _icicles.Select(i => new AOEInstance(_shape, i.icicle.Position, default, i.activation));

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Icicle)
            _icicles.Add((actor, WorldState.FutureTime(9.8f)));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            var i = _icicles.FindIndex(i => i.icicle == caster);
            if (i >= 0)
                _icicles[i] = (caster, Module.CastFinishAt(spell));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _icicles.RemoveAll(i => i.icicle == caster);
        }
    }

    public override void OnActorDestroyed(Actor actor) => _icicles.RemoveAll(i => i.icicle == actor);
}

class D142YmirStates : StateMachineBuilder
{
    public D142YmirStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BlanketThunder>()
            .ActivateOnEnter<FlashFreeze>()
            .ActivateOnEnter<LightningChain>()
            .ActivateOnEnter<Excretion>()
            .ActivateOnEnter<Iceberg>()
            .ActivateOnEnter<Shardstorm>()
            .ActivateOnEnter<Megavolt>()
            .ActivateOnEnter<ThinIce>()
            .Raw.Update = () => module.Enemies(OID.Boss).Concat(module.Enemies(OID.YmirIce)).Any(e => e.IsDead);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 172, NameID = 4911)]
public class D142Ymir(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos ArenaCenter = new(-80.55f, -123.65f);
    private static readonly ArenaBoundsCustom arena = new(21, new([new RelPolygonWithHoles([new(6.96f, -18.82f), new(11.09f, -17.53f), new(12.28f, -16.10f), new(12.73f, -16.10f), new(14.22f, -14.90f), new(15.98f, -9.86f), new(17.49f, -8.10f), new(17.71f, -7.41f), new(19.05f, -6.43f), new(19.05f, 3.11f), new(18.11f, 3.83f), new(18.84f, 6.48f), new(17.43f, 8.73f), new(14.51f, 11.16f), new(14.01f, 14.44f), new(10.93f, 16.49f), new(10.14f, 18.08f), new(9.00f, 18.36f), new(7.92f, 19.18f), new(6.78f, 18.95f), new(6.34f, 19.62f), new(3.79f, 19.90f), new(0.03f, 19.40f), new(-1.53f, 19.67f), new(-3.57f, 18.65f), new(-6.53f, 18.65f), new(-8.94f, 17.85f), new(-11.62f, 15.71f), new(-12.12f, 14.42f), new(-13.15f, 13.40f), new(-13.89f, 13.40f), new(-18.70f, 9.12f), new(-18.70f, 4.56f), new(-19.05f, 4.50f), new(-19.05f, -5.12f), new(-18.63f, -5.24f), new(-18.17f, -8.09f), new(-16.45f, -9.80f), new(-16.45f, -10.31f), new(-15.11f, -11.63f), new(-14.51f, -12.54f), new(-13.80f, -12.71f), new(-13.99f, -13.45f), new(-12.55f, -15.47f), new(-9.42f, -17.55f), new(-7.03f, -18.35f), new(-4.45f, -18.35f), new(-1.09f, -18.83f), new(2.48f, -19.85f), new(4.66f, -19.85f)])]));

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actors(Enemies((uint)OID.Boss), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.YmirIce), ArenaColor.Enemy);
    }
}
