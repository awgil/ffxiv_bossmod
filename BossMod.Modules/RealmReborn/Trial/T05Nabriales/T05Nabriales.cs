namespace BossMod.RealmReborn.Trial.T05Nabriales;

public enum OID : uint
{
    Boss = 0xE41, // R1.000, x1
    Helper = 0x1B2, // R0.500, x12, Helper type
    DarkAetherIsten = 0xE43, // R1.000, spawn during fight, small orb, physical vulnerability
    DarkAetherSina = 0xE44, // R1.000, spawn during fight, big orb, leaves a shadow sprite
    DarkAetherSalas = 0xE45, // R1.000, spawn during fight, medium orb, magic vulnerability
    ShadowSprite = 0xE46, // R0.800, spawn during fight
    Extension = 0xE47, // R1.000, spawn during fight, pulls everyone into the meteor room
    AetherialTear = 0xE48, // R1.500, spawn during fight, kill it before the big meteor lands
    Comet = 0x1E98A7, // R0.500, EventObj type, comet landing spot, hits 12s after it appears
    BigMeteor = 0x1E98A6, // R0.500, EventObj type, center of the meteor room
}

public enum AID : uint
{
    DarkFire = 3431, // Boss->player, no cast, range 5 circle, autoattack
    Spark = 3432, // Boss->player, 3.0s cast, single-target, tankbuster
    SparkRepeat = 3433, // Boss->player, no cast, single-target, repeats from double or triple
    Double = 3443, // Boss->self, 2.0s cast, single-target, next spark hits twice
    Triple = 3444, // Boss->self, 2.0s cast, single-target, next spark hits three times
    IstenBurst = 3421, // DarkAetherIsten->self, no cast, range 5 circle
    SinaBurst = 3422, // DarkAetherSina->self, no cast, range 10 circle
    SalasBurst = 3423, // DarkAetherSalas->self, no cast, range 8 circle
    DarkII = 3424, // ShadowSprite->self, 2.5s cast, range 50 60-degree cone
    DarkIV = 3420, // Boss->self, no cast, range 50 circle, raidwide after the orb phase
    EndOfDays = 3434, // Boss->self, 2.5s cast, range 50 width 8 rect
    QuakeIII = 3437, // Boss->self, 3.5s cast, range 55 circle, raidwide
    Blight = 3426, // Boss->self, no cast, range 55 circle, raidwide, applies blight
    Extend = 3425, // Boss->self, no cast, single-target
    AetherialPull = 3427, // Extension->self, no cast, range 50 circle, pull into the meteor room
    Comet = 3429, // Helper->self, no cast, range 50 circle, hits everyone, hard if nobody stands on the spot
    AetherialTide = 3502, // Helper->self, no cast, range 50 circle, end of the meteor room
}

public enum SID : uint
{
    PhysicalVulnerabilityUp = 657, // DarkAetherIsten->player, extra=stacks
    MagicVulnerabilityUp = 658, // DarkAetherSalas->player, extra=stacks
    Blight = 659, // Boss->player, extra=0x0
    Double = 661, // Boss->Boss, extra=0x0
    Triple = 662, // Boss->Boss, extra=0x0
    DamageUp = 566, // none->Boss, extra=stacks, one per orb that reaches him
}

class Spark(BossModule module) : Components.SingleTargetCast(module, AID.Spark, "Tankbuster, repeats after double or triple");
class DarkII(BossModule module) : Components.StandardAOEs(module, AID.DarkII, new AOEShapeCone(50, 30.Degrees()));
class EndOfDays(BossModule module) : Components.StandardAOEs(module, AID.EndOfDays, new AOEShapeRect(50, 4));
class QuakeIII(BossModule module) : Components.RaidwideCast(module, AID.QuakeIII);
class ShadowSprite(BossModule module) : Components.Adds(module, (uint)OID.ShadowSprite, 1);
class AetherialTear(BossModule module) : Components.Adds(module, (uint)OID.AetherialTear, 2);

