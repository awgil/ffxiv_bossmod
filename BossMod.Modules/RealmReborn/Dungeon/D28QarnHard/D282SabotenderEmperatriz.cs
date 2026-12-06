namespace BossMod.RealmReborn.Dungeon.D28QarnHard.D282SabotenderEmperatriz;

public enum OID : uint
{
    Boss = 0xD14, // R2.000, x1
    SabotenderSoldado = 0xD11, // R1.600, adds, 2 at the start and waves of 3-4
    SabotenderCampeador = 0xD12, // R2.800, add
    SabotenderGuardia = 0xD13, // R2.400, add, casts Cactguard on the boss
}

public enum AID : uint
{
    AutoAttack = 872, // SabotenderSoldado/SabotenderCampeador/SabotenderGuardia/Boss->player, no cast, single-target
    FiveThousandNeedles = 3104, // SabotenderCampeador->self, 4.0s cast, range 8+R circle
    HundredThousandNeedles = 3105, // Boss->self, 20.0s cast, range 40+R circle, 100,000 damage; damage interrupts it
    ThreeThousandNeedles = 3106, // Boss->location, 3.0s cast, range 8 circle
    Sabotendash = 3107, // Boss->player, no cast, single-target, at the tank
    Cactguard = 3112, // SabotenderGuardia->Boss, no cast, single-target, Vulnerability Down on the boss (tether 4)
}

class FiveThousandNeedles(BossModule module) : Components.StandardAOEs(module, AID.FiveThousandNeedles, 10.8f);
class ThreeThousandNeedles(BossModule module) : Components.StandardAOEs(module, AID.ThreeThousandNeedles, 8);
class HundredThousandNeedles(BossModule module) : Components.CastHint(module, AID.HundredThousandNeedles, "100,000 Needles: burn her to stop the cast!", true);
class Priorities(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var burn = (AID?)Module.PrimaryActor.CastInfo?.Action.ID == AID.HundredThousandNeedles;
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = (OID)e.Actor.OID switch
            {
                OID.SabotenderGuardia => 5,
                OID.Boss => burn ? 4 : 0,
                OID.SabotenderCampeador => 3,
                OID.SabotenderSoldado => 2,
                _ => e.Priority
            };
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Module.Enemies(OID.SabotenderGuardia).Any(a => a.IsTargetable && !a.IsDead))
            hints.Add("Kill the Sabotender Guardia first!");
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        Arena.Actors(Module.Enemies(OID.SabotenderSoldado), ArenaColor.Enemy);
        Arena.Actors(Module.Enemies(OID.SabotenderCampeador), ArenaColor.Enemy);
        Arena.Actors(Module.Enemies(OID.SabotenderGuardia), ArenaColor.Enemy);
    }
}

class D282SabotenderEmperatrizStates : StateMachineBuilder
{
    public D282SabotenderEmperatrizStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Priorities>()
            .ActivateOnEnter<FiveThousandNeedles>()
            .ActivateOnEnter<ThreeThousandNeedles>()
            .ActivateOnEnter<HundredThousandNeedles>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 26, NameID = 3071)]
public class D282SabotenderEmperatriz(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(238, 0);
    private static readonly ArenaBoundsCustom ArenaShape = new(21, new([new RelPolygonWithHoles([new(18.02f, 5.67f), new(18.26f, 7.58f), new(17.18f, 10.02f), new(12.58f, 15.39f), new(7.95f, 18.21f), new(2.56f, 19.75f), new(-3.85f, 19.5f), new(-10.01f, 17.19f), new(-15.37f, 12.59f), new(-17.19f, 9.99f), new(-18.36f, 6.94f), new(-18.36f, -6.94f), new(-17.19f, -9.99f), new(-15.37f, -12.59f), new(-10.01f, -17.19f), new(-3.85f, -19.5f), new(2.56f, -19.75f), new(7.95f, -18.21f), new(12.58f, -15.39f), new(17.17f, -10.03f), new(18.24f, -7.89f), new(18.46f, -5f)])]));
}
