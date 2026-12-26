namespace BossMod.Heavensward.Raid.A9NRefurbisher;

public enum OID : uint
{
    Boss = 0x18CD, // R8.400, x1
    Helper = 0x17E2, // R0.500, x9
    PanzerDollScrap = 0x18CE, // R1.500, x6 (spawn during fight)
    Floor = 0x1EA1A1, // R2.000, x11, EventObj type, two per corner (lava and its arrows), the pit and the doors, told apart by layout id
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    GobtankScrap = 0x18CF, // R3.600, x0 (spawn during fight)
    PowerGeneratorObj = 0x1EA1AD, // R0.500, x0 (spawn during fight), EventObj type, the one to pick up
    PowerGenerator = 0x18D3, // R1.000, x0 (spawn during fight), once set down
    Scrap = 0x18D1, // R1.800, x0 (spawn during fight)
    VangobScrap = 0x18D0, // R2.380, x0 (spawn during fight)
    FullMetalFaust = 0x18D2, // R2.500, x0 (spawn during fight)
}

public enum AID : uint
{
    Stockpile = 6924, // Boss->self, 5.0s cast, range 50 circle
    RightArmReassembly = 6702, // Boss->self, no cast, single-target
    AutoAttack = 6910, // Boss->player, no cast, single-target
    EnergyDischarge = 6922, // PowerGenerator->self, no cast, range 6 circle
    Scrap = 6925, // Boss->self, no cast, range 30+R width 8 rect
    ScrapBurst = 6926, // Boss->self, 3.0s cast, range 50 circle, blocked by the scrap piles
    LeftArmReassembly = 6703, // Boss->self, no cast, single-target
    DoubleScrapline = 6929, // Boss->self, 5.0s cast, range 50 circle
    PanzerVor = 7173, // FullMetalFaust->self, 5.0s cast, range 50+R circle
    AutoAttackAdd = 871, // FullMetalFaust/PanzerDollScrap/VangobScrap->player, no cast, single-target
    Kaltstrahl = 7174, // FullMetalFaust->self, no cast, range 6+R ?-degree cone
    Panzerschreck = 7175, // FullMetalFaust->self, no cast, range 100 circle
    Ability1 = 6837, // PanzerDollScrap->self, no cast, single-target
    Ability2 = 6839, // GobtankScrap->self, no cast, single-target
    Snapcannon = 4055, // GobtankScrap->player, no cast, single-target
    Ability3 = 6838, // VangobScrap->self, no cast, single-target
    Scrapline = 6928, // Boss->self, 5.0s cast, range 30+R 270.000-degree cone
    ScorchedEarth = 6923, // FullMetalFaust/GobtankScrap->self, no cast, range 100 circle, still alive when the lava took it
    ScrapBomb = 6930, // Boss->self, no cast, single-target
    ScrapBomb1 = 6931, // Helper->location, no cast, range 6 circle
}
public enum SID : uint
{
    RightArmOperational = 1130, // none->Boss, extra=0x0
    Transporting = 404, // none->player, extra=0x11
    DamageUp = 443, // none->Boss, extra=0x1/0x2/0x10
    Concussion = 266, // Boss->player, extra=0x0
    Burns = 503, // none->player, extra=0x0
    LeftArmOperational = 1131, // none->Boss, extra=0x0
    VulnerabilityDown = 350, // none->Boss, extra=0x0
    BluntResistanceDown = 931, // FullMetalFaust->player, extra=0x1/0x2/0x3
    MainHullReassembly = 1126, // none->Boss, extra=0x1
    DamageDown = 1016, // GobtankScrap->player, extra=0x2
}

public enum IconID : uint
{
    Scrap = 23, // player->self
    ScrapBomb = 62, // player->self
}

public enum TetherID : uint
{
    TetherChnD100701f = 41, // PanzerDollScrap/GobtankScrap/VangobScrap/FullMetalFaust->Boss
    TetherChnNomal01f = 12, // FullMetalFaust->Boss
    TetherChnTergetfix1f = 17, // PanzerDollScrap/GobtankScrap/VangobScrap->player
}

class Scrapline(BossModule module) : Components.StandardAOEs(module, AID.Scrapline, new AOEShapeCone(38.4f, 135f.Degrees()));
class DoubleScrapline(BossModule module) : Components.RaidwideCast(module, AID.DoubleScrapline);
class PanzerVor(BossModule module) : Components.ProximityAOEs(module, AID.PanzerVor, 15f);
class Stockpile(BossModule module) : Components.CastHint(module, AID.Stockpile, "Eats every dead robot still on the floor");
class ScrapBomb(BossModule module) : Components.StackWithIcon(module, (uint)IconID.ScrapBomb, AID.ScrapBomb1, 6f, 5.2f);

class A9NRefurbisherStates : StateMachineBuilder
{
    public A9NRefurbisherStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Lava>()
            .ActivateOnEnter<EnergyDischarge>()
            .ActivateOnEnter<Robots>()
            .ActivateOnEnter<FullMetalFaust>()
            .ActivateOnEnter<ScrapBurst>()
            .ActivateOnEnter<Scrap>()
            .ActivateOnEnter<Scrapline>()
            .ActivateOnEnter<DoubleScrapline>()
            .ActivateOnEnter<ScrapBomb>()
            .ActivateOnEnter<PanzerVor>()
            .ActivateOnEnter<Kaltstrahl>()
            .ActivateOnEnter<Panzerschreck>()
            .ActivateOnEnter<Stockpile>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 186, NameID = 5170)]
public class A9NRefurbisher(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    public static readonly WPos ArenaCenter = new(0, -250);
    private static readonly ArenaBoundsCustom arena = new(27.6f, new PolygonClipper().Difference(
        new((WDir[])[new(-19.5f, -19.5f), new(19.5f, -19.5f), new(19.5f, 19.5f), new(-19.5f, 19.5f)]), new(CurveApprox.Circle(7, 1 / 90f))));
    private static readonly uint[] _adds = [(uint)OID.PanzerDollScrap, (uint)OID.GobtankScrap, (uint)OID.VangobScrap, (uint)OID.FullMetalFaust];

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var burnIn = FindComponent<Robots>()?.BurnIn;
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = e.Actor.OID switch
            {
                (uint)OID.FullMetalFaust => 2,
                (uint)OID.PanzerDollScrap or (uint)OID.GobtankScrap or (uint)OID.VangobScrap => burnIn is not { } corner || Lava.At(e.Actor.Position) == corner ? 1 : AIHints.Enemy.PriorityPointless,
                _ => e.Priority
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(_adds.SelectMany(Enemies), ArenaColor.Enemy);
    }
}
