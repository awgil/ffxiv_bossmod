namespace BossMod.Heavensward.Raid.A3NLivingLiquid;

public enum OID : uint
{
    Boss = 0x132D, // R1.606-3.500, x1
    Helper = 0x1332, // R0.500, x23
    HydrateCore = 0x1331, // R0.800, x0 (spawn during fight), shows up for every form change
    LiquidLimb = 0x132E, // R1.600, x0 (spawn during fight), second hand
    GearLubricant = 0x132F, // R1.000, x0 (spawn during fight), tornado adds, blow up after a few seconds
    Pool = 0x1E9998, // R0.500, x0 (spawn during fight), EventObj type, 8y water pool (tornado centre, Cascade x3)
}

public enum AID : uint
{
    AutoAttackHuman = 4845, // Boss->player, no cast, single-target
    FluidSwing = 4846, // Boss->self, no cast, range 8+R ?-degree cone
    Splash = 4847, // Boss->self, no cast, range 80+R circle, raidwide x3
    ProteanWaveBoss = 4848, // Boss->self, 3.0s cast, range 36+R ?-degree cone
    ProteanWave = 4849, // Helper->self, 3.0s cast, range 39+R ?-degree cone
    SluiceVisual = 4850, // Boss->self, 3.0s cast, single-target
    SluiceSpread = 4851, // Helper->players, no cast, range 5 circle
    SluicePuddle = 4852, // Helper->location, 3.0s cast, range 5 circle
    FluidSwingFinal = 4853, // Boss->self, no cast, range 8+R ?-degree cone
    Valve = 4854, // Boss->self, no cast, single-target
    Cascade = 4855, // Boss->self, 4.0s cast, range 80+R circle, raidwide, then three pools
    CascadeEnrage = 4856, // Boss->self, 10.0s cast, range 80+R circle
    Ferrofluid = 4858, // Boss->self, 6.0s cast, range 80, resolves the magnet pair
    AutoAttackHand = 4859, // Boss->player, no cast, single-target
    AutoAttackHands = 4860, // Boss/LiquidLimb->player, no cast, single-target
    FluidStrike = 4861, // Boss->self, no cast, range 10+R ?-degree cone
    FluidStrikeHands = 4862, // Boss/LiquidLimb->self, no cast, range 10+R ?-degree cone
    WashAway = 4863, // Boss->self, 3.0s cast, range 80+R circle, ~20y knockback in a random direction per player
    Contamination = 4867, // Boss->player, no cast, single-target, someone in the pool
    Drainage = 4868, // Boss->players, no cast, range 6 circle on whoever holds the tether
    SevereContamination = 4869, // Boss->self, no cast, range 80+R circle, raidwide during the tornado
    Magnetism = 4871, // Helper->self, no cast, opposite charges pull together ~12-14y each
    Ultramagnetism = 4872, // Helper->self, no cast, opposite charges that touched, Atrophy
    Repel = 4873, // Helper->self, no cast, same charges push apart ~10y each
    OilBlast = 4874, // GearLubricant->self, no cast, range 80 circle
    FormChangeHand = 3874, // Boss->self, no cast, single-target
    FormChangeHuman = 3876, // Boss->self, no cast, single-target
    FormChangeHuman2 = 3878, // Boss->self, no cast, single-target
    HydrateCore1 = 3880, // HydrateCore->self, no cast, single-target
    Hydromorph = 3881, // HydrateCore->self, no cast, single-target
    HydrateCore2 = 4160, // HydrateCore->self, no cast, single-target
}

public enum SID : uint
{
    Stun = 149, // none->player, extra=0x0, the electric field past 22.5y
    Paralysis = 216, // none->player, extra=0x0
    Electrocution = 288, // none->player, extra=0x0
    Dropsy = 289, // none->player, extra=0x0, standing in a pool
    BluntResistanceDown = 573, // LiquidLimb/Boss->player, extra=0x1-0x6
    Atrophy = 647, // Helper->player, extra=0x0
    Invincibility = 671, // none->Helper/Boss/LiquidLimb, extra=0x0
    PositiveCharge = 698, // none->player, extra=0x0
    NegativeCharge = 699, // none->player, extra=0x0
    Anthropomorph = 766, // none->Boss, extra=0x18, man
    Chiromorph = 767, // none->Boss, extra=0x19, hand
    Anemomorph = 768, // none->Boss, extra=0x1A, tornado
}

