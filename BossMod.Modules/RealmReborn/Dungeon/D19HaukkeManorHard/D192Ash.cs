namespace BossMod.RealmReborn.Dungeon.D19HaukkeManorHard.D192Ash;

public enum OID : uint
{
    Boss = 0x96F, // R1.500, x1
    AbyssalGuillotine = 0x1B2, // R0.500, x4, along the north wall, cast Dismember
    AbyssalLance = 0x971, // R1.000, x7 per Abyssal Charge, the glowing blue spirit cutters
    AbyssalScythe = 0x972, // R1.000, spawns where Tenebrous Missile lands, the swirling swords
    PlanarFissure = 0x977, // R0.500, west of the room, summons the Taurus Minion
    TaurusMinion = 0x970, // R1.680, x1, add
}

public enum AID : uint
{
    AutoAttack = 1700, // Boss->player, no cast, single-target
    AutoAttack1 = 870, // TaurusMinion->player, no cast, single-target
    AbyssalSwing = 1701, // Boss->self, no cast, range 8+R cone, frontal cleave
    AbyssalTransfixion = 1702, // Boss->player, 1.0s cast, single-target, Paralysis
    AbyssalCharge = 1703, // Boss->self, 1.0s cast, single-target, calls the lances
    TenebrousMissile = 1704, // Boss->location, 1.0s cast, range 4 circle, a scythe spawns there
    PrimeGuillotine = 1705, // Boss->self, 1.0s cast, single-target, calls the guillotines
    AbyssalChargeLance = 1706, // AbyssalLance->self, 3.0s cast, range 40+R width 4 rect
    DeathScythe = 1707, // AbyssalScythe->self, no cast, range 4+R circle, every ~2.6s
    Dismember = 1708, // AbyssalGuillotine->self, 4.0s cast, range 35+R width 8 rect
    VoidMiasma = 1709, // PlanarFissure->player, no cast, range 3 circle
}

public enum SID : uint
{
    Paralysis = 17, // Abyssal Transfixion
}

class AbyssalSwing(BossModule module) : Components.Cleave(module, AID.AbyssalSwing, new AOEShapeCone(9.5f, 45.Degrees()));
class TenebrousMissile(BossModule module) : Components.StandardAOEs(module, AID.TenebrousMissile, 4);
class AbyssalScythe(BossModule module) : Components.Voidzone(module, 5, (uint)OID.AbyssalScythe);
class AbyssalChargeLance(BossModule module) : Components.StandardAOEs(module, AID.AbyssalChargeLance, new AOEShapeRect(41, 2));
class Dismember(BossModule module) : Components.StandardAOEs(module, AID.Dismember, new AOEShapeRect(35.5f, 4));
class ParalysisCleanse(BossModule module) : Components.CleanseHint(module, (uint)SID.Paralysis, hint: "Esuna Paralysis!");
class TaurusMinion(BossModule module) : Components.Adds(module, (uint)OID.TaurusMinion, 2)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveActors.Any())
            hints.Add("Kill the Taurus Minion: closes the fissure");
    }
}

class D192AshStates : StateMachineBuilder
{
    public D192AshStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TaurusMinion>()
            .ActivateOnEnter<AbyssalSwing>()
            .ActivateOnEnter<TenebrousMissile>()
            .ActivateOnEnter<AbyssalScythe>()
            .ActivateOnEnter<AbyssalChargeLance>()
            .ActivateOnEnter<Dismember>()
            .ActivateOnEnter<ParalysisCleanse>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 19, NameID = 2341)]
public class D192Ash(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(1.5f, 0.2f);
    private static readonly ArenaBoundsCustom ArenaShape = new(29, new([new RelPolygonWithHoles([new(23.5f, 3.72f), new(23.5f, 7.36f), new(23f, 7.61f), new(23f, 8.02f), new(23.75f, 8.53f), new(23.75f, 14.55f), new(4.49f, 14.55f), new(-1.51f, 14.3f), new(-12.5f, 14.55f), new(-23.75f, 14.29f), new(-23.75f, 9.66f), new(-22.75f, 9.4f), new(-22.75f, 8.42f), new(-23.5f, 6.92f), new(-23.5f, 3.72f), new(-23.5f, -4.12f), new(-23.5f, -7.59f), new(-22.75f, -8.85f), new(-22.75f, -9.8f), new(-23.75f, -10.06f), new(-23.75f, -14.45f), new(23.75f, -14.45f), new(23.75f, -8.93f), new(23f, -8.42f), new(23f, -7.76f), new(23.5f, -7.51f), new(23.5f, -4.12f)])]));
}
