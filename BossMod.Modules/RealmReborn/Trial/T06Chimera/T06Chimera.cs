namespace BossMod.RealmReborn.Trial.T06Chimera;

public enum OID : uint
{
    Boss = 0x6A3, // R3.700, x1
    CacophonyIce = 0x6A4, // R1.000, orb after a gelid charge, chases its icon target, explodes ~7s after spawning
    CacophonyThunder = 0x8AE, // R2.000, orb after a static charge, explodes ~6s after spawning
    IcePatch = 0x1E8D9C, // R0.500, EventObj type, left by ram's keeper ~1s after it lands, lasts ~63s
    StaticCloud = 0x1E8D9D, // R0.500, EventObj type, appears ~1.5s before each static charge
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    TheRamsBreath = 1102, // Boss->self, 2.0s cast, range 6+R 120-degree cone, heavy
    TheDragonsBreath = 1103, // Boss->self, 2.0s cast, range 6+R 120-degree cone, paralysis
    TheRamsVoice = 1104, // Boss->self, 3.0s cast, range 6+R circle, frostbite
    TheDragonsVoice = 1105, // Boss->self, 4.5s cast, range 7-30 donut, paralysis outside melee
    TheRamsKeeper = 1106, // Boss->location, 3.0s cast, range 6 circle, leaves an ice patch
    Cacophony = 1107, // Boss->self, no cast, single-target, summons the ice orb
    ChaoticChorus = 1108, // CacophonyIce/CacophonyThunder->self, no cast, range 6 circle
    TheScorpionsSting = 1282, // Boss->self, 2.0s cast, range 6+R 90-degree cone, behind him, poison
    StaticCharge = 1283, // Boss->self, no cast, single-target, next dragon's breath is instant
    GelidCharge = 1284, // Boss->self, no cast, single-target, next ram's breath is instant
    TheRamsVoiceCharged = 1285, // Boss->self, 2.5s cast, range 50+R circle, raidwide, frostbite
    TheRamsBreathInstant = 1336, // Boss->self, no cast, range 6+R 120-degree cone, 6-15s after a gelid charge
    TheDragonsBreathInstant = 1337, // Boss->self, no cast, range 6+R 120-degree cone, 10-13s after a static charge
    TheDragonsVoiceCharged = 1338, // Boss->self, 2.0s cast, range 7-30 donut, the quick one
    TheRamsKeeperCharged = 1339, // Boss->location, 2.5s cast, range 6 circle, leaves an ice patch
    CacophonyThunder = 1340, // Boss->self, no cast, single-target, summons the thunder orb
    TheLionsBreath = 1342, // Boss->self, no cast, range 6+R cone, small frontal auto-cleave
}

public enum SID : uint
{
    Heavy = 14,
    Paralysis = 17,
    Poison = 18,
    Frostbite = 268,
    Static = 326, // Boss->Boss, extra=0x0, after static charge, replaced by gelid
    Gelid = 327, // Boss->Boss, extra=0x0, after gelid charge, replaced by static
}

public enum IconID : uint
{
    Cacophony = 1, // player
}

static class Breaths
{
    public static readonly AOEShapeCone Cast = new(9.7f, 60.Degrees());
    public static readonly AOEShapeCone RamInstant = new(9.7f, 60.Degrees(), -45.Degrees());
    public static readonly AOEShapeCone DragonInstant = new(9.7f, 60.Degrees(), 45.Degrees());
}

class TheRamsBreath(BossModule module) : Components.StandardAOEs(module, AID.TheRamsBreath, Breaths.Cast);
class TheDragonsBreath(BossModule module) : Components.StandardAOEs(module, AID.TheDragonsBreath, Breaths.Cast);
class TheScorpionsSting(BossModule module) : Components.StandardAOEs(module, AID.TheScorpionsSting, new AOEShapeCone(9.7f, 45.Degrees()));
class TheRamsVoice(BossModule module) : Components.StandardAOEs(module, AID.TheRamsVoice, new AOEShapeCircle(9.7f));
class TheRamsVoiceCharged(BossModule module) : Components.RaidwideCast(module, AID.TheRamsVoiceCharged);
class TheDragonsVoice(BossModule module) : Components.GroupedAOEs(module, [AID.TheDragonsVoice, AID.TheDragonsVoiceCharged], new AOEShapeDonut(7, 30));
class TheRamsKeeper(BossModule module) : Components.GroupedAOEs(module, [AID.TheRamsKeeper, AID.TheRamsKeeperCharged], new AOEShapeCircle(6));
class IcePatch(BossModule module) : Components.Voidzone(module, 6, (uint)OID.IcePatch); // TODO: patch size not measured, drawn as the keeper's 6y