public enum IconID : uint
{
    Sluice = 26, // player->self
    PositiveCharge = 48, // player->self
    NegativeCharge = 49, // player->self
}

public enum TetherID : uint
{
    Drainage = 5, // player->Boss, moves to whoever steps between the holder and the boss
    Ferrofluid = 38, // player->player
}

class TimedCleaves(BossModule module) : Components.GenericAOEs(module)
{
    private const float ShowAhead = 2.5f;
    private static readonly AOEShapeCone _swing = new(11.5f, 45f.Degrees());
    private readonly Dictionary<ulong, (AID Aid, int Count, DateTime Last)> _last = [];

    private static float[] Gaps(AID aid) => aid switch
    {
        AID.FluidSwing => [16.2f, 9.4f, 14.2f],
        AID.FluidSwingFinal => [3.1f, 24.4f, 6.5f, 15.3f],
        _ => [],
    };

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (id, l) in _last)
        {
            var src = WorldState.Actors.Find(id);
            if (src == null || src.IsDead || !src.IsTargetable)
                continue;
            var gaps = Gaps(l.Aid);
            if (gaps.Length == 0)
                continue;
            var gap = gaps[Math.Min(l.Count - 1, gaps.Length - 1)];
            var next = l.Last.AddSeconds(gap);
            var left = (next - WorldState.CurrentTime).TotalSeconds;
            if (left is < ShowAhead and > -2)
                yield return new(_swing, src.Position, src.Rotation, next);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        var aid = (AID)spell.Action.ID;
        if (aid is AID.FluidSwing or AID.FluidSwingFinal)
        {
            var count = _last.TryGetValue(caster.InstanceID, out var l) && l.Aid == aid ? l.Count + 1 : 1;
            _last[caster.InstanceID] = (aid, count, WorldState.CurrentTime);
        }
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID is SID.Anthropomorph or SID.Chiromorph or SID.Anemomorph)
            _last.Clear();
    }
}

class HandStrike(BossModule module) : Components.Cleave(module, AID.FluidStrike, new AOEShapeCone(11.6f, 45f.Degrees()))
{
    private bool Active => Module.PrimaryActor.FindStatus(SID.Chiromorph) != null;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class LimbStrike(BossModule module) : Components.Cleave(module, AID.FluidStrikeHands, new AOEShapeCone(11.6f, 45f.Degrees()), (uint)OID.LiquidLimb);

class Splash(BossModule module) : Components.CastCounter(module, AID.Splash)
{
    private DateTime _next;
    private int _swings, _finalSwings, _hitsLeft;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FluidSwing:
                ++_swings;
                if (_swings is 1 or 2)
                    _next = WorldState.FutureTime(4.1f);
                else if (_swings == 4)
                    _next = WorldState.FutureTime(6.1f);
                break;
            case AID.FluidSwingFinal:
                if (++_finalSwings == 3)
                    _next = WorldState.FutureTime(2.1f);
                break;
            case AID.Splash:
                ++NumCasts;
                if (_hitsLeft <= 0)
                    _hitsLeft = 3;
                if (--_hitsLeft <= 0)
                    _next = default;
                break;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if ((_next != default && (_next - WorldState.CurrentTime).TotalSeconds < 5) || _hitsLeft > 0)
            hints.Add("Raidwide x3 (Splash)");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_next != default)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), _next, AIHints.PredictedDamageType.Raidwide, 3, _next.AddSeconds(2.2f));
    }
}

class ProteanWave(BossModule module) : Components.GroupedAOEs(module, [AID.ProteanWaveBoss, AID.ProteanWave], new AOEShapeCone(39.5f, 15f.Degrees()));
class SluiceSpread(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Sluice, AID.SluiceSpread, 5f, 6f);
class SluicePuddle(BossModule module) : Components.StandardAOEs(module, AID.SluicePuddle, 5f);
class Cascade(BossModule module) : Components.RaidwideCast(module, AID.Cascade);
class CascadeEnrage(BossModule module) : Components.CastHint(module, AID.CascadeEnrage, "Enrage!", true);
class Pools(BossModule module) : Components.Voidzone(module, 8f, OID.Pool);

