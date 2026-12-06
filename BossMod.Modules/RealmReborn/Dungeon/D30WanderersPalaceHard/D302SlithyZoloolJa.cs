namespace BossMod.RealmReborn.Dungeon.D30WanderersPalaceHard.D302SlithyZoloolJa;

public enum OID : uint
{
    Boss = 0xDCC, // R1.800, x1
    Totem = 0x1B2, // R0.500, 4-7 per Sacred Standard, each grips the first player within ~4y once
}

public enum AID : uint
{
    Fire = 3497, // Boss->player, 1.0s cast, single-target, random player
    Firespit = 3217, // Boss->player, 2.0s cast, single-target, tankbuster
    Groundburst = 3218, // Boss->player, no cast, range 3 circle
    Toad = 3219, // Boss->self, 2.5s cast, Toad on a player
    SacredStandard = 3220, // Boss->self, 3.0s cast, single-target, plants the totems 1.4s later
    StandardRetrieval = 3221, // Boss->self, 3.0s cast, single-target, takes back unclaimed totems (and their buffs)
    GripOfFury = 3222, // Totem->player, no cast, Damage Up (61)
    GripOfFire = 3223, // Totem->player, no cast, Fire Resistance Down (670), stacks
    GripOfFens = 3224, // Totem->player, no cast, Toad (439)
    GripOfFerrum = 3225, // Totem->player, no cast, Heavy (14)
}

public enum SID : uint
{
    DamageUp = 61, // from Grip of Fury
}

class Firespit(BossModule module) : Components.SingleTargetCast(module, AID.Firespit);
class Toad(BossModule module) : Components.CastHint(module, AID.Toad, "Toad on someone");
class StandardRetrieval(BossModule module) : Components.CastHint(module, AID.StandardRetrieval, "Unclaimed totems go back to the boss");

class Totems(BossModule module) : Components.GenericAOEs(module)
{
    private const float Radius = 4.5f;
    private static readonly AOEShapeCircle _shape = new(Radius);
    private readonly List<Actor> _totems = [];
    private readonly Dictionary<Actor, uint> _colour = [];
    private readonly Dictionary<uint, AID> _effect = [];
    private DateTime _planted;

    private uint Colour(Actor totem)
    {
        if (!_colour.TryGetValue(totem, out var oid))
        {
            oid = WorldState.Actors.FirstOrDefault(a => a.OID is >= 0x1E9640 and <= 0x1E9643 && a.Position.InCircle(totem.Position, 0.5f))?.OID ?? 0;
            if (oid != 0)
                _colour[totem] = oid;
        }
        return oid;
    }

    private bool IsFury(Actor totem)
    {
        var c = Colour(totem);
        return c != 0 && (_effect.TryGetValue(c, out var e) ? e == AID.GripOfFury : _effect.Count == 3 && !_effect.ContainsValue(AID.GripOfFury));
    }
    private IEnumerable<Actor> Live => _totems.Where(t => !t.IsDestroyed);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Live.Where(t => !IsFury(t)).Select(t => new AOEInstance(_shape, t.Position));

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (actor.Role == Role.Tank && Live.Any(t => IsFury(t) && t.Position.InCircle(Module.PrimaryActor.Position, Radius + 2)))
            hints.Add("Keep the boss off the Damage Up totem");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        var taker = actor.Role is Role.Melee or Role.Ranged || !Raid.WithoutSlot().Any(p => p.Role is Role.Melee or Role.Ranged);
        if (!taker || actor.FindStatus(SID.DamageUp) != null)
            return;
        foreach (var t in Live.Where(IsFury))
            hints.GoalZones.Add(AIHints.GoalProximity(t.Position, 30, 5));
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Live.Any(IsFury))
            hints.Add("Green ring totem: Damage Up, free to take");
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var t in Live.Where(IsFury))
            Arena.AddCircle(t.Position, Radius, ArenaColor.Safe);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.SacredStandard)
            _planted = WorldState.CurrentTime;
        else if ((AID)spell.Action.ID is AID.GripOfFury or AID.GripOfFire or AID.GripOfFens or AID.GripOfFerrum)
        {
            if (Colour(caster) is var c && c != 0)
                _effect[c] = (AID)spell.Action.ID;
            _totems.Remove(caster);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.Totem && _planted != default && _planted.AddSeconds(3) >= WorldState.CurrentTime)
            _totems.Add(actor);
    }

    public override void OnActorDestroyed(Actor actor)
    {
        _totems.Remove(actor);
        _colour.Remove(actor);
    }
}

class D302SlithyZoloolJaStates : StateMachineBuilder
{
    public D302SlithyZoloolJaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Firespit>()
            .ActivateOnEnter<Toad>()
            .ActivateOnEnter<StandardRetrieval>()
            .ActivateOnEnter<Totems>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 30, NameID = 3093)]
public class D302SlithyZoloolJa(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(43.1f, -231.8f);
    private static readonly ArenaBoundsCustom ArenaShape = new(27, new([new RelPolygonWithHoles([new(-6.3f, 20.55f), new(-14.9f, 20.55f), new(-14.63f, 17.87f), new(-15.27f, 17.61f), new(-16.37f, 18.44f), new(-19.08f, 16.07f), new(-17.85f, 14.84f), new(-17.85f, 14.24f), new(-19.85f, 13.99f), new(-19.85f, 8.62f), new(-18.03f, 8.36f), new(-17.9f, 7.43f), new(-19.85f, 6.94f), new(-19.85f, 0.55f), new(-18.12f, 0.55f), new(-17.81f, 0.1f), new(-16.68f, -5.59f), new(-19.41f, -6.34f), new(-18.89f, -9.66f), new(-19.85f, -10.14f), new(-19.85f, -14.39f), new(-17.85f, -14.64f), new(-17.85f, -14.99f), new(-19.06f, -16.2f), new(-16.49f, -18.77f), new(-14.41f, -18.07f), new(-14.23f, -18.65f), new(-12.5f, -18.89f), new(-12.24f, -19.95f), new(-8.96f, -19.95f), new(-8.46f, -17.95f), new(-7.74f, -17.95f), new(-7.24f, -19.95f), new(-3.74f, -19.95f), new(-3.49f, -19.2f), new(-2.48f, -19.2f), new(-2.1f, -20.49f), new(1.9f, -20.49f), new(2.28f, -19.2f), new(3.26f, -19.2f), new(3.51f, -20.2f), new(7.09f, -20.2f), new(7.35f, -18.13f), new(8.25f, -18f), new(8.75f, -20.22f), new(14.09f, -19.93f), new(14.34f, -17.95f), new(14.73f, -17.95f), new(16.65f, -19.49f), new(16.65f, -17.9f), new(17.6f, -16.95f), new(19.19f, -16.95f), new(17.65f, -15.02f), new(17.65f, -14.65f), new(19.9f, -14.4f), new(19.9f, -9.01f), new(17.83f, -8.74f), new(17.7f, -7.84f), new(19.9f, -7.35f), new(19.9f, -1.01f), new(17.82f, -0.74f), new(17.72f, 0.33f), new(19.9f, 0.61f), new(19.9f, 6.95f), new(17.7f, 7.44f), new(17.83f, 8.34f), new(19.9f, 8.61f), new(19.9f, 14f), new(17.65f, 14.25f), new(17.65f, 14.62f), new(19.19f, 16.55f), new(17.63f, 16.55f), new(16.04f, 18.4f), new(14.49f, 17.74f), new(14.16f, 19.05f), new(14.54f, 20.55f), new(6.1f, 20.55f)])]));
}