class ChargedBreath(BossModule module) : Components.GenericAOEs(module)
{
    private string _kind = "";
    private AOEShapeCone? _shape;
    private DateTime _activation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_shape != null)
        {
            var tankingIt = actor.InstanceID == Module.PrimaryActor.TargetID && actor.Role == Role.Tank;
            yield return new(_shape, Module.PrimaryActor.Position, Module.PrimaryActor.Rotation, _activation, Risky: !tankingIt);
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_kind.Length > 0)
            hints.Add($"{_kind} charged: instant frontal soon");
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (actor != Module.PrimaryActor)
            return;
        if ((SID)status.ID == SID.Gelid)
            (_kind, _shape, _activation) = ("Ram's Breath", Breaths.RamInstant, WorldState.FutureTime(6));
        else if ((SID)status.ID == SID.Static)
            (_kind, _shape, _activation) = ("Dragon's Breath", Breaths.DragonInstant, WorldState.FutureTime(6));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.TheRamsBreathInstant or AID.TheDragonsBreathInstant)
            (_kind, _shape) = ("", null);
    }
}

class Cacophony(BossModule module) : Components.GenericAOEs(module, AID.ChaoticChorus)
{
    private static readonly AOEShapeCircle Shape = new(6);
    private readonly List<(Actor Orb, DateTime Activation)> _orbs = [];
    private BitMask _targets;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _orbs.Select(o => new AOEInstance(Shape, o.Orb.Position, default, o.Activation));

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_targets[slot] && _orbs.Count > 0)
            hints.Add("Kite the orb!");
        else
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (_targets[slot])
            foreach (var o in _orbs)
                hints.AddForbiddenZone(ShapeDistance.Circle(o.Orb.Position, 10));
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID is OID.CacophonyIce or OID.CacophonyThunder)
            _orbs.Add((actor, WorldState.FutureTime((OID)actor.OID == OID.CacophonyIce ? 7 : 6)));
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Cacophony)
            _targets.Set(Raid.FindSlot(actor.InstanceID));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _orbs.RemoveAll(o => o.Orb == caster);
            if (_orbs.Count == 0)
                _targets.Reset();
        }
    }
}

class T06ChimeraStates : StateMachineBuilder
{
    public T06ChimeraStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TheRamsBreath>()
            .ActivateOnEnter<TheDragonsBreath>()
            .ActivateOnEnter<TheScorpionsSting>()
            .ActivateOnEnter<TheRamsVoice>()
            .ActivateOnEnter<TheRamsVoiceCharged>()
            .ActivateOnEnter<TheDragonsVoice>()
            .ActivateOnEnter<TheRamsKeeper>()
            .ActivateOnEnter<IcePatch>()
            .ActivateOnEnter<ChargedBreath>()
            .ActivateOnEnter<Cacophony>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 74, NameID = 2162)]
