namespace BossMod.RealmReborn.Dungeon.D20LostCityOfAmdapor.D203Diabolos;

public enum OID : uint
{
    Boss = 0xA7C, // R1.500, x1
    GravityOrb = 0xA8B, // R1.500, left by Graviball, stays and pulses
    DiabolicGate = 0xB84, // R0.500, x2, untargetable
    DiabolicalGateA = 0x1E9470, // R0.500, EventObj type, the eight doors on a 22y ring round the centre
    DiabolicalGateB = 0x1E9471,
    DiabolicalGateC = 0x1E9472,
    DiabolicalGateD = 0x1E9473,
    DiabolicalGateE = 0x1E913E,
    DiabolicalGateF = 0x1E913F,
    DiabolicalGateG = 0x1E9140,
    DiabolicalGateH = 0x1E9141,
}

public enum AID : uint
{
    AutoAttack = 1882, // Boss->players, no cast, range 9+R cone, frontal at his target
    Camisado = 1883, // Boss->player, no cast, single-target, tankbuster with no tell
    Nightmare = 1884, // Boss->self, 3.7s cast, range 50 circle, sleep
    Graviball = 1890, // Boss->player, 1.7s cast, single-target, fires a Gravity Orb at the icon target
    CriticalGravity = 1891, // GravityOrb->self, no cast, range 8+R circle, every ~15s
    Noctoshield = 1892, // Boss->self, no cast, single-target
    RuinousOmen = 1893, // Boss->self, 14.7s cast, range 50, three stacks of Diabolic Curse unless Voidbound by the doors
    GateIn = 1888, // DiabolicGate->self, no cast, pulls the player at the second door into the void
    GateOut = 1889, // DiabolicGate->self, no cast, throws them out at the first door with one Diabolic Curse
    UltimateTerror = 1894, // Boss->self, 3.7s cast, donut
    NightTerror = 1895, // Boss->location, 2.7s cast, range 8 circle
}

public enum SID : uint
{
    DiabolicCurse = 424, // damage taken up, stacks
    Sleep = 423,
    Terror = 66, // the gate pulling you in
    Voidbound = 468, // in the void, Ruinous Omen misses
}

public enum IconID : uint
{
    Graviball = 1, // player, ~5s before the cast
}

class Nightmare(BossModule module) : Components.RaidwideCast(module, AID.Nightmare, "Raidwide + sleep");
class NightTerror(BossModule module) : Components.StandardAOEs(module, AID.NightTerror, 8);
class UltimateTerror(BossModule module) : Components.StandardAOEs(module, AID.UltimateTerror, new AOEShapeDonut(6, 20));
class Frontal(BossModule module) : Components.Cleave(module, AID.AutoAttack, new AOEShapeCone(10.5f, 45.Degrees()));

class GravityOrb(BossModule module) : Components.Voidzone(module, 9.5f, (uint)OID.GravityOrb);
class Graviball(BossModule module) : Components.GenericBaitAway(module, centerAtTarget: true)
{
    private static readonly AOEShapeCircle Shape = new(9.5f);

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Graviball)
            CurrentBaits.Add(new(Module.PrimaryActor, actor, Shape));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.Graviball && WorldState.Actors.Find(spell.TargetID) is { } t && !CurrentBaits.Any(b => b.Target == t))
            CurrentBaits.Add(new(Module.PrimaryActor, t, Shape));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Graviball)
            CurrentBaits.Clear();
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (CurrentBaits.Any(b => b.Target == actor))
            hints.Add("Graviball: take the orb away from the party and the doors");
        else
            base.AddHints(slot, actor, hints);
    }
}

class DiabolicGates(BossModule module) : Components.CastHint(module, AID.RuinousOmen, "Ruinous Omen: go through a matching door pair!")
{
    private static readonly uint[] _first = [0x1E9470, 0x1E9471, 0x1E9472, 0x1E9473];
    private static readonly uint[] _second = [0x1E913E, 0x1E913F, 0x1E9140, 0x1E9141];
    private Actor? _lit;
    private bool _opened;
    private bool _soon;

    private Actor? Door(uint oid) => WorldState.Actors.FirstOrDefault(a => a.OID == oid && a.IsTargetable);
    private Actor? Partner(Actor door)
    {
        var i = Array.IndexOf(_first, door.OID);
        if (i >= 0)
            return Door(_second[i]);
        i = Array.IndexOf(_second, door.OID);
        return i >= 0 ? Door(_first[i]) : null;
    }
    private IEnumerable<(Actor a, Actor b)> Pairs()
    {
        for (int i = 0; i < 4; ++i)
            if (Door(_first[i]) is { } a && Door(_second[i]) is { } b)
                yield return (a, b);
    }
    private bool InVoid(Actor p) => p.FindStatus(SID.Voidbound) != null || p.FindStatus(SID.Terror) != null;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Casters.Count > 0 && !InVoid(actor))
            hints.Add(_lit != null ? "Ruinous Omen: through the partner of the lit door, 5-10s before the cast ends!" : Hint);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!_soon && Casters.Count == 0 || InVoid(actor) || _opened)
            return;
        var left = Casters.Count > 0 ? (float)(Module.CastFinishAt(Casters[0].CastInfo) - WorldState.CurrentTime).TotalSeconds : 20;
        if (left < 4.6f)
            return;
        if (_lit != null && Partner(_lit) is { } partner)
        {
            if (left <= 8.5f)
                hints.InteractWithTarget = partner;
            else
                hints.GoalZones.Add(AIHints.GoalProximity(partner.Position, 2, 10));
        }
        else
        {
            var best = Pairs().Select(p => actor.DistanceToPoint(p.a.Position) < actor.DistanceToPoint(p.b.Position) ? (door: p.a, other: p.b) : (door: p.b, other: p.a))
                .MinBy(p => actor.DistanceToPoint(p.door.Position) + (p.door.Position - p.other.Position).Length());
            hints.InteractWithTarget = best.door;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var target = _lit != null ? Partner(_lit) : null;
        foreach (var (a, b) in Pairs())
        {
            var col = a == _lit || b == _lit ? ArenaColor.Safe : ArenaColor.Object;
            Arena.AddCircle(a.Position, 1.5f, col);
            Arena.AddCircle(b.Position, 1.5f, col);
            if (_soon || Casters.Count > 0)
                Arena.AddLine(a.Position, b.Position, col);
        }
        if (target != null)
            Arena.AddCircle(target.Position, 2.5f, ArenaColor.Safe);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);
        if (spell.Action == WatchedAction)
            _soon = false;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Noctoshield)
            _soon = true;
        else if (spell.Action.ID == (uint)AID.GateOut)
        {
            _lit = null;
            _opened = false;
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (!_first.Contains(actor.OID) && !_second.Contains(actor.OID))
            return;
        if (state == 0x00040008)
            _lit = actor;
        else if (state == 0x00100020)
            _opened = true;
    }

    public override void OnUntargetable(Actor actor)
    {
        if (actor == _lit)
            _lit = null;
    }
}

class D203DiabolosStates : StateMachineBuilder
{
    public D203DiabolosStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Nightmare>()
            .ActivateOnEnter<NightTerror>()
            .ActivateOnEnter<UltimateTerror>()
            .ActivateOnEnter<Frontal>()
            .ActivateOnEnter<GravityOrb>()
            .ActivateOnEnter<Graviball>()
            .ActivateOnEnter<DiabolicGates>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 22, NameID = 2564)]
public class D203Diabolos(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsCircle(23.5f));
