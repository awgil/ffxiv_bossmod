namespace BossMod.RealmReborn.Dungeon.D12AurumVale.D122Coincounter;

public enum OID : uint
{
    Coincounter = 0x4B0D // R4.0
}

public enum AID : uint
{
    AutoAttack = 872, // Coincounter->player, no cast, single-target

    TenTonzeSwipe = 45745, // Coincounter->self, 5.0s cast, range 6+R 120-degree cone
    HundredTonzeSwipe = 45744, // Coincounter->self, 3.0s cast, range 6+R 120-degree cone
    Glower = 45743, // Coincounter->self, 3.0s cast, range 17+R width 7 rect
    EyeOfTheBeholder = 45747, // Coincounter->self, 2.5s cast, range 8-15+R 270-degree donut segment
    HundredTonzeSwing = 45746 // Coincounter->self, 4.0s cast, range 8+R circle
}

public enum SID : uint
{
    Electrocution = 3779, // Coincounter->player, extra=0x0
    Paralysis = 3463 // Coincounter->player, extra=0x0
}

class TenHundredTonzeSwipe(BossModule module) : Components.GroupedAOEs(module, [AID.TenTonzeSwipe, AID.HundredTonzeSwipe], new AOEShapeCone(10f, 60f.Degrees()));

class HundredTonzeSwing(BossModule module) : Components.StandardAOEs(module, AID.HundredTonzeSwing, 12f);

class Glower(BossModule module) : Components.StandardAOEs(module, AID.Glower, new AOEShapeRect(21f, 3.5f));

class EyeOfTheBeholder(BossModule module) : Components.StandardAOEs(module, AID.EyeOfTheBeholder, new AOEShapeDonutSector(8f, 19f, 135f.Degrees()));

// TODO: Paralysis was a BMR CleansableDebuff; vbm has no such component

// TODO: Electrocution was a BMR CleansableDebuff; vbm has no such component

