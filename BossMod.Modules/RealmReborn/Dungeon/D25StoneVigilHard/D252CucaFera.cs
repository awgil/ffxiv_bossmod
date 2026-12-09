namespace BossMod.RealmReborn.Dungeon.D25StoneVigilHard.D252CucaFera;

public enum OID : uint
{
    Boss = 0xBB8, // R6.250, x1
    Paleoaevis = 0xBB9, // R1.760, x4
    Sordes = 0xBBA, // R1.000, x15
    HouseDurendaireKnight = 0xBBB, // R0.500, x2
    HouseDurendaireKnight1 = 0xBBC, // R0.500, x2
    HouseDurendaireKnight2 = 0xBBD, // R0.500, x2
    HouseDurendaireKnight3 = 0xBBE, // R0.500, x2
    Bertha = 0xC1B, // R0.500, x16, the guns that fire
    Seat = 0xBB4, // R0.500, x4, 'Bertha' in each corner; targeting it mans that cannon
    Helper = 0xD25, // R0.500, x20
}

public enum AID : uint
{
    FastBlade = 717, // HouseDurendaireKnight/HouseDurendaireKnight1->Boss, no cast, single-target
    TrueThrust = 722, // HouseDurendaireKnight2/HouseDurendaireKnight3->Boss, no cast, single-target
    AutoAttack = 870, // Paleoaevis/HouseDurendaireKnight/HouseDurendaireKnight1->player/Boss, no cast, single-target
    AutoAttack1 = 871, // HouseDurendaireKnight2/HouseDurendaireKnight3->Boss, no cast, single-target
    AutoAttack2 = 872, // Boss/Sordes->HouseDurendaireKnight/HouseDurendaireKnight1/HouseDurendaireKnight2/HouseDurendaireKnight3, no cast, single-target
    HardStomp = 2299, // Boss->self, 5.0s cast, range 40+R circle
    Diamondback = 2300, // Boss->self, 2.5s cast, single-target
    Whipstream = 2302, // Helper->location, no cast, range 8 circle
    RollEnd = 2303, // Boss->self, no cast, single-target
    CannonballRicochet = 2304, // Helper->location, no cast, range 5 circle
    ElectricVelitation = 2305, // Paleoaevis->location, 3.0s cast, range 5 circle
    TailChase = 2306, // Sordes->self, 2.5s cast, range 3+R circle
    IronKiss = 2307, // Bertha->location, no cast, range 5 circle
    SpindlyFinger = 2308, // Bertha->location, no cast, range 5 circle
    CannonballRicochet1 = 2309, // Bertha->Boss, no cast, single-target
    FallingSky = 2336, // Boss->self, no cast, range 50+R circle
}

public enum SID : uint
{
    Stun = 149, // Bertha->Boss, Spindly Finger
    InvincibilityRoll = 325, // Boss, while she rolls
    Vertigo = 506, // Boss, 6s after a roll
    InvincibilityDiamondback = 529, // Boss, 6s after Diamondback
}

class HardStomp(BossModule module) : Components.RaidwideCast(module, AID.HardStomp, "Raidwide, stun it with Spindly Finger!");
class ElectricVelitation(BossModule module) : Components.StandardAOEs(module, AID.ElectricVelitation, 5);
class TailChase(BossModule module) : Components.StandardAOEs(module, AID.TailChase, 4);

class Whipstream(BossModule module) : Components.GenericAOEs(module, AID.Whipstream)
{
    private static readonly AOEShapeRect Path = new(34, 8, 8);
    private AOEInstance? _aoe;
    public bool Rolling { get; private set; }

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_aoe);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Whipstream:
                Rolling = true;
                var dir = spell.TargetXZ - Arena.Center;
                if (_aoe is { } aoe)
                    _aoe = aoe with { Activation = WorldState.FutureTime(1.4f) };
                else if (dir.LengthSq() > 0.25f)
                    _aoe = new(Path, Arena.Center, Angle.FromDirection(dir), WorldState.FutureTime(1.4f));
                break;
            case AID.RollEnd:
                Rolling = false;
                _aoe = null;
                break;
        }
    }

    public override void Update()
    {
        if (_aoe is { } aoe && WorldState.CurrentTime > aoe.Activation.AddSeconds(3))
        {
            _aoe = null;
            Rolling = false;
        }
    }
}

class Knights(BossModule module) : BossComponent(module)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Raid.Player() is { } pc && Utils.IsUnsynced(WorldState, pc))
            return;
        var alive = Module.Enemies(OID.HouseDurendaireKnight).Concat(Module.Enemies(OID.HouseDurendaireKnight1)).Concat(Module.Enemies(OID.HouseDurendaireKnight2)).Concat(Module.Enemies(OID.HouseDurendaireKnight3)).Count(k => !k.IsDead);
        hints.Add(alive > 0 ? $"Knights alive: {alive}/4" : "Knights alive: 0/4, Enrage imminent!");
    }
}

class Adds(BossModule module) : Components.AddsMulti(module, [(uint)OID.Paleoaevis, (uint)OID.Sordes]);

