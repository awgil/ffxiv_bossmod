namespace BossMod.Heavensward.Raid.A4NManipulator;

public enum OID : uint
{
    Boss = 0xF3E, // R3.600, x1
    Helper = 0xF3F, // R0.500, x7, mixed types
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    Actor1e99f6 = 0x1E99F6, // R2.000, x1, EventObj type
    RightForeleg = 0x100B, // R2.500-2.700, x2, mixed types
    LeftForeleg = 0x100C, // R2.500-2.700, x2, mixed types
    RightHindleg = 0x100D, // R2.700, x1, Part type
    LeftHindleg = 0x100E, // R2.700, x1, Part type
    LaserBit = 0x134D, // R0.600, x1
    SteamGasket = 0xF41, // R1.000, x0 (spawn during fight)
    PanzerDoll = 0xF42, // R1.000, x0 (spawn during fight)
    SteamBit = 0xF40, // R0.600, x0 (spawn during fight)
    JagdDoll = 0xF43 // R0.800, x0 (spawn during fight)
}

public enum AID : uint
{
    AetherochemicalLaser = 3943, // LaserBit->player, no cast, single-target
    HydrothermalMissile = 3936, // Boss->players, no cast, range 3 circle
    Discoid = 3937, // Boss->self, 3.0s cast, single-target
    Explosion = 4922, // SteamGasket->self, no cast, range 4 circle
    PerpetualRay1 = 4920, // Boss->player, no cast, single-target
    EmergencyQuarantine = 3938, // Boss->self, 4.0s cast, single-target
    SeedOfTheSky = 5072, // Helper->location, 3.0s cast, range 5 circle
    AutoAttack = 5008, // PanzerDoll->player, no cast, single-target
    Panzerfaust = 4923, // PanzerDoll->player, no cast, single-target
    MortalRevolution = 4013, // Boss->self, 6.0s cast, range 50 ???
    MortalRevolutionQuarantine = 5096, // Helper->self, 6.0s cast, range 10 circle
    Carnage = 3939, // Boss->self, 5.0s cast, single-target
    LaserAbsorption = 3951, // SteamBit->Boss/SteamBit, no cast, single-target
    LaserDiffusion = 4921, // SteamBit->players, no cast, range 4 circle
    ForwardCannon = 3960, // JagdDoll->player, no cast, single-target
    Exhaust = 3949, // JagdDoll->self, no cast, range 8+R circle
    CarnageZero = 3934, // Boss->self, 3.0s cast, single-target
    JudgmentNisiA = 5053, // Boss->player, 3.0s cast, single-target
    JudgmentNisiB = 5054, // Helper->player, 3.5s cast, single-target
    PerpetualRay2 = 5047, // Boss->player, no cast, single-target
}

public enum SID : uint
{
    Heavy = 1141, // none->SteamGasket, extra=0x50
    StunResistance = 39, // none->LeftForeleg, extra=0x0
    Quarantine = 932, // none->player, extra=0x0
    LuminousAetheroplasm = 706, // JagdDoll->player, extra=0x1/0x2
    DecreeNisiA = 707, // Boss->player, extra=0x5/0x4/0x3/0x2/0x1
    DecreeNisiB = 708, // Helper->player, extra=0x5/0x4/0x3/0x2/0x1
}

public enum IconID : uint
{
    Discoid = 31, // player->self
    NisiA = 37, // player->self
    NisiB = 36, // player->self
}

public enum TetherID : uint
{
    Carnage = 17, // SteamBit->player
}

class MortalRevolution(BossModule module) : Components.RaidwideCast(module, AID.MortalRevolution);
class SeedOfTheSky(BossModule module) : Components.StandardAOEs(module, AID.SeedOfTheSky, 5f);
class MortalRevolutionQuarantine(BossModule module) : Components.StandardAOEs(module, AID.MortalRevolutionQuarantine, 10f);
class EmergencyQuarantine(BossModule module) : Components.CastHint(module, AID.EmergencyQuarantine, "Two players get quarantined");

class QuarantineRoom(BossModule module) : BossComponent(module)
{
    public override void Update()
    {
        var inside = Raid.Player() is { } pc && pc.Position.InCircle(A4NManipulator.QuarantineCenter, 10f);
        Arena.Center = inside ? A4NManipulator.QuarantineCenter : A4NManipulator.NormalCenter;
        Arena.Bounds = inside ? A4NManipulator.QuarantineBounds : A4NManipulator.NormalBounds;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Position.InCircle(A4NManipulator.QuarantineCenter, 10f) && Module.Enemies((uint)OID.PanzerDoll).Any(d => !d.IsDead))
            hints.Add("Kill the Panzer Doll to get back", false);
    }
}

