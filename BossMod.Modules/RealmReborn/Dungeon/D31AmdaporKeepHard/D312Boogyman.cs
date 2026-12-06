namespace BossMod.RealmReborn.Dungeon.D31AmdaporKeepHard.D312Boogyman;

public enum OID : uint
{
    Boss = 0xD62, // R1.800, x1
    Doppelganger = 0xD63, // R1.800, x1 (spawn during fight, Doppelganger at ~30%)
    Luminescence = 0xD64, // R1.000, x1 (respawns ~3s after each death)
    BloodmoonSacrifice = 0xD65, // R0.750, x4 (the corpses, targetable at ~55% and ~30%)
    BloodmoonMartyr = 0xD67, // R0.750, x1
    Helper = 0xD25, // R0.500, x4
    LightPool = 0x1E9746, // R0.500, EventObj type, spawns where a Luminescence dies, lasts ~9s
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/Doppelganger->player, no cast, single-target
    SmiteOfGloom = 3169, // Boss/Doppelganger->player, 3.0s cast, range 3 circle, lands where the target stands at cast end
    RipplesOfGloom = 3170, // Boss->self, 3.0s cast, range 80 circle
    Invisible = 3171, // Boss/Doppelganger->self, 3.0s cast, single-target
    Batter = 3172, // Boss->self, 3.0s cast, range 6+R circle
    Entrance = 3173, // Boss/Doppelganger->self, 2.5s cast, range 60 120-degree cone, gaze
    Doppelganger = 3174, // Boss->self, 3.0s cast, single-target
    BanishingLightLuminescence = 3175, // Luminescence->player, 1.0s cast, single-target
    BanishingLight = 3176, // player->self, no cast, range 5 circle, when Irradiated ends; reveals and knocks back a Boogyman
    CadavericSpasm = 3177, // BloodmoonSacrifice->player, no cast, single-target
    SpontaneousCombustion = 3179, // BloodmoonMartyr->self, 15.0s cast, range 60 circle, applies Bleeding
}

public enum SID : uint
{
    Invisible = 616, // Boss/Doppelganger->Boss/Doppelganger, extra=0x0
    Irradiated = 617, // none->player, extra=0x0, 6s
    DamageUp = 443, // Boss/Doppelganger->Boss/Doppelganger, extra=0x1/0x2, a stack per Invisible cast, kept after the reveal
}

class RipplesOfGloom(BossModule module) : Components.RaidwideCast(module, AID.RipplesOfGloom);
class Batter(BossModule module) : Components.StandardAOEs(module, AID.Batter, new AOEShapeCircle(7.8f));

// Entrance is a gaze in a 120-degree cone in front of him: step out of the cone, or look away if there's no time.
class EntranceCone(BossModule module) : Components.StandardAOEs(module, AID.Entrance, Entrance.Cone);
class Entrance(BossModule module) : Components.GenericGaze(module, AID.Entrance)
{
    public static readonly AOEShapeCone Cone = new(60, 60.Degrees());
    private readonly List<Actor> _casters = [];

    public override IEnumerable<Eye> ActiveEyes(int slot, Actor actor)
        => _casters.Where(c => Cone.Check(actor.Position, c.Position, c.CastInfo!.Rotation)).Select(c => new Eye(c.Position, Module.CastFinishAt(c.CastInfo)));

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            _casters.Add(caster);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            _casters.Remove(caster);
    }
}

class SpontaneousCombustion(BossModule module) : Components.CastHint(module, AID.SpontaneousCombustion, "Kill the Bloodmoon Martyr!");
class Martyr(BossModule module) : Components.Adds(module, (uint)OID.BloodmoonMartyr, 2);
class Sacrifices(BossModule module) : Components.Adds(module, (uint)OID.BloodmoonSacrifice, 1);

// While a Boogyman is invisible (and untargetable), kill the Luminescence: it leaves a pool of light (~3y, ~9s) where it dies, and
// anyone in it gets Irradiated (6s). When that ends the player emits Banishing Light (5y), which reveals a Boogyman within about
// 5 plus his 1.8 hitbox (reveals seen from 0.9 to 6.1y). After the Doppelganger split both are invisible, so lit players split up.
// A Luminescence killed while he is visible wastes its light, so it is left alone until he starts casting Invisible; from then he
// drops to low priority. Lit players stand within 4.5y of him, anywhere (Banishing Light hits only him, never other players).
class Irradiance(BossModule module) : BossComponent(module)
{
    private const float PoolRadius = 3;
    private const float RevealRadius = 5;

