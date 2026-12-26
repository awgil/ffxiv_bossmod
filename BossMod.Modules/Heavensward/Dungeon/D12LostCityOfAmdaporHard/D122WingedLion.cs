namespace BossMod.Heavensward.Dungeon.D12LostCityOfAmdaporHard.D122WingedLion;

public enum OID : uint
{
    Boss = 0x14D1,
    Helper = 0xD25,
    ArcaneSphere = 0x155F,
    AmdaporiGargoyle = 0x14D2,
    HolyOrb = 0x1E9F43,
    WindOrb = 0x1E9F44,
    StoneOrb = 0x1E9F45
}

public enum AID : uint
{
    AutoAttack = 872,

    Scratch = 5589,
    AncientAeroVisual = 5582,
    AncientAero = 5583,
    AncientAeroExplosion = 5984,
    Aero = 5585,
    AncientStoneVisual = 5586,
    AncientStone = 5587,
    AncientStoneExplosion = 5755,
    Stone = 5588,
    AncientHolyVisual = 5577,
    AncientHoly1 = 5578,
    AncientHoly2 = 5581,
    Holy = 5580,
    AncientLibraVisual = 5757,
    AncientLibra = 5590
}

public enum SID : uint
{
    WindResistanceDownII = 1052,
    EarthResistanceDownII = 1053
}

class AncientAero(BossModule module) : Components.StandardAOEs(module, AID.AncientAero, 10f);
class AncientStone(BossModule module) : Components.StandardAOEs(module, AID.AncientStone, 5f);
class AncientLibra(BossModule module) : Components.RaidwideCastDelay(module, AID.AncientLibraVisual, AID.AncientLibra, 2.1f);
class AmdaporiGargoyle(BossModule module) : Components.Adds(module, (uint)OID.AmdaporiGargoyle, 1);

class AncientHolyVisual(BossModule module) : Components.RaidwideCast(module, AID.AncientHolyVisual, "Kill the sphere!");
class ArcaneSphere(BossModule module) : Components.Adds(module, (uint)OID.ArcaneSphere, 2);

class Orbs(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _wind = module.Enemies(OID.WindOrb);
    private readonly IReadOnlyList<Actor> _stone = module.Enemies(OID.StoneOrb);
    private readonly IReadOnlyList<Actor> _holy = module.Enemies(OID.HolyOrb);
    private readonly HashSet<ulong> _done = [];
    private readonly Dictionary<ulong, DateTime> _spawned = [];

    private IEnumerable<Actor> ActiveOrbs => _wind.Concat(_stone).Concat(_holy).Where(o => !_done.Contains(o.InstanceID) && o.EventState != 7);

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID is OID.WindOrb or OID.StoneOrb or OID.HolyOrb)
            _spawned[actor.InstanceID] = WorldState.CurrentTime;
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID is OID.WindOrb or OID.StoneOrb or OID.HolyOrb && state is 0x00010002u or 0x01000200u)
            _done.Add(actor.InstanceID);
    }

    private static bool SafeToPop(Actor orb, Actor player) => (OID)orb.OID switch
    {
        OID.WindOrb => player.FindStatus(SID.WindResistanceDownII) == null,
        OID.StoneOrb => player.FindStatus(SID.EarthResistanceDownII) == null,
        _ => true
    };

    private float Age(Actor orb) => _spawned.TryGetValue(orb.InstanceID, out var t) ? (float)(WorldState.CurrentTime - t).TotalSeconds : 10;

    private static float JoinDelay(Actor player) => player.Role switch
    {
        Role.Healer => 0,
        Role.Tank => 4,
        _ => 2
    };

    private bool CanPop(Actor orb, Actor player) => SafeToPop(orb, player) && JoinDelay(player) <= Age(orb);
    private Actor? MyOrb(Actor actor) => ActiveOrbs.Where(o => CanPop(o, actor)).MinBy(o => (o.Position - actor.Position).LengthSq());

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveOrbs.Any())
            hints.Add("Pop the orbs before they explode!");
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (MyOrb(actor) != null)
            hints.Add("Pop the orb!", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var o in ActiveOrbs.Where(o => !SafeToPop(o, actor)))
            hints.AddForbiddenZone(ShapeDistance.Circle(o.Position, 2));
        if (MyOrb(actor) is Actor orb)
            hints.GoalZones.Add(AIHints.GoalSingleTarget(orb.Position, 1, 10));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var o in ActiveOrbs)
            Arena.AddCircle(o.Position, 1.5f, !SafeToPop(o, pc) ? ArenaColor.Danger : o == MyOrb(pc) ? ArenaColor.Safe : ArenaColor.Object);
    }
}

class D122WingedLionStates : StateMachineBuilder
{
    public D122WingedLionStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<AncientAero>()
            .ActivateOnEnter<AncientStone>()
            .ActivateOnEnter<AncientLibra>()
            .ActivateOnEnter<AmdaporiGargoyle>()
            .ActivateOnEnter<AncientHolyVisual>()
            .ActivateOnEnter<ArcaneSphere>()
            .ActivateOnEnter<Orbs>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 140, NameID = 4745)]
public class D122WingedLion(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(-272f, -204.1f), new(-268.2f, -204.5f), new(-264.6f, -205.6f), new(-261.2f, -207.3f), new(-258.2f, -209.6f), new(-255.8f, -212.4f),
        new(-253.1f, -217.2f), new(-252.1f, -220.7f), new(-251.8f, -224.2f), new(-252.4f, -229.5f), new(-253.4f, -232.8f), new(-255.1f, -235.8f), new(-258.2f, -239.8f), new(-265.4f, -244.1f),
        new(-272f, -245f), new(-277f, -244.5f), new(-280.1f, -243.5f), new(-285.9f, -239.9f), new(-288.3f, -237.4f), new(-290.9f, -232.9f), new(-292.1f, -229.5f), new(-292.7f, -224.2f),
        new(-292.3f, -220.6f), new(-291.3f, -217f), new(-289.6f, -213.7f), new(-287.4f, -210.6f), new(-277.7f, -204.8f)];
    private static readonly WPos ArenaCenter = new(-272.25f, -224.55f);
    private static readonly ArenaBoundsCustom arena = new(20.7f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));
}