class Carnage(BossModule module) : Components.BaitAwayTethers(module, new AOEShapeCircle(4f), (uint)TetherID.Carnage, centerAtTarget: true)
{
    private const float KeepOff = 5f;
    private const float LineHalfWidth = 0.6f;
    private readonly Dictionary<ulong, Actor> _first = [];
    private DateTime _activation;

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == TID && CurrentBaits.Count == 0)
            _activation = WorldState.FutureTime(5.3f);
        base.OnTethered(source, tether);
        foreach (ref var b in CurrentBaits.AsSpan())
        {
            b.Activation = _activation;
            if (!_first.TryGetValue(b.Source.InstanceID, out var first) || first.IsDeadOrDestroyed)
                _first[b.Source.InstanceID] = b.Target;
        }
    }

    private Actor First(Bait b) => _first.GetValueOrDefault(b.Source.InstanceID, b.Target);

    private List<(Bait line, Actor taker)> Assignments()
    {
        List<(Bait, Actor)> res = [];
        var free = Raid.WithoutSlot().Where(CanGrab).ToList();
        foreach (var g in ActiveBaits.GroupBy(b => b.Target))
        {
            var lines = g.ToList();
            while (lines.Count > 1 && free.Count > 0)
            {
                var (line, taker) = lines.SelectMany(l => free.Select(p => (l, p))).MinBy(x => (x.p.Position - InterceptPoint(x.l, x.p.Position)).LengthSq());
                lines.Remove(line);
                free.Remove(taker);
                res.Add((line, taker));
            }
        }
        return res;
    }

    private WPos? Goal(Actor actor)
    {
        if (!CanGrab(actor))
            return null;
        var mine = Assignments().FirstOrDefault(a => a.taker == actor);
        if (mine.taker != null)
            return InterceptPoint(mine.line, actor.Position);
        var spare = ActiveBaits.GroupBy(b => b.Target).Where(g => g.Count() > 1).SelectMany(g => g).Select(b => InterceptPoint(b, actor.Position)).ToList();
        return spare.Count > 0 ? spare.MinBy(p => (p - actor.Position).LengthSq()) : null;
    }

    private WPos InterceptPoint(Bait line, WPos from)
    {
        var bit = line.Source.Position;
        var dir = First(line).Position - bit;
        var len = dir.Length();
        if (len <= KeepOff)
            return bit;
        dir /= len;
        return bit + dir * Math.Clamp((from - bit).Dot(dir), 0, len - KeepOff);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        var mine = ActiveBaitsOn(actor).ToList();
        if (mine.Count > 1)
            hints.Add($"{mine.Count} tethers on you: hold still, let others step into the lines");
        else if (mine.Count == 1 && First(mine[0]) is var first && first != actor)
            hints.Add("Stay in the tether's line or it snaps back!", !actor.Position.InRect(mine[0].Source.Position, first.Position - mine[0].Source.Position, LineHalfWidth));
        else if (Assignments().Any(a => a.taker == actor))
            hints.Add("Take a tether: step into its line");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (ActiveBaits.Any(b => b.Target != actor && First(b) == actor))
        {
            hints.AddPredictedDamage(new BitMask().WithBit(slot), _activation, DamageType);
            return;
        }

        base.AddAIHints(slot, actor, assignment, hints);
        if (ActiveBaitsOn(actor).Any())
        {
            foreach (var b in ActiveBaitsOn(actor).Where(b => First(b) != actor))
                hints.AddForbiddenZone(ShapeDistance.InvertedRect(b.Source.Position, First(b).Position, LineHalfWidth), WorldState.CurrentTime);
            foreach (var b in ActiveBaitsNotOn(actor))
                hints.AddForbiddenZone(ShapeDistance.Rect(b.Source.Position, b.Target.Position, 1f));
        }
        else if (Goal(actor) is { } goal)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(goal, 1f, 10f));
        }
    }

    private bool CanGrab(Actor p) => p.InstanceID != Module.PrimaryActor.TargetID && !ActiveBaitsOn(p).Any() && p.FindStatus((uint)SID.Quarantine) == null
        && p.FindStatus((uint)SID.DecreeNisiA) == null && p.FindStatus((uint)SID.DecreeNisiB) == null;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        if (Assignments().Any(a => a.taker == pc) && Goal(pc) is { } goal)
            Arena.AddCircle(goal, 1f, ArenaColor.Safe, 2);
    }
}

