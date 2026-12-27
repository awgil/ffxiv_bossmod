namespace BossMod.Heavensward.Dungeon.D07Neverreap.D072CanuVanu;

public enum OID : uint
{
    Boss = 0xF82, // R1.600, x1
    Helper = 0x19A, // R0.500, x38
    CanuVanusTotem = 0xEC8, // R1.000, x2
    CloudAltar = 0x1E988E, // R2.000, x3, EventObj type
    VanuTotem = 0x1E997D, // R0.500, x2, EventObj type
    VanuTotem1 = 0x1E997E, // R0.500, x3, EventObj type
    VanuTotem2 = 0x1E997F, // R0.500, x2, EventObj type
    VanuTotem3 = 0x1E9980, // R0.500, x1, EventObj type
    VanuTotem4 = 0x1E9981, // R0.500, x1, EventObj type
    VanuTotem5 = 0x1E9982, // R0.500, x2, EventObj type
    VanuTotem6 = 0x1E9983, // R0.500, x1, EventObj type
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    SacredTotem = 4108, // Boss->self, 5.0s cast, single-target
    SacredTotem1 = 4109, // Helper->location, no cast, range 1 circle
    TotemChant = 4110, // Boss->location, 12.0s cast, range 12 circle
    VanuStripe = 4111, // Boss->self, 2.0s cast, range 9+R 90-degree cone
    Morrowcloud = 4112, // Boss->player, 2.0s cast, single-target
}

public enum SID : uint
{
    Carrying = 404, // player, holding a totem
}

public enum IconID : uint
{
    Icon23 = 23, // player
}

class VanuStripe(BossModule module) : Components.StandardAOEs(module, AID.VanuStripe, new AOEShapeCone(10.6f, 45.Degrees()));
class Morrowcloud(BossModule module) : Components.SingleTargetCast(module, AID.Morrowcloud);
class CanuVanusTotem(BossModule module) : Components.Adds(module, (uint)OID.CanuVanusTotem, 1);

class TotemChant(BossModule module) : BossComponent(module)
{
    private const float Radius = 12;
    private WPos _center;
    private DateTime _end;

    private static bool IsTotem(Actor a) => (OID)a.OID is >= OID.VanuTotem and <= OID.VanuTotem6;
    private IEnumerable<Actor> Lying => WorldState.Actors.Where(a => IsTotem(a) && a.IsTargetable);
    private bool Active => _end != default;
    private float Left => (float)(_end - WorldState.CurrentTime).TotalSeconds;
    private bool Inside(WPos p) => Active && p.InCircle(_center, Radius + 1.5f);
    private bool Caught(Actor totem) => Active && totem.Position.InCircle(_center, Radius + 0.5f);
    private static bool Carrying(Actor p) => p.FindStatus(SID.Carrying) != null;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.TotemChant)
        {
            _center = spell.LocXZ;
            _end = Module.CastFinishAt(spell);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.TotemChant)
            _end = default;
    }

    private static bool PickingUp(Actor player, Actor totem) => player.CastInfo?.TargetID == totem.InstanceID;

    private Actor? MyTotem(Actor actor)
    {
        if (Carrying(actor))
            return null;
        var todo = Lying.Where(Caught).ToList();
        if (todo.FirstOrDefault(t => PickingUp(actor, t)) is Actor mine)
            return mine;
        var busy = Raid.WithoutSlot().Where(p => p != actor && todo.Any(t => PickingUp(p, t))).ToList();
        todo.RemoveAll(t => busy.Any(p => PickingUp(p, t)));
        if (Left < 5)
            return todo.MinBy(t => (t.Position - actor.Position).LengthSq());
        var free = Raid.WithoutSlot().Where(p => !Carrying(p) && !busy.Contains(p)).ToList();
        foreach (var (t, p) in todo.SelectMany(t => free.Select(p => (t, p))).OrderBy(e => (e.t.Position - e.p.Position).LengthSq()).ToList())
        {
            if (!todo.Contains(t) || !free.Contains(p))
                continue;
            if (p == actor)
                return t;
            todo.Remove(t);
            free.Remove(p);
        }
        return null;
    }

    private WPos DropSpot(Actor actor)
    {
        var dist = Radius + 3;
        return Enumerable.Range(0, 36).Select(i => _center + (i * 10f).Degrees().ToDirection() * dist)
            .Where(p => p.InCircle(Arena.Center, Arena.Bounds.Radius - 2))
            .DefaultIfEmpty(Arena.ClampToBounds(_center + (actor.Position - _center).Normalized() * dist))
            .MinBy(p => (p - actor.Position).LengthSq());
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!Active)
            return;
        if (Carrying(actor))
            hints.Add(Inside(actor.Position) ? "Carry the totem out of the circle!" : "Set Down the totem here!", Inside(actor.Position));
        else if (MyTotem(actor) != null)
            hints.Add("Pick up the totem in the circle!", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Carrying(actor))
        {
            if (!Inside(actor.Position))
                hints.ActionsToExecute.Push(ActionDefinitions.IDGeneralSetDown, actor, ActionQueue.Priority.High);
            else
                hints.GoalZones.Add(AIHints.GoalSingleTarget(DropSpot(actor), 1.5f, 10));
            return;
        }
        if (MyTotem(actor) is Actor totem)
            hints.InteractWithTarget = totem;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!Active)
            return;
        Arena.AddCircle(_center, Radius, ArenaColor.Danger);
        foreach (var t in Lying)
            Arena.AddCircle(t.Position, 1, Caught(t) ? ArenaColor.Danger : ArenaColor.Object);
        if (Carrying(pc) && Inside(pc.Position))
            Arena.AddCircle(DropSpot(pc), 1.5f, ArenaColor.Safe);
    }
}

class SacredTotem1Spread(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Icon23, AID.SacredTotem1, 1, 5.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == SpreadAction)
            Spreads.Clear();
    }
}

class D072CanuVanuStates : StateMachineBuilder
{
    public D072CanuVanuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SacredTotem1Spread>()
            .ActivateOnEnter<TotemChant>()
            .ActivateOnEnter<VanuStripe>()
            .ActivateOnEnter<Morrowcloud>()
            .ActivateOnEnter<CanuVanusTotem>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 33, NameID = 3734)]
public class D072CanuVanu(ModuleInit init) : BossModule(init, new(170.8f, -9.8f), new ArenaBoundsCircle(19.5f));
