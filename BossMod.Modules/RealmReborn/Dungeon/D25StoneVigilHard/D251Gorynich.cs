namespace BossMod.RealmReborn.Dungeon.D25StoneVigilHard.D251Gorynich;

public enum OID : uint
{
    Boss = 0xBB6, // R5.300, x1
    HaranguingHarrier = 0xBA7, // R0.500, x4
    VigilHeir = 0xBB7, // R1.000, x2
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    AutoAttack1 = 872, // VigilHeir->player, no cast, single-target
    Rake = 2293, // Boss->player, 3.0s cast, single-target
    TheLionsBreath = 2294, // Boss->self, 3.0s cast, range 6+R ?-degree cone
    Swinge = 2295, // Boss->self, 3.0s cast, range 40+R ?-degree cone
    AgonyCone = 2296, // VigilHeir->self, 2.7s cast on death, range 20+R 60-degree cone
    Agony = 2297, // VigilHeir->self, 2.7s cast on death, range 15 circle
}

public enum TetherID : uint
{
    Tether5 = 5, // VigilHeir->Boss
}

class Rake(BossModule module) : Components.SingleTargetCast(module, AID.Rake);
// TODO: angles unconfirmed (swinge hit players up to 20 degrees off its axis, lion's breath never hit anyone)
class TheLionsBreath(BossModule module) : Components.StandardAOEs(module, AID.TheLionsBreath, new AOEShapeCone(11.3f, 60.Degrees()));
class Swinge(BossModule module) : Components.StandardAOEs(module, AID.Swinge, new AOEShapeCone(45.3f, 45.Degrees()));
class Agony(BossModule module) : Components.StandardAOEs(module, AID.Agony, 15);
class AgonyCone(BossModule module) : Components.StandardAOEs(module, AID.AgonyCone, new AOEShapeCone(21, 30.Degrees()));

class VigilHeirAdds(BossModule module) : Components.Adds(module, (uint)OID.VigilHeir);

class D251GorynichStates : StateMachineBuilder
{
    public D251GorynichStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<VigilHeirAdds>()
            .ActivateOnEnter<Rake>()
            .ActivateOnEnter<TheLionsBreath>()
            .ActivateOnEnter<Swinge>()
            .ActivateOnEnter<Agony>()
            .ActivateOnEnter<AgonyCone>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 25, NameID = 2778)]
public class D251Gorynich(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-62.1f, 11.4f);
    private static readonly ArenaBoundsCustom ArenaShape = new(35, new([new RelPolygonWithHoles([new(18.16f, 3.6f), new(23.56f, 3.6f), new(25.1f, 5.14f), new(25.1f, 17.77f), new(24.85f, 17.8f), new(24.85f, 19.08f), new(23f, 20.66f), new(22.76f, 21.15f), new(20.59f, 23.32f), new(19.25f, 23.5f), new(8.87f, 23.5f), new(8.79f, 23.35f), new(6.71f, 23.35f), new(6.66f, 23.5f), new(-2.82f, 23.5f), new(-2.92f, 23.35f), new(-4.95f, 23.35f), new(-5.1f, 23.5f), new(-18.26f, 23.5f), new(-18.5f, 23.02f), new(-20.32f, 22.5f), new(-20.52f, 21.68f), new(-21.56f, 21.89f), new(-23.86f, 19.6f), new(-24.33f, 17.22f), new(-25.15f, 16.96f), new(-25.15f, 5.83f), new(-24.4f, 5.32f), new(-24.4f, 3.37f), new(-25.15f, 2.87f), new(-25.15f, -9.67f), new(-24.4f, -10.17f), new(-24.4f, -12.12f), new(-25.15f, -12.63f), new(-25.15f, -23.4f), new(-20.87f, -23.4f), new(18.1f, -23.4f)])]));
}
