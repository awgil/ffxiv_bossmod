namespace BossMod.RealmReborn.Trial.T10BigKeep.T101GilgameshAndEnkidu;

public enum OID : uint
{
    Boss = 0xE26, // R1.500, x1, Enkidu; the phase ends when he dies
    Gilgamesh = 0xE24, // R2.000, x1
    EnkiduHelper = 0xE29, // R0.500, x3, Helper type
    WokenWind = 0xE27, // R1.000, spawn during fight, the Mini Tornadoes
}

public enum AID : uint
{
    AutoAttackGilgamesh = 871, // Gilgamesh->player, no cast, single-target
    AutoAttackEnkidu = 3354, // Boss->player, no cast, single-target
    Web = 3313, // Boss->self, 2.5s cast, single-target
    WebTarget = 3314, // EnkiduHelper->player, 3.0s cast, single-target, Heavy and Slow
    AeroII = 3315, // Boss->self, no cast, single-target
    AeroIITarget = 3316, // EnkiduHelper->players, 1.0s cast, range 4 circle
    WokenWind = 3317, // Boss->self, no cast, single-target, summons a tornado
    Buffet = 3318, // WokenWind->self, no cast, range 4+R circle, knocks up whoever walks in
    Turbulence = 3319, // WokenWind->self, no cast, range 60 circle
    Missile = 3320, // Boss->players, 3.0s cast, range 6 circle
    EerieSoundwave = 3321, // Boss->self, 3.0s cast, range 40+R 30-degree cone
    WhiteWind = 3322, // Boss->Gilgamesh, 2.0s cast, single-target, heals him
    Cockcrow = 3323, // Gilgamesh->self, no cast, turns players into chickens
    Declaration = 3324, // Gilgamesh->self, no cast, range 40+R circle
    TinySong = 3353, // Gilgamesh->self, no cast, Minimum on two pairs of players, tethered together
    WhirlwindSlash = 3381, // Gilgamesh->self, 3.0s cast, range 6+R circle
    BitterEnd = 3382, // Gilgamesh->self, no cast, range 8+R cone, on the tank (others hit up to 36 degrees off)
    Pradamante = 3383, // Gilgamesh->location, 2.5s cast, range 6 circle
    BitterEndCast = 3476, // Gilgamesh->self, 3.0s cast, range 8+R 90-degree cone
    GigaJump = 3477, // Gilgamesh->players, no cast, range 8 circle, ~2.5s after Tiny Song both times (same Machinist, 15-21y out)
}

public enum SID : uint
{
    Minimum = 438, // Gilgamesh->player, extra=0xA
    Chicken = 644, // Gilgamesh->player, extra=0x11
    Heavy = 14,
    Slow = 9,
}

public enum TetherID : uint
{
    Minimum = 1, // player->player
}

class WhirlwindSlash(BossModule module) : Components.StandardAOEs(module, AID.WhirlwindSlash, 8);
class Pradamante(BossModule module) : Components.StandardAOEs(module, AID.Pradamante, 6);
class BitterEndCast(BossModule module) : Components.StandardAOEs(module, AID.BitterEndCast, new AOEShapeCone(10, 45.Degrees()));
class BitterEnd(BossModule module) : Components.Cleave(module, AID.BitterEnd, new AOEShapeCone(10, 45.Degrees()), (uint)OID.Gilgamesh);
class EerieSoundwave(BossModule module) : Components.StandardAOEs(module, AID.EerieSoundwave, new AOEShapeCone(41.5f, 15.Degrees()));
class Missile(BossModule module) : Components.SpreadFromCastTargets(module, AID.Missile, 6);
class AeroII(BossModule module) : Components.SpreadFromCastTargets(module, AID.AeroIITarget, 4);

class WokenWind(BossModule module) : BossComponent(module)
{
    private const float Radius = 5;
    private IEnumerable<Actor> Winds => Module.Enemies(OID.WokenWind).Where(w => !w.IsDead);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus(SID.Chicken) != null && Winds.Any())
            hints.Add("Chicken: run through the tornadoes!", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.FindStatus(SID.Chicken) != null)
        {
            if (Winds.MinBy(w => (w.Position - actor.Position).LengthSq()) is var w && w != null)
                hints.GoalZones.Add(AIHints.GoalSingleTarget(w.Position, 1, 2));
        }
        else
        {
            foreach (var w in Winds)
                hints.AddForbiddenZone(ShapeDistance.Circle(w.Position, Radius));
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        var chicken = pc.FindStatus(SID.Chicken) != null;
        foreach (var w in Winds)
            Arena.ZoneCircle(w.Position, Radius, chicken ? ArenaColor.SafeFromAOE : ArenaColor.AOE);
    }
}

class Minimum(BossModule module) : BossComponent(module)
{
    private readonly Dictionary<ulong, ulong> _partners = [];

    private Actor? Partner(Actor actor) => _partners.TryGetValue(actor.InstanceID, out var id) ? WorldState.Actors.Find(id) : null;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Partner(actor) != null)
            hints.Add("Go to your tethered partner!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Partner(actor) is var p && p != null)
            hints.GoalZones.Add(AIHints.GoalSingleTarget(p.Position, 1.5f, 5));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Partner(pc) is var p && p != null)
            Arena.AddLine(pc.Position, p.Position, ArenaColor.Safe);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Minimum && WorldState.Actors.Find(tether.Target) is var t && t != null && t.Type == ActorType.Player)
        {
            _partners[source.InstanceID] = t.InstanceID;
            _partners[t.InstanceID] = source.InstanceID;
        }
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Minimum && _partners.Remove(source.InstanceID, out var other))
            _partners.Remove(other);
    }
}

class T101GilgameshAndEnkiduStates : StateMachineBuilder
{
    public T101GilgameshAndEnkiduStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<WhirlwindSlash>()
            .ActivateOnEnter<Pradamante>()
            .ActivateOnEnter<BitterEndCast>()
            .ActivateOnEnter<BitterEnd>()
            .ActivateOnEnter<EerieSoundwave>()
            .ActivateOnEnter<Missile>()
            .ActivateOnEnter<AeroII>()
            .ActivateOnEnter<WokenWind>()
            .ActivateOnEnter<Minimum>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 85, NameID = 3304)]
public class T101GilgameshAndEnkidu(ModuleInit init) : BossModule(init, new(-129.6f, 0), new ArenaBoundsCircle(22))
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
            e.Priority = e.Actor.OID == (uint)OID.Boss ? 1 : 0;
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.Gilgamesh), ArenaColor.Enemy);
    }
}