class CarnageZero(BossModule module) : Components.CastHint(module, AID.CarnageZero, "Lasers on random players: spread")
{
    private DateTime _until;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);
        if (spell.Action.ID == (uint)AID.CarnageZero)
            _until = Module.CastFinishAt(spell, 3.5f);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (WorldState.CurrentTime > _until)
            return;
        foreach (var p in Raid.WithoutSlot().Exclude(actor))
            hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, 4f), _until);
    }
}

class SteamGasket(BossModule module) : BossComponent(module)
{
    private Actor? _target;
    private readonly int[] _taken = new int[PartyState.MaxPartySize];

    private IEnumerable<Actor> Gaskets => Module.Enemies((uint)OID.SteamGasket).Where(g => !g.IsDead);

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Discoid)
        {
            _target = actor;
            Array.Clear(_taken);
        }
    }

    private int _hit = 3700;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID != (uint)AID.Explosion)
            return;
        foreach (var t in spell.Targets)
        {
            if (Raid.FindSlot(t.ID) is var s && s >= 0)
            {
                ++_taken[s];
                var dmg = t.Effects.Where(e => e.Type == ActionEffectType.Damage).Sum(e => e.DamageHealValue);
                if (dmg > 0 && Raid[s]?.Role != Role.Tank)
                    _hit = dmg;
            }
        }
    }

    private bool CanTake(int slot, Actor a) => a.Role == Role.Tank
        || (a.HPMP.CurHP - _hit) >= a.HPMP.MaxHP / 2 && (a.Role == Role.Healer || _taken[slot] < 2);

    private List<(Actor gasket, Actor taker)> Assignments()
    {
        List<(Actor, Actor)> res = [];
        if (_target == null)
            return res;
        List<(int slot, Actor p)> free = [.. Raid.WithSlot().Where(ip => ip.Item2 != _target && ip.Item2.FindStatus((uint)SID.Quarantine) == null
            && CanTake(ip.Item1, ip.Item2))];
        foreach (var g in Gaskets.OrderBy(g => (g.Position - _target.Position).LengthSq()))
        {
            var best = free.MinBy(ip => (ip.p.Position - g.Position).LengthSq() - (ip.p.Role == Role.Tank ? 25 : 0));
            if (best.p == null)
                break;
            free.Remove(best);
            res.Add((g, best.p));
        }
        return res;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!Gaskets.Any())
            return;
        if (actor == _target)
            hints.Add("Orbs chasing you: let the party catch them", false);
        else if (Assignments().Any(a => a.taker == actor))
            hints.Add("Catch an orb: walk into it", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var mine = Assignments().FirstOrDefault(a => a.taker == actor).gasket;
        if (mine != null)
            hints.GoalZones.Add(AIHints.GoalSingleTarget(mine.Position, 1.5f, 10f));
        else if (actor != _target)
            foreach (var g in Gaskets)
                hints.AddForbiddenZone(ShapeDistance.Circle(g.Position, 4f));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var mine = Assignments().FirstOrDefault(a => a.taker == pc).gasket;
        foreach (var g in Gaskets)
            Arena.AddCircle(g.Position, 1.5f, g == mine ? ArenaColor.Safe : ArenaColor.Danger, g == mine ? 2 : 1);
    }
}

class JudgmentNisi(BossModule module) : BossComponent(module)
{
    private const float Radius = 5f;

    private static uint Nisi(Actor a) => a.FindStatus((uint)SID.DecreeNisiA) != null ? (uint)SID.DecreeNisiA : a.FindStatus((uint)SID.DecreeNisiB) != null ? (uint)SID.DecreeNisiB : 0;

    private IEnumerable<Actor> Danger(Actor actor)
    {
        var own = Nisi(actor);
        return Raid.WithoutSlot().Exclude(actor).Where(p => Nisi(p) is var n && n != own && (n | own) != 0);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Nisi(actor) != 0)
            hints.Add("Nisi on you: stay away from everyone", Danger(actor).Any(p => p.Position.InCircle(actor.Position, Radius)));
        else if (Danger(actor).Any(p => p.Position.InCircle(actor.Position, Radius)))
            hints.Add("Too close to a Nisi player!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var p in Danger(actor))
            hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, Radius));
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
        => Nisi(player) != 0 && Nisi(player) != Nisi(pc) ? PlayerPriority.Danger : PlayerPriority.Irrelevant;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var p in Danger(pc).Where(p => Nisi(p) != 0))
            Arena.AddCircle(p.Position, Radius, ArenaColor.Danger);
    }
}