public class T06Chimera(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(545.5f, -743.1f);
    private static readonly ArenaBoundsCustom ArenaShape = new(39, new([new RelPolygonWithHoles([new(0.28f, -20.86f), new(1.48f, -21.86f), new(1.26f, -24.71f), new(2.08f, -25.91f), new(3.7f, -26.19f), new(5.1f, -25.67f), new(5.39f, -23.71f), new(6.04f, -22.75f), new(6.66f, -21.83f), new(7.48f, -21.3f), new(8.29f, -20.77f), new(9.54f, -20.8f), new(10.89f, -20.84f), new(16.21f, -25.1f), new(20.33f, -27.33f), new(21.82f, -26.62f), new(23.01f, -25.58f), new(24.55f, -24.79f), new(26.17f, -23.97f), new(27.89f, -23.13f), new(29.7f, -22.25f), new(30.5f, -20.72f), new(31.3f, -19.19f), new(31.95f, -17.6f), new(32.59f, -16f), new(32.76f, -14.25f), new(32.92f, -12.53f), new(32.94f, -9.59f), new(33.16f, -6.39f), new(33.55f, -4.23f), new(34.47f, 1.3f), new(32.31f, -1.16f), new(31.27f, -2.5f), new(29.26f, -3.69f), new(28.48f, -4.4f), new(27.91f, -4.74f), new(24.4f, -4.59f), new(20.75f, 0.3f), new(19.13f, 4.07f), new(17.59f, 5.95f), new(16.83f, 6.5f), new(15.66f, 7.35f), new(14.75f, 7.35f), new(14.17f, 8.02f), new(13.29f, 9.02f), new(11.44f, 9.81f), new(10.23f, 10.3f), new(9.08f, 11.69f), new(7.5f, 13.06f), new(6.84f, 13.69f), new(6.33f, 14.49f), new(5.53f, 14.87f), new(4.77f, 15.31f), new(4.01f, 15.75f), new(3.53f, 16.89f), new(3.01f, 18.14f), new(2.18f, 18.7f), new(1.33f, 19.26f), new(0.37f, 19.47f), new(-2.02f, 18.67f), new(-3.83f, 19.63f), new(-7.03f, 20.96f), new(-8.25f, 24.05f), new(-9.05f, 26.98f), new(-9.17f, 27.25f), new(-9.71f, 27.04f), new(-10.99f, 26.79f), new(-12.26f, 26.48f), new(-13.52f, 26.11f), new(-14.76f, 25.69f), new(-15.98f, 25.22f), new(-17.18f, 24.69f), new(-18.35f, 24.11f), new(-19.5f, 23.48f), new(-20.62f, 22.8f), new(-21.71f, 22.07f), new(-22.76f, 21.3f), new(-23.78f, 20.48f), new(-24.77f, 19.62f), new(-25.71f, 18.71f), new(-26.62f, 17.77f), new(-27.48f, 16.78f), new(-28.3f, 15.76f), new(-29.07f, 14.71f), new(-29.8f, 13.62f), new(-30.48f, 12.5f), new(-31.11f, 11.35f), new(-31.69f, 10.18f), new(-32.22f, 8.98f), new(-32.69f, 7.76f), new(-33.11f, 6.52f), new(-33.48f, 5.26f), new(-33.79f, 3.99f), new(-34.04f, 2.71f), new(-34.24f, 1.42f), new(-34.39f, 0.11f), new(-34.47f, -1.19f), new(-34.5f, -2.5f), new(-34.47f, -3.81f), new(-34.39f, -5.11f), new(-34.24f, -6.42f), new(-34.04f, -7.71f), new(-33.79f, -8.99f), new(-33.48f, -10.26f), new(-33.11f, -11.52f), new(-32.69f, -12.76f), new(-33.02f, -14.31f), new(-32.97f, -15.77f), new(-32.63f, -17.14f), new(-32.04f, -18.4f), new(-31.28f, -19.56f), new(-30.38f, -20.62f), new(-29.17f, -21.43f), new(-28f, -22.22f), new(-26.97f, -23.09f), new(-25.83f, -23.83f), new(-24.33f, -24.14f), new(-22.77f, -24.28f), new(-21.1f, -24.14f), new(-19.56f, -24.01f), new(-18.16f, -23.94f), new(-16.84f, -23.88f), new(-15.64f, -23.91f), new(-14.49f, -23.93f), new(-14.25f, -22.75f), new(-13.66f, -22.56f), new(-12.69f, -20.87f), new(-10.18f, -20.62f), new(-9.44f, -19.15f), new(-7.63f, -19.15f), new(-5.62f, -20.42f), new(-3.27f, -20.15f), new(-1.46f, -20.51f)])]));
}