class D122CoincounterStates : StateMachineBuilder
{
    public D122CoincounterStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TenHundredTonzeSwipe>()
            .ActivateOnEnter<HundredTonzeSwing>()
            .ActivateOnEnter<Glower>()
            .ActivateOnEnter<EyeOfTheBeholder>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", PrimaryActorOID = (uint)OID.Coincounter, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 5, NameID = 1533)]
public class D122Coincounter(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-149.88f, -141.28f);
    private static readonly ArenaBoundsCustom ArenaShape = new(43, new([new RelPolygonWithHoles([new(5.11f, -35.68f), new(7.71f, -35.25f), new(8.89f, -36.44f), new(10.8f, -36.76f), new(11.63f, -35.93f), new(11.63f, -33.47f), new(9.58f, -33.47f), new(8.19f, -32.08f), new(9.73f, -27.27f), new(10.89f, -27.43f), new(12.19f, -28.73f), new(13.23f, -31.58f), new(14.63f, -32.28f), new(14.63f, -33.43f), new(15.74f, -34.54f), new(17.83f, -33.85f), new(18.1f, -31.93f), new(20.28f, -29.53f), new(20.94f, -28.41f), new(22.09f, -28.19f), new(23.05f, -27.46f), new(27.4f, -27.21f), new(29.03f, -24.92f), new(27.86f, -23.75f), new(27.59f, -21.6f), new(24.44f, -20.55f), new(23.63f, -19.47f), new(22.22f, -19.47f), new(21.96f, -18.83f), new(22.33f, -18.48f), new(22.65f, -17.2f), new(22.3f, -16.14f), new(21.22f, -15.49f), new(23.16f, -15.47f), new(24.35f, -13.49f), new(21.72f, -12.36f), new(20.93f, -13.4f), new(20.71f, -13.34f), new(20.82f, -12.8f), new(22f, -12.22f), new(23.31f, -12.22f), new(23.59f, -10.24f), new(24.74f, -9.38f), new(23.89f, -7.39f), new(24.14f, -5.66f), new(23.64f, -4.41f), new(23.86f, -2.62f), new(25.13f, -0.35f), new(25.13f, 2.08f), new(25.92f, 2.87f), new(26.02f, 10.71f), new(25.91f, 10.73f), new(25.17f, 11.73f), new(22.91f, 12.23f), new(22.32f, 13.02f), new(21.38f, 15.59f), new(21.38f, 18.13f), new(19.38f, 18.88f), new(19.38f, 20.72f), new(17.22f, 20.99f), new(16.48f, 22.72f), new(13.64f, 23.23f), new(12.36f, 24.78f), new(10.4f, 24.78f), new(10.23f, 25.03f), new(10.46f, 25.36f), new(11.65f, 25.76f), new(13.45f, 25.41f), new(13.18f, 27.88f), new(14.38f, 28.12f), new(14.38f, 29.16f), new(14.94f, 30.28f), new(13.69f, 30.28f), new(13.42f, 30.83f), new(11.53f, 30.55f), new(7.1f, 34.51f), new(5.1f, 34.75f), new(3.84f, 36.03f), new(2.55f, 36.03f), new(1.33f, 36.94f), new(-0.29f, 35.3f), new(-2.27f, 35.55f), new(-3.77f, 34.29f), new(-7f, 34.56f), new(-7.21f, 33.74f), new(-4.77f, 32.65f), new(-4.51f, 31.87f), new(-1.92f, 31.16f), new(-2.33f, 28.51f), new(-2.78f, 28.08f), new(-4.49f, 24.88f), new(-5.53f, 24.19f), new(-4.18f, 21.76f), new(-4.34f, 21.45f), new(-4.67f, 21.61f), new(-4.94f, 22.93f), new(-6.77f, 23.45f), new(-7.25f, 24.4f), new(-9.61f, 25.58f), new(-11.98f, 24.53f), new(-12.99f, 24.53f), new(-14.82f, 25.58f), new(-16.37f, 25.09f), new(-16.37f, 25.72f), new(-15.83f, 25.99f), new(-16.22f, 29.09f), new(-19.68f, 27.06f), new(-21.33f, 27.47f), new(-22.12f, 28.53f), new(-23.75f, 28.53f), new(-25.7f, 29.51f), new(-26.3f, 27.12f), new(-27.2f, 26.68f), new(-29.14f, 24.17f), new(-28.85f, 22.08f), new(-28.18f, 21.2f), new(-28.69f, 19.95f), new(-27.62f, 18.53f), new(-22.04f, 18.53f), new(-21.08f, 17.82f), new(-19.12f, 17.37f), new(-19.69f, 15.42f), new(-18.85f, 15.75f), new(-19.32f, 12.05f), new(-20.79f, 10.88f), new(-19.58f, 9.07f), new(-19.39f, 7.91f), new(-19.96f, 7.15f), new(-20.84f, 6.57f), new(-21.1f, 4.24f), new(-21.82f, 3.53f), new(-24.46f, 3.53f), new(-25.02f, 2.1f), new(-26.87f, 0.79f), new(-26.87f, -0.16f), new(-28.21f, -0.83f), new(-27.08f, -1.95f), new(-26.65f, -4.55f), new(-27.83f, -5.72f), new(-28.15f, -7.33f), new(-27.39f, -8.47f), new(-24.87f, -8.47f), new(-24.87f, -6.42f), new(-23.49f, -5.04f), new(-18.62f, -6.59f), new(-18.62f, -7.31f), new(-19.88f, -8.99f), new(-22.12f, -9.24f), new(-23.7f, -11.08f), new(-26.34f, -12.59f), new(-23.3f, -13.59f), new(-23.18f, -14.24f), new(-25.02f, -15.47f), new(-23.32f, -15.47f), new(-21.62f, -17.17f), new(-21.62f, -21.68f), new(-20.83f, -22.47f), new(-19.26f, -22.47f), new(-19.18f, -22.77f), new(-19.79f, -23.22f), new(-21.68f, -23.22f), new(-21.93f, -23.72f), new(-22.45f, -23.72f), new(-24.18f, -22.33f), new(-24.83f, -25.26f), new(-25.47f, -26.11f), new(-26.34f, -26.88f), new(-20.68f, -32.53f), new(-20.53f, -32.47f), new(-19.15f, -32.47f), new(-16.8f, -29.86f), new(-15.24f, -28.97f), new(-11.07f, -28.97f), new(-10.51f, -29.54f), new(-8.8f, -28.97f), new(-3.82f, -28.97f), new(-3.08f, -29.71f), new(-2.82f, -31.3f), new(-1.45f, -31.98f), new(-1.52f, -32.22f), new(-2.51f, -32.22f), new(-1.89f, -34.7f), new(-0.42f, -33.22f), new(0.26f, -33.22f), new(1.04f, -33.61f), new(2.37f, -35.47f), new(3.32f, -35.47f), new(3.99f, -36.81f)])]));
}
