namespace BossMod.Stormblood.Dungeon.D14SaintMociannesArboretumHard.D142Lakhamu;

public enum OID : uint
{
    Boss = 0x2429, // R2.000, x1
    SiltGolem = 0x242A, // R2.200, x0 (spawn during fight)
    Helper = 0x233C // R0.500, x24, Helper type
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    StoneII = 12586, // Boss->player, 3.5s cast, single-target
    EmptyGaze = 12587, // Boss->self, 3.5s cast, range 65 circle, gaze
    Tectonics = 12588, // Boss->self, 3.5s cast, range 70 circle
    EarthquakeVisual = 12589, // Boss->self, 3.0s cast, single-target
    EarthquakeOut = 12590, // Helper->self, 3.0s cast, range 10+R circle
    EarthquakeIn = 12591, // Helper->self, 2.5s cast, range 10-20+R donut
    EarthShakerVisual = 12592, // Boss->self, 4.0s cast, single-target
    EarthShaker = 12593, // Helper->self, no cast, range 75+R 30-degree cone
    LandslipVisual = 12594, // Boss->self, 10.0s cast, single-target
    LandslipNarrow = 12595, // Helper->self, 10.0s cast, range 45 width 10 rect, knockback 20 forward
    Rockslide = 12596, // SiltGolem->self, 8.0s cast, range 45 width 10 rect
    LandslipWide = 12607 // Helper->self, 10.0s cast, range 45 width 13 rect, knockback 20 forward
}

public enum IconID : uint
{
    EarthShaker = 40 // player
}

class StoneII(BossModule module) : Components.SingleTargetCast(module, AID.StoneII);
class EmptyGaze(BossModule module) : Components.CastGaze(module, AID.EmptyGaze);
class Tectonics(BossModule module) : Components.RaidwideCast(module, AID.Tectonics);
class EarthquakeOut(BossModule module) : Components.StandardAOEs(module, AID.EarthquakeOut, 10.5f);
class EarthquakeIn(BossModule module) : Components.StandardAOEs(module, AID.EarthquakeIn, new AOEShapeDonut(10, 20.5f));
class EarthShaker(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeCone(75.5f, 15.Degrees()), (uint)IconID.EarthShaker, AID.EarthShaker, 4.2f);

class Landslip(BossModule module) : Components.Knockback(module, ignoreImmunes: true)
{
    public readonly List<(Actor Caster, AOEShapeRect Shape)> Belts = [];

    public override IEnumerable<Source> Sources(int slot, Actor actor) => Belts.Select(b => new Source(b.Caster.CastInfo!.LocXZ, 20, Module.CastFinishAt(b.Caster.CastInfo), b.Shape, b.Caster.CastInfo.Rotation, Kind.DirForward));

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.LandslipNarrow:
                Belts.Add((caster, new(45, 5)));
                break;
            case AID.LandslipWide:
                Belts.Add((caster, new(45, 6.5f)));
                break;
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.LandslipNarrow or AID.LandslipWide)
            Belts.RemoveAll(b => b.Caster == caster);
    }
}

class Rockslide(BossModule module) : Components.StandardAOEs(module, AID.Rockslide, new AOEShapeRect(45, 5))
{
    private readonly Landslip? _belts = module.FindComponent<Landslip>();

    public override void Update() => Risky = _belts == null || _belts.Belts.Count == 0;
}

class D142LakhamuStates : StateMachineBuilder
{
    public D142LakhamuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<StoneII>()
            .ActivateOnEnter<EmptyGaze>()
            .ActivateOnEnter<Tectonics>()
            .ActivateOnEnter<EarthquakeOut>()
            .ActivateOnEnter<EarthquakeIn>()
            .ActivateOnEnter<EarthShaker>()
            .ActivateOnEnter<Landslip>()
            .ActivateOnEnter<Rockslide>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 584, NameID = 7660)]
public class D142Lakhamu(ModuleInit init) : BossModule(init, new(86.51f, -84.29f), new ArenaBoundsRect(19.5f, 19.5f, 45.Degrees()));