class Cannons(BossModule module) : BossComponent(module)
{
    private const float SeatRange = 3.5f;
    private const float ShotRadius = 5;
    private const float MinShot = 15; // TODO: real minimum unknown (wiki: too close can't be hit); humans never fired under 14.5y
    private const float MaxShot = 32;
    private const float AddReach = 15;
    private const float AddMelee = 6;
    private const float SpindlyRecast = 30;
    private readonly Dictionary<ulong, DateTime> _lastSpindly = [];
    private readonly Dictionary<ulong, ulong> _aim = [];
    private DateTime _diamondbackEnd;
    private IEnumerable<Actor> Players => Raid.WithoutSlot(excludeNPCs: true);

    private static readonly ActionID IronKiss = ActionID.MakeSpell(Roleplay.AID.IronKiss);
    private static readonly ActionID SpindlyFinger = ActionID.MakeSpell(Roleplay.AID.SpindlyFinger);

    public bool Leaving { get; private set; }
    private bool Unsynced(Actor p) => Utils.IsUnsynced(WorldState, p);

    private Actor? SeatOf(Actor p) => WorldState.Actors.Find(p.TargetID) is { OID: (uint)OID.Seat } s && p.Position.InCircle(s.Position, SeatRange) ? s : null;
    public bool Manning(Actor p) => SeatOf(p) != null && (p != Raid.Player() || WorldState.Client.BallistaMode);

    public bool Reflecting()
    {
        var boss = Module.PrimaryActor;
        return Module.FindComponent<Whipstream>()?.Rolling == true || boss.CastInfo?.IsSpell(AID.Diamondback) == true
            || WorldState.CurrentTime < _diamondbackEnd.AddSeconds(2)
            || boss.FindStatus(SID.InvincibilityDiamondback) != null || boss.FindStatus(SID.InvincibilityRoll) != null;
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (caster == Module.PrimaryActor && spell.IsSpell(AID.Diamondback))
            _diamondbackEnd = WorldState.CurrentTime;
    }

    private bool InRoll(int slot, Actor actor, WPos pos) => Module.FindComponent<Whipstream>()?.ActiveAOEs(slot, actor).Any(a => a.Check(pos)) == true;
    private bool InVelitation(int slot, Actor actor) => Module.FindComponent<ElectricVelitation>()?.ActiveAOEs(slot, actor).Any(a => a.Check(actor.Position)) == true;

    private bool CoveredByOthers(Actor actor, Actor add) => Players.Any(p => p != actor && Manning(p) && (SeatOf(p)?.Position ?? p.Position) is var o && add.Position.InCircle(o, MaxShot) && !add.Position.InCircle(o, MinShot));

    private List<Actor> AddsOnMe(Actor actor) => [.. Module.Enemies(OID.Paleoaevis).Concat(Module.Enemies(OID.Sordes))
        .Where(a => !a.IsDead && a.IsTargetable && a.TargetID == actor.InstanceID && a.Position.InCircle(actor.Position, AddReach) && !CoveredByOthers(actor, a))];