    private IEnumerable<Actor> Bosses => Module.Enemies(OID.Boss).Concat(Module.Enemies(OID.Doppelganger)).Where(b => !b.IsDead);
    private IEnumerable<Actor> Invisibles => Bosses.Where(b => b.FindStatus(SID.Invisible) != null);
    private IEnumerable<Actor> Fading => Bosses.Where(b => b.CastInfo?.IsSpell(AID.Invisible) == true);
    private IEnumerable<Actor> Pools => Module.Enemies(OID.LightPool).Where(p => !p.IsDestroyed);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!Invisibles.Any())
            return;
        if (actor.FindStatus(SID.Irradiated) is var lit && lit != null)
            hints.Add($"Bring the light to Boogyman! ({Math.Max(0, (lit.Value.ExpireAt - WorldState.CurrentTime).TotalSeconds):f1}s)", false);
        else if (Pools.Any())
            hints.Add("Stand in the light!", false);
        else
            hints.Add("Kill the Luminescence, then stand in its light", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var invisibles = Invisibles.ToList();
        var fading = Fading.ToList();
        foreach (var b in fading)
            hints.SetPriority(b, AIHints.Enemy.PriorityPointless);
        foreach (var l in Module.Enemies(OID.Luminescence))
            hints.SetPriority(l, invisibles.Count > 0 || fading.Count > 0 ? 2 : AIHints.Enemy.PriorityUndesirable);
        if (invisibles.Count == 0)
            return;

        if (actor.FindStatus(SID.Irradiated) != null)
        {
            var target = AssignedBoss(slot, actor, invisibles);
            hints.GoalZones.Add(AIHints.GoalSingleTarget(target.Position, RevealRadius - 0.5f, 10));
        }
        else if (Pools.MinBy(p => (p.Position - actor.Position).LengthSq()) is var pool && pool != null)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(pool.Position, PoolRadius - 0.5f, 10));
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var p in Pools)
            Arena.ZoneCircle(p.Position, PoolRadius, ArenaColor.SafeFromAOE);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var invisibles = Invisibles.ToList();
        if (invisibles.Count == 0)
            return;
        foreach (var b in invisibles)
            Arena.Actor(b, ArenaColor.Enemy, true);
        foreach (var (_, p) in Raid.WithSlot().Where(p => p.Item2.FindStatus(SID.Irradiated) != null))
            Arena.AddCircle(p.Position, RevealRadius, p == pc ? ArenaColor.Safe : ArenaColor.Danger);
        if (_claims.GetValueOrDefault(pc.InstanceID) is var mine && mine != null)
            Arena.AddLine(pc.Position, mine.Position, ArenaColor.Safe);
    }

    // Lit players are split over the invisible Boogymen every frame: cover as many as possible, then least total walking, with a
    // KeepBias discount for each player staying on their current claim so near-ties don't flip back and forth. A player who
    // runs to the other Boogyman takes it over, and whoever had it gets the one left behind.
    private const float KeepBias = 3;
    private readonly Dictionary<ulong, Actor> _claims = [];

    public override void Update()
    {
        var invisibles = Invisibles.ToList();
        var lit = Raid.WithoutSlot().Where(p => p.FindStatus(SID.Irradiated) != null).ToList();
        if (invisibles.Count == 0 || lit.Count == 0)
        {
            _claims.Clear();
            return;
        }

        var best = new int[lit.Count];
        var bestScore = (covered: -1, cost: float.MaxValue);
        var pick = new int[lit.Count];
        var combos = (int)Math.Pow(invisibles.Count, lit.Count);
        for (var c = 0; c < combos; ++c)
        {
            var rest = c;
            var cost = 0f;
            for (var i = 0; i < lit.Count; ++i)
            {
                pick[i] = rest % invisibles.Count;
                rest /= invisibles.Count;
                var b = invisibles[pick[i]];
                cost += (b.Position - lit[i].Position).Length() - (_claims.GetValueOrDefault(lit[i].InstanceID) == b ? KeepBias : 0);
            }
            var covered = pick.Distinct().Count();
            if (covered > bestScore.covered || covered == bestScore.covered && cost < bestScore.cost)
            {
                bestScore = (covered, cost);
                pick.CopyTo(best, 0);
            }
        }
        _claims.Clear();
        for (var i = 0; i < lit.Count; ++i)
            _claims[lit[i].InstanceID] = invisibles[best[i]];
    }

    private Actor AssignedBoss(int slot, Actor actor, List<Actor> invisibles)
        => _claims.GetValueOrDefault(actor.InstanceID) ?? invisibles.MinBy(b => (b.Position - actor.Position).LengthSq())!;
}

class D312BoogymanStates : StateMachineBuilder
{
    public D312BoogymanStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<RipplesOfGloom>()
            .ActivateOnEnter<Batter>()
            .ActivateOnEnter<EntranceCone>()
            .ActivateOnEnter<Entrance>()
            .ActivateOnEnter<SpontaneousCombustion>()
            .ActivateOnEnter<Martyr>()
            .ActivateOnEnter<Sacrifices>()
            .ActivateOnEnter<Irradiance>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 29, NameID = 3274)]
public class D312Boogyman(ModuleInit init) : BossModule(init, new(200, -151), new ArenaBoundsSquare(20))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.Doppelganger), ArenaColor.Enemy);
    }
}
