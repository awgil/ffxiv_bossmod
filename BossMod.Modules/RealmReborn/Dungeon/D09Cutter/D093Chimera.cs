namespace BossMod.RealmReborn.Dungeon.D09Cutter.D093Chimera;

public enum OID : uint
{
    Boss = 0x4900, // R3.700, x1
    Cacophony = 0x4901, // R1.000, spawn during fight, chases the icon target
    Helper = 0x233C, // R0.500, x2
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    TheRamsVoice = 44237, // Boss->self, 3.0s cast, range 6+R circle
    TheDragonsVoice = 44238, // Boss->self, 4.5s cast, range 7?-30 donut
    Cacophony = 44239, // Boss->self, 5.0s cast, single-target, summons orb
    ChaoticChorus = 44240, // Cacophony->self, no cast, range 6 circle
    TheLionsBreath = 44241, // Boss->self, no cast, range 6+R 120-degree cone
    TheRamsBreath = 44242, // Boss->self, 2.0s cast, range 6+R 120-degree cone
    TheDragonsBreath = 44243, // Boss->self, 2.0s cast, range 6+R 120-degree cone
    LightningStormVisual = 44244, // Boss->self, 3.0s cast, single-target
    LightningStorm = 44245, // Helper->location, 3.0s cast, range 5 circle
}

public enum IconID : uint
{
    Cacophony = 23, // player
}

class TheRamsVoice(BossModule module) : Components.StandardAOEs(module, AID.TheRamsVoice, new AOEShapeCircle(9.7f));
class TheDragonsVoice(BossModule module) : Components.StandardAOEs(module, AID.TheDragonsVoice, new AOEShapeDonut(7, 30));
class TheLionsBreath(BossModule module) : Components.Cleave(module, AID.TheLionsBreath, new AOEShapeCone(9.7f, 60.Degrees()));
class TheRamsBreath(BossModule module) : Components.StandardAOEs(module, AID.TheRamsBreath, new AOEShapeCone(9.7f, 60.Degrees()));
class TheDragonsBreath(BossModule module) : Components.StandardAOEs(module, AID.TheDragonsBreath, new AOEShapeCone(9.7f, 60.Degrees()));
class LightningStorm(BossModule module) : Components.StandardAOEs(module, AID.LightningStorm, 5);

// orb spawns on the boss right after the icon, chases its target and explodes ~10.7s later
class Cacophony(BossModule module) : Components.GenericAOEs(module, AID.ChaoticChorus)
{
    private readonly List<(Actor orb, DateTime activation)> _orbs = [];
    private BitMask _targets;
    private static readonly AOEShapeCircle _shape = new(6);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _orbs.Select(o => new AOEInstance(_shape, o.orb.Position, default, o.activation));

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_targets[slot])
            hints.Add("Kite the orb!");
        else
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (_targets[slot])
            foreach (var o in _orbs)
                hints.AddForbiddenZone(ShapeDistance.Circle(o.orb.Position, 10));
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Cacophony)
            _orbs.Add((actor, WorldState.FutureTime(10.7f)));
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Cacophony)
            _targets.Set(Raid.FindSlot(actor.InstanceID));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.ChaoticChorus)
        {
            ++NumCasts;
            _orbs.RemoveAll(o => o.orb == caster);
            if (_orbs.Count == 0)
                _targets.Reset();
        }
    }
}

class D093ChimeraStates : StateMachineBuilder
{
    public D093ChimeraStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TheRamsVoice>()
            .ActivateOnEnter<TheDragonsVoice>()
            .ActivateOnEnter<TheLionsBreath>()
            .ActivateOnEnter<TheRamsBreath>()
            .ActivateOnEnter<TheDragonsBreath>()
            .ActivateOnEnter<LightningStorm>()
            .ActivateOnEnter<Cacophony>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 12, NameID = 1590)]