    private bool SpindlyReady(Actor p) => !_lastSpindly.TryGetValue(p.InstanceID, out var t) || (WorldState.CurrentTime - t).TotalSeconds > SpindlyRecast;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (caster.OID == (uint)OID.Bertha && (AID)spell.Action.ID == AID.SpindlyFinger
            && Players.Where(p => p.Position.InCircle(caster.Position, 6)).MinBy(p => (p.Position - caster.Position).LengthSq()) is { } shooter)
            _lastSpindly[shooter.InstanceID] = WorldState.CurrentTime;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Manning(actor))
        {
            if (Reflecting())
                hints.Add("Hold fire: shots are reflected", false);
        }
        else if (!Unsynced(actor))
        {
            hints.Add("Man a cannon: target a Bertha", false);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        Leaving = false;
        var boss = Module.PrimaryActor;
        if (boss.IsDead)
            return;
        var onMe = AddsOnMe(actor);

        if (!Manning(actor))
        {
            if (Unsynced(actor))
            {
                var invincible = boss.FindStatus(SID.InvincibilityDiamondback) != null || boss.FindStatus(SID.InvincibilityRoll) != null;
                if (hints.FindEnemy(boss) is { } enemy)
                {
                    enemy.Priority = invincible ? AIHints.Enemy.PriorityInvincible : 1;
                    enemy.ShouldBeTargeted = true;
                }
                return;
            }
            if (onMe.Count > 0)
            {
                foreach (var a in onMe)
                    hints.SetPriority(a, 2);
                return;
            }
            var taken = Players.Where(p => p != actor).Select(SeatOf).Where(s => s != null).ToList();
            var seat = Module.Enemies(OID.Seat).Where(s => s.IsTargetable && !taken.Contains(s)).MinBy(s => (s.Position - actor.Position).LengthSq());
            if (seat == null || InRoll(slot, actor, seat.Position))
                return;
            hints.GoalZones.Add(AIHints.GoalSingleTarget(seat.Position, 2.5f, 100));
            if (actor.Position.InCircle(seat.Position, SeatRange))
            {
                hints.PotentialTargets.Add(new(seat, 0, false, "cannon seat") { ShouldBeTargeted = true });
                if (actor.TargetID == seat.InstanceID)
                    hints.InteractWithTarget = seat;
            }
            return;
        }

        var stunning = false;
        if (boss.CastInfo?.IsSpell(AID.HardStomp) == true && boss.FindStatus(SID.Stun) == null && SpindlyReady(actor))
        {
            var stunner = Players.Where(p => Manning(p) && SpindlyReady(p)).MinBy(p => _lastSpindly.GetValueOrDefault(p.InstanceID));
            if (stunner == actor || boss.CastInfo.ElapsedTime > 2)
            {
                hints.ActionsToExecute.Push(SpindlyFinger, boss, ActionQueue.Priority.High, targetPos: boss.PosRot.XYZ());
                stunning = true;
            }
        }

        if (!stunning && (InRoll(slot, actor, actor.Position) || InVelitation(slot, actor) || onMe.Any(a => a.Position.InCircle(actor.Position, AddMelee + a.HitboxRadius))))
        {
            Leaving = true;
            hints.WantClearTarget = true;
            return;
        }

        if (SeatOf(actor) is { } mine)
            hints.PotentialTargets.Add(new(mine, 0, false, "cannon seat") { ShouldBeTargeted = true });

        var reflecting = Reflecting();
        if (BestAddShot(actor, boss, reflecting) is { } add)
            hints.ActionsToExecute.Push(IronKiss, add, ActionQueue.Priority.Medium, targetPos: add.PosRot.XYZ());
        else if (!reflecting)
            hints.ActionsToExecute.Push(IronKiss, boss, ActionQueue.Priority.Medium, targetPos: boss.PosRot.XYZ());
    }

    private Actor? BestAddShot(Actor shooter, Actor boss, bool reflecting)
    {
        var from = SeatOf(shooter)?.Position ?? shooter.Position;
        var adds = Module.Enemies(OID.Paleoaevis).Concat(Module.Enemies(OID.Sordes)).Where(a => !a.IsDead && a.IsTargetable).ToList();
        Actor? best = null, kept = null;
        float bestScore = 0, keptScore = 0;
        _aim.TryGetValue(shooter.InstanceID, out var aimed);
        foreach (var a in adds)
        {
            if (!a.Position.InCircle(from, MaxShot) || a.Position.InCircle(from, MinShot))
                continue;
            var onBoss = a.Position.InCircle(boss.Position, ShotRadius + boss.HitboxRadius);
            if (onBoss && reflecting)
                continue;
            var threat = a.TargetID == shooter.InstanceID ? 10 : Players.Any(p => p.InstanceID == a.TargetID) ? 1 : 0;
            var score = adds.Count(o => o.Position.InCircle(a.Position, ShotRadius + o.HitboxRadius)) + threat + (onBoss ? 0.5f : 0) - a.HPRatio * 0.1f;
            if (a.InstanceID == aimed)
            {
                kept = a;
                keptScore = score;
            }
            if (score > bestScore)
            {
                bestScore = score;
                best = a;
            }
        }
        if (kept != null && keptScore > bestScore - 1)
            best = kept;
        if (best != null)
            _aim[shooter.InstanceID] = best.InstanceID;
        else
            _aim.Remove(shooter.InstanceID);
        return best;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var s in Module.Enemies(OID.Seat))
            Arena.Actor(s, Players.Any(p => SeatOf(p) == s) ? ArenaColor.Object : ArenaColor.Safe, true);
    }
}

class D252CucaFeraStates : StateMachineBuilder
{
    public D252CucaFeraStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<HardStomp>()
            .ActivateOnEnter<ElectricVelitation>()
            .ActivateOnEnter<TailChase>()
            .ActivateOnEnter<Whipstream>()
            .ActivateOnEnter<Knights>()
            .ActivateOnEnter<Adds>()
            .ActivateOnEnter<Cannons>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 25, NameID = 2775)]
public class D252CucaFera(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (FindComponent<Cannons>() is { } cannons && cannons.Manning(actor) && !cannons.Leaving)
        {
            hints.ForbiddenZones.Clear();
            hints.GoalZones.Clear();
        }
    }

    private static readonly WPos ArenaCenter = new(0.4f, -248.1f);
    private static readonly ArenaBoundsCustom ArenaShape = new(31, new([new RelPolygonWithHoles([new(17.03f, -21.94f), new(19.4f, -22.42f), new(20.92f, -21.81f), new(21.86f, -20.55f), new(21.61f, -17.36f), new(23.35f, -15.88f), new(23.35f, 16.08f), new(21.6f, 17.58f), new(21.6f, 21.37f), new(19.71f, 22.63f), new(17.04f, 22.14f), new(15.58f, 23.85f), new(-16.63f, 23.85f), new(-18.09f, 22.14f), new(-20.79f, 22.63f), new(-22.67f, 21.07f), new(-22.41f, 17.81f), new(-24.4f, 16.08f), new(-24.4f, -15.88f), new(-22.44f, -17.59f), new(-22.93f, -20.29f), new(-21.37f, -22.17f), new(-18.11f, -21.91f), new(-16.38f, -23.9f), new(15.33f, -23.9f)])]));
}