class WashAway(BossModule module) : Components.CastCounter(module, AID.WashAway)
{
    private DateTime _activation;

    private static bool Immune(Actor a) => a.FindStatus(ClassShared.SID.Surecast) != null || a.FindStatus(WAR.SID.ArmsLength) != null;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.WashAway)
            _activation = Module.CastFinishAt(spell);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.WashAway)
        {
            _activation = default;
            ++NumCasts;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_activation != default && !Immune(actor))
            hints.Add("Wash Away: stand in the very middle (or use knockback immunity)!", !actor.Position.InCircle(Module.Center, 2.5f));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_activation != default && !Immune(actor))
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Module.Center, 2f), _activation);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (_activation != default)
            Arena.ZoneCircle(Module.Center, 2f, ArenaColor.SafeFromAOE);
    }
}

class Drainage(BossModule module) : Components.GenericBaitAway(module, AID.Drainage, centerAtTarget: true, damageType: AIHints.PredictedDamageType.Tankbuster)
{
    private static readonly AOEShapeCircle _circle = new(6f);
    private Actor? _holder;
    private DateTime _activation;

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_holder != null)
            CurrentBaits.Add(new(Module.PrimaryActor, _holder, _circle, _activation));
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Drainage)
        {
            if (_activation == default)
                _activation = WorldState.FutureTime(8.1f);
            _holder = source;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Drainage)
        {
            _holder = null;
            _activation = default;
            ++NumCasts;
        }
    }

    private Actor? Interceptor() => _holder == null || _holder.Role == Role.Tank ? null : Raid.WithoutSlot().Where(p => p.Role == Role.Tank && !p.IsDead).MinBy(p => (p.Position - _holder.Position).LengthSq());

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor == _holder && actor.Role != Role.Tank)
            hints.Add("Drainage tether: let a tank step between you and the boss!");
        else if (actor == Interceptor())
            hints.Add("Take the Drainage tether: stand between its holder and the boss");
        base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (_holder != null && actor == Interceptor())
        {
            var boss = Module.PrimaryActor.Position;
            var spot = boss + (_holder.Position - boss) * 0.5f;
            hints.GoalZones.Add(AIHints.GoalSingleTarget(spot, 1.5f, 5f));
        }
    }
}

class Ferrofluid(BossModule module) : BossComponent(module)
{
    private const float PoolRadius = 8f;
    private const float PullStart = 16f;
    private readonly List<(Actor A, Actor B, WDir Axis)> _pairs = [];
    private DateTime _activation;

    private static bool Opposite(Actor a, Actor b) => (a.FindStatus(SID.PositiveCharge) != null) != (b.FindStatus(SID.PositiveCharge) != null);

    private (Actor Partner, WDir Axis)? Pair(Actor actor)
    {
        foreach (var (a, b, axis) in _pairs)
        {
            if (a == actor)
                return (b, axis);
            if (b == actor)
                return (a, axis);
        }
        return null;
    }