public class D093Chimera(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    // vnavmesh floor (inflated 0.5y to the wall) with its four rocks, closed at the barrier across the south ramp at z -162.1
    // (Nonu ran into it in the 2026-11-28 unsynced run)
    private static readonly WPos ArenaCenter = new(-180.91f, -210.64f);
    private static readonly ArenaBoundsCustom ArenaShape = new(60, new([new RelPolygonWithHoles([new(24.34f, -33.37f), new(26.42f, -31.3f), new(26.16f, -27.62f), new(26.76f, -24.36f), new(24.27f, -24.36f), new(21.94f, -25.81f), new(21.65f, -28.14f), new(22.05f, -29.76f), new(20.87f, -30.09f), new(19.27f, -29.89f), new(18.9f, -28.78f), new(18.66f, -26.15f), new(19.1f, -24.41f), new(21.4f, -22.8f), new(23.48f, -22.11f), new(24.49f, -22.11f), new(27f, -24.05f), new(28.33f, -22.38f), new(29.1f, -20.85f), new(27.66f, -20.27f), new(27.66f, -19.61f), new(29.53f, -18.21f), new(30.01f, -17.48f), new(30.98f, -16.89f), new(31.54f, -17.03f), new(32.12f, -18.48f), new(34.73f, -17.61f), new(37.4f, -17.61f), new(40.23f, -13.99f), new(43.09f, -12.09f), new(45.99f, -11.73f), new(44.62f, -10.37f), new(44.41f, -8.89f), new(44.94f, -5.21f), new(43.66f, -3.68f), new(43.66f, -1.86f), new(43.95f, -1.86f), new(44.2f, -4.31f), new(44.99f, -4.41f), new(46.86f, 0.67f), new(47.43f, 1.81f), new(47.16f, 3.39f), new(47.16f, 6.03f), new(45.88f, 8.06f), new(45.41f, 10.4f), new(45.91f, 13.35f), new(45.91f, 15.83f), new(44.23f, 17.74f), new(45.95f, 22.15f), new(45.16f, 23.99f), new(45.16f, 24.28f), new(45.96f, 24.55f), new(45.61f, 27.03f), new(43.7f, 27.57f), new(42.45f, 29.24f), new(42.73f, 30.37f), new(40.02f, 32.08f), new(40.39f, 33f), new(40.6f, 34.3f), new(41.16f, 34.58f), new(41.16f, 38.95f), new(40.62f, 41.13f), new(38.62f, 43.36f), new(38.33f, 44.52f), new(35.97f, 45.4f), new(32.4f, 44.93f), new(31.51f, 46.26f), new(30.32f, 46.97f), new(30.07f, 47.74f), new(28.47f, 48.54f), new(23.78f, 48.54f), new(22.24f, 48.03f), new(21.95f, 46.88f), new(20.75f, 45.69f), new(20.15f, 44.49f), new(20.42f, 41.29f), new(20.81f, 40.1f), new(20.45f, 39.85f), new(19.36f, 39.64f), new(17.41f, 39.64f), new(17.41f, 39.03f), new(16.86f, 38.97f), new(16.63f, 40.66f), new(14.11f, 42.66f), new(13.85f, 44.31f), new(12.3f, 44.62f), new(9.28f, 46.01f), new(8.77f, 47.03f), new(5.83f, 48.25f), new(5.76f, 48.54f), new(-3.82f, 48.54f), new(-4.36f, 47.84f), new(-6.88f, 47.39f), new(-8.5f, 47.39f), new(-11.38f, 48.44f), new(-15.08f, 46.46f), new(-16.42f, 47.22f), new(-16.7f, 48.06f), new(-18.03f, 48.39f), new(-21.19f, 48.39f), new(-22.47f, 47.87f), new(-24.42f, 47.6f), new(-24.74f, 46.95f), new(-26.53f, 45.42f), new(-27.1f, 43.43f), new(-26.87f, 41.39f), new(-27.1f, 41.23f), new(-28.18f, 41.87f), new(-30.26f, 42.1f), new(-30.53f, 42.64f), new(-32.22f, 42.64f), new(-34.22f, 41.5f), new(-34.83f, 40.28f), new(-35.31f, 34.92f), new(-35.98f, 34.48f), new(-36.37f, 33.69f), new(-38.95f, 34.17f), new(-40.23f, 33.31f), new(-39.34f, 31.52f), new(-39.34f, 28.61f), new(-37.91f, 27.74f), new(-36.04f, 25.4f), new(-35.09f, 21.86f), new(-35.38f, 18.77f), new(-33.34f, 18.19f), new(-31.44f, 16.53f), new(-29.3f, 13.68f), new(-29f, 12.14f), new(-28f, 12.14f), new(-27.46f, 11.78f), new(-26.09f, 9.26f), new(-26.09f, 7.43f), new(-24.93f, 8.59f), new(-24.47f, 8.5f), new(-25f, 6.74f), new(-25.59f, 6.45f), new(-25.59f, 5.53f), new(-26.13f, 4.64f), new(-28.25f, 5.39f), new(-29.63f, 5.39f), new(-30.98f, 2.96f), new(-34.02f, 0.76f), new(-32.8f, -1.06f), new(-32.1f, -3.89f), new(-32.66f, -6.92f), new(-30.97f, -7.6f), new(-29.25f, -7.83f), new(-28.53f, -8.19f), new(-28.09f, -10.37f), new(-28.37f, -12f), new(-27.04f, -13.59f), new(-26.23f, -16.3f), new(-21.8f, -17.07f), new(-19.49f, -18.92f), new(-18.48f, -20.95f), new(-17.39f, -19.86f), new(-16.63f, -19.86f), new(-15.38f, -22.11f), new(-12.43f, -22.11f), new(-9.6f, -23.25f), new(-8.45f, -20.96f), new(-7.45f, -20.36f), new(-6.29f, -20.36f), new(-6.09f, -20.56f), new(-6.09f, -22.31f), new(-3.61f, -22.58f), new(-1.69f, -25.36f), new(-2.09f, -25.96f), new(-2.09f, -28.38f), new(0.32f, -29.99f), new(2.49f, -32.98f), new(5.02f, -31.86f), new(8.6f, -31.86f), new(11.19f, -32.56f), new(13.75f, -34.1f), new(17.02f, -34.35f), new(18.57f, -35.12f), new(20.67f, -34.86f), new(23.76f, -35.14f), new(-23.65f, 28.5f), new(-24.84f, 28.97f), new(-24.84f, 29.39f), new(-23.21f, 29.39f), new(-20.13f, 31.07f), new(-19.83f, 33.44f), new(-20.27f, 34.75f), new(-20.12f, 34.9f), new(-17.84f, 35.11f), new(-17.11f, 34.02f), new(-17.64f, 31.16f), new(-16.84f, 30.61f), new(-16.84f, 30.3f), new(-18.07f, 28.44f), new(-19.37f, 28.71f), new(-19.68f, 28.07f), new(-21.44f, 27.63f), new(-23.43f, 27.43f), new(5.98f, 27.85f), new(5.75f, 28.33f), new(3.57f, 28.8f), new(3.46f, 29.24f), new(4.12f, 29.89f), new(3.46f, 30.53f), new(4.3f, 33.01f), new(5.77f, 33.64f), new(8.29f, 33.64f), new(11.86f, 31.85f), new(11.71f, 30.74f), new(9.22f, 29.75f), new(9.02f, 28.75f), new(8.17f, 28.96f), new(7.39f, 27.68f), new(-6.29f, 27.92f), new(-9.37f, 27.66f), new(-10.55f, 29.08f), new(-12.97f, 29.8f), new(-12.12f, 30.66f), new(-11.89f, 32.43f), new(-10.37f, 32.62f), new(-8.62f, 32.04f), new(-7.8f, 33.39f), new(-7.22f, 33.39f), new(-5.59f, 32.37f), new(-5.59f, 31.86f), new(-3.48f, 30.55f), new(-3.15f, 29.89f), new(-3.46f, 29.26f), new(-5.03f, 28.48f), new(-5.25f, 27.39f), new(-6.03f, 27.39f), new(8.38f, -26.85f), new(6.51f, -27.31f), new(5.11f, -26.31f), new(4.92f, -25.38f), new(5.37f, -23.6f), new(6.61f, -22.35f), new(12.07f, -22.11f), new(12.5f, -23.19f), new(13.96f, -24.16f), new(14.39f, -26.09f), new(14.04f, -27.14f), new(12.17f, -27.35f)], [179, 197, 212, 230])]));
}