class Targets(BossModule module) : BossComponent(module)
{
    private Actor? _leg;

    private IEnumerable<Actor> Legs => Module.Enemies((uint)OID.RightForeleg).Concat(Module.Enemies((uint)OID.LeftForeleg)).Where(l => l.IsTargetable && !l.IsDead);

    private static float Pct(Actor a) => a.HPMP.MaxHP > 0 ? (float)a.HPMP.CurHP / a.HPMP.MaxHP : 1;

    public override void Update()
    {
        if (_leg == null || !_leg.IsTargetable || _leg.IsDead)
        {
            var party = Raid.WithoutSlot();
            _leg = Legs.OrderByDescending(l => party.Count(p => p.TargetID == l.InstanceID)).ThenBy(l => l.HPMP.CurHP).FirstOrDefault();
        }
        else if (Legs.FirstOrDefault(l => l != _leg && Pct(l) <= Pct(_leg) - 0.03f) is { } lower)
        {
            _leg = lower;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var quarantined = actor.FindStatus((uint)SID.Quarantine) != null;
        foreach (var e in hints.PotentialTargets)
        {
            switch ((OID)e.Actor.OID)
            {
                case OID.JagdDoll:
                    e.Priority = 2;
                    break;
                case OID.PanzerDoll:
                    e.Priority = quarantined ? 2 : AIHints.Enemy.PriorityForbidden;
                    break;
                case OID.RightForeleg or OID.LeftForeleg:
                    if (_leg != null && e.Actor != _leg)
                        e.Priority = AIHints.Enemy.PriorityPointless;
                    else
                        e.Priority = 1;
                    break;
            }
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var aeth = actor.FindStatus((uint)SID.LuminousAetheroplasm);
        if (aeth != null && aeth.Value.Extra >= 2)
            hints.Add($"Aetheroplasm x{aeth.Value.Extra}: get away from the Jagd Dolls!");
    }
}

class Exhaust(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.FindStatus((uint)SID.LuminousAetheroplasm) is { } s && s.Extra >= 2)
            foreach (var d in Module.Enemies((uint)OID.JagdDoll).Where(d => !d.IsDead))
                hints.AddForbiddenZone(ShapeDistance.Circle(d.Position, 8.8f));
    }
}

class JudgmentNisiA(BossModule module) : Components.SingleTargetCast(module, AID.JudgmentNisiA, "Nisi incoming", AIHints.PredictedDamageType.None);

class A4NManipulatorStates : StateMachineBuilder
{
    public A4NManipulatorStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<JudgmentNisiA>()
            .ActivateOnEnter<JudgmentNisi>()
            .ActivateOnEnter<MortalRevolution>()
            .ActivateOnEnter<SeedOfTheSky>()
            .ActivateOnEnter<MortalRevolutionQuarantine>()
            .ActivateOnEnter<EmergencyQuarantine>()
            .ActivateOnEnter<QuarantineRoom>()
            .ActivateOnEnter<CarnageZero>()
            .ActivateOnEnter<Carnage>()
            .ActivateOnEnter<SteamGasket>()
            .ActivateOnEnter<Exhaust>()
            .ActivateOnEnter<Targets>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 115, NameID = 3772)]
public class A4NManipulator(ModuleInit init) : BossModule(init, NormalCenter, NormalBounds)
{
    public static readonly WPos NormalCenter;
    public static readonly ArenaBoundsCircle NormalBounds = new(24f);
    public static readonly WPos QuarantineCenter = new(102f, 16f);
    public static readonly ArenaBoundsCircle QuarantineBounds = new(7.5f);

    private static readonly uint[] _legs = [(uint)OID.RightForeleg, (uint)OID.LeftForeleg];

    protected override bool CheckPull() => base.CheckPull() || _legs.SelectMany(Enemies).Any(a => a.InCombat);

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy, true);
        Arena.Actors(_legs.SelectMany(Enemies), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.PanzerDoll), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.JagdDoll), ArenaColor.Enemy);
    }
}