    private WDir BestAxis(Actor a, Actor b)
    {
        var current = (a.Position - b.Position).Normalized();
        if (current == default)
            current = new(1, 0);
        var pools = Module.Enemies(OID.Pool).Where(p => !p.IsDestroyed).Select(p => p.Position).ToList();
        if (pools.Count == 0)
            return current;
        float[] radii = Opposite(a, b) ? [3f, 6f, 9f, 12f, 15f, PullStart, 17.5f] : [9f, 10.5f, 12f, 13.5f];
        var best = current;
        var bestScore = float.MinValue;
        for (var deg = 0; deg < 180; deg += 5)
        {
            var dir = ((float)deg).Degrees().ToDirection();
            var clearance = float.MaxValue;
            foreach (var r in radii)
                foreach (var s in (ReadOnlySpan<float>)[1f, -1f])
                    foreach (var pool in pools)
                        clearance = Math.Min(clearance, (Module.Center + dir * (r * s) - pool).Length() - PoolRadius);
            var score = Math.Min(clearance, 3f) - 0.01f * (1 - Math.Abs(dir.Dot(current)));
            if (score > bestScore)
            {
                bestScore = score;
                best = dir;
            }
        }
        return best;
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Ferrofluid && WorldState.Actors.Find(tether.Target) is { } target)
            _pairs.Add((source, target, BestAxis(source, target)));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Ferrofluid)
            _activation = Module.CastFinishAt(spell, 1.1f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.Magnetism or AID.Repel)
        {
            _pairs.Clear();
            _activation = default;
        }
    }

    private bool PairSafe(Actor a, Actor b)
    {
        var sep = (a.Position - b.Position).Length();
        if (Opposite(a, b))
            return sep >= 30f;
        if (sep > 3f)
            return false;
        var dir = (a.Position - b.Position).Normalized();
        if (dir == default)
            return false;
        var pools = Module.Enemies(OID.Pool).Where(p => !p.IsDestroyed).ToList();
        bool Clear(WPos land) => land.InCircle(Module.Center, 22f) && !pools.Any(p => land.InCircle(p.Position, PoolRadius));
        return Clear(a.Position + dir * 11f) && Clear(b.Position - dir * 11f);
    }

    private WPos Spot(Actor actor, Actor partner, WDir axis)
    {
        var side = (actor.Position - partner.Position).Dot(axis) >= 0 ? 1f : -1f;
        if (actor.Position == partner.Position)
            side = actor.InstanceID < partner.InstanceID ? 1f : -1f;
        return Module.Center + axis * (side * (Opposite(actor, partner) ? PullStart : 1f));
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Pair(actor) is var (partner, axis))
        {
            var spot = Spot(actor, partner, axis);
            if (Opposite(actor, partner))
                hints.Add("Opposite charges: go to your spot across from your partner (30y+ apart)!", !actor.Position.InCircle(spot, 3f));
            else
                hints.Add("Same charges: stack with your partner in the middle, lined up so the push misses the pools!", !actor.Position.InCircle(spot, 2f));
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Pair(actor) is not var (partner, axis))
            return;
        var activation = _activation != default ? _activation : WorldState.FutureTime(7f);
        var spot = Spot(actor, partner, axis);
        hints.AddForbiddenZone(ShapeDistance.InvertedCircle(spot, Opposite(actor, partner) ? 2f : 1f), activation);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (a, b, _) in _pairs)
            Arena.AddLine(a.Position, b.Position, PairSafe(a, b) ? ArenaColor.Safe : ArenaColor.Danger);
        if (Pair(pc) is var (partner, axis))
            Arena.AddCircle(Spot(pc, partner, axis), Opposite(pc, partner) ? 2f : 1f, ArenaColor.Safe);
    }
}

class A3NLivingLiquidStates : StateMachineBuilder
{
    public A3NLivingLiquidStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TimedCleaves>()
            .ActivateOnEnter<HandStrike>()
            .ActivateOnEnter<LimbStrike>()
            .ActivateOnEnter<Splash>()
            .ActivateOnEnter<ProteanWave>()
            .ActivateOnEnter<SluiceSpread>()
            .ActivateOnEnter<SluicePuddle>()
            .ActivateOnEnter<Cascade>()
            .ActivateOnEnter<CascadeEnrage>()
            .ActivateOnEnter<Pools>()
            .ActivateOnEnter<WashAway>()
            .ActivateOnEnter<Drainage>()
            .ActivateOnEnter<Ferrofluid>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 114, NameID = 3765)]
public class A3NLivingLiquid(ModuleInit init) : BossModule(init, new(58f, -63f), new ArenaBoundsCircle(22.5f))
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = (OID)e.Actor.OID switch
            {
                OID.GearLubricant => 2,
                _ when e.Actor.FindStatus(SID.Invincibility) != null => AIHints.Enemy.PriorityPointless,
                _ => 0
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.LiquidLimb), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.GearLubricant), ArenaColor.Enemy);
    }
}