class DarkAether(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _isten = module.Enemies(OID.DarkAetherIsten);
    private readonly IReadOnlyList<Actor> _sina = module.Enemies(OID.DarkAetherSina);
    private readonly IReadOnlyList<Actor> _salas = module.Enemies(OID.DarkAetherSalas);

    private IEnumerable<(Actor orb, float radius, SID vuln)> Orbs()
    {
        foreach (var o in _isten.Where(o => !o.IsDead))
            yield return (o, 5, SID.PhysicalVulnerabilityUp);
        foreach (var o in _salas.Where(o => !o.IsDead))
            yield return (o, 8, SID.MagicVulnerabilityUp);
        foreach (var o in _sina.Where(o => !o.IsDead))
            yield return (o, 10, default);
    }

    private static bool Avoid(Actor actor, SID vuln) => vuln != default && actor.FindStatus(vuln) != null;

    private Actor? Catch(Actor actor)
    {
        var candidates = Orbs().Where(o => !Avoid(actor, o.vuln)).Where(o => !Raid.WithoutSlot().Any(p => p != actor && !p.IsDead && !Avoid(p, o.vuln)
            && (p.Position - o.orb.Position).LengthSq() < (actor.Position - o.orb.Position).LengthSq()));
        return candidates.OrderBy(o => o.vuln == default ? 0 : 1).ThenBy(o => (actor.Position - o.orb.Position).LengthSq()).Select(o => o.orb).FirstOrDefault();
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Orbs().Any(o => Avoid(actor, o.vuln) && actor.Position.InCircle(o.orb.Position, o.radius)))
            hints.Add("Stay away from orbs of the type you are vulnerable to!");
        else if (Catch(actor) != null)
            hints.Add("Catch the highlighted orb", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var (orb, radius, vuln) in Orbs())
            if (Avoid(actor, vuln))
                hints.AddForbiddenZone(ShapeDistance.Circle(orb.Position, radius));
        if (Catch(actor) is var target && target != null)
            hints.GoalZones.Add(AIHints.GoalProximity(target.Position, 40, 100));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var target = Catch(pc);
        foreach (var (orb, radius, vuln) in Orbs())
        {
            var avoid = Avoid(pc, vuln);
            Arena.Actor(orb, avoid ? ArenaColor.Enemy : ArenaColor.Object, true);
            if (avoid)
                Arena.AddCircle(orb.Position, radius, ArenaColor.Danger);
            else if (orb == target)
                Arena.AddCircle(orb.Position, 1.5f, ArenaColor.Safe);
        }
    }
}

class Comet(BossModule module) : Components.GenericTowers(module, AID.Comet)
{
    private BitMask _forbidden;

    private static bool Forbidden(Actor p) => p.Role != Role.Tank && (p.Role == Role.Healer || p.FindStatus(SID.Blight) != null);

    public override void Update()
    {
        _forbidden = Raid.WithSlot().Where(p => Forbidden(p.Item2)).Mask();
        for (var i = 0; i < Towers.Count; ++i)
            Towers[i] = Towers[i] with { ForbiddenSoakers = _forbidden };
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Role == Role.Tank || _forbidden[slot] || Towers.Any(t => t.IsInside(actor)))
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.Role == Role.Tank || _forbidden[slot])
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Comet)
            Towers.Add(new(actor.Position, 2, activation: WorldState.FutureTime(12)));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var t in Towers)
            DrawTower(Arena, t.Position, t.Radius, !t.ForbiddenSoakers[pcSlot] && (t.IsInside(pc) || t.NumInside(Module) < t.MinSoakers));
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.Comet)
            Towers.RemoveAll(t => t.Position.InCircle(actor.Position, 1));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Comet)
        {
            ++NumCasts;
            Towers.RemoveAll(t => t.Position.InCircle(caster.Position, 1));
        }
        else if ((AID)spell.Action.ID == AID.AetherialTide)
            Towers.Clear();
    }
}

class Vortex(BossModule module) : BossComponent(module)
{
    private const float HoldOutRadius = 16;

    private static bool InMainRoom(Actor actor) => actor.Position.X < 110;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!InMainRoom(actor) || !Module.Enemies(OID.Extension).Any(e => !e.IsDead) && actor.FindStatus(SID.Blight) == null)
            return;
        if (actor.FindStatus(SID.Blight) != null)
            hints.Add("Stay away from the vortex until blight falls off!", actor.Position.InCircle(Arena.Center, HoldOutRadius));
        else
            hints.Add("Walk into the vortex", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!InMainRoom(actor))
            return;
        if (actor.FindStatus(SID.Blight) != null)
            hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, HoldOutRadius));
        else if (Module.Enemies(OID.Extension).Any(e => !e.IsDead))
            hints.GoalZones.Add(AIHints.GoalProximity(Arena.Center, 40, 100));
    }
}

class MeteorRoom(BossModule module) : BossComponent(module)
{
    private static readonly WPos _mainCenter = new(0, 0);
    private static readonly WPos _meteorCenter = new(220, 0);

    public override void Update()
    {
        var center = Raid.Player()?.Position.X > 110 ? _meteorCenter : _mainCenter;
        if (Arena.Center != center)
            Arena.Center = center;
    }
}

class T05NabrialesStates : StateMachineBuilder
{
    public T05NabrialesStates(BossModule module) : base(module)
    {
        SimplePhase(0, id => SimpleState(id, 10000, "Enrage"), "Fight")
            .ActivateOnEnter<Spark>()
            .ActivateOnEnter<DarkII>()
            .ActivateOnEnter<EndOfDays>()
            .ActivateOnEnter<QuakeIII>()
            .ActivateOnEnter<ShadowSprite>()
            .ActivateOnEnter<AetherialTear>()
            .ActivateOnEnter<DarkAether>()
            .ActivateOnEnter<Comet>()
            .ActivateOnEnter<Vortex>()
            .ActivateOnEnter<MeteorRoom>()
            .Raw.Update = () => Module.PrimaryActor.IsDead;
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 84, NameID = 3287)]
public class T05Nabriales(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsCircle(27));
