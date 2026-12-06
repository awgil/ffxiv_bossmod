namespace BossMod.RealmReborn.Dungeon.D12AurumVale.D121Locksmith;

public enum OID : uint
{
    Locksmith = 0x4B0C, // R4.0
    MorbolFruit1 = 0x1E8ED9, // R0.5
    MorbolFruit2 = 0x1E8ED7, // R0.5
    MorbolFruit3 = 0x1E8ED8, // R0.5
    MorbolFruit4 = 0x1E878A // R0.5
}

public enum AID : uint
{
    AutoAttack = 1350, // Locksmith->player, no cast, single-target

    HundredLashings = 45742, // Locksmith->player, 5.0s cast, single-target
    GoldRush = 45214, // Locksmith->self, no cast, range 80+R circle
    GoldDust = 45741 // Locksmith->location, 3.5s cast, range 8 circle
}

public enum SID : uint
{
    GoldLung = 302 // Boss->player, extra=0x1/0x2/0x3/0x4
}

class HundredLashings(BossModule module) : Components.SingleTargetDelayableCast(module, AID.HundredLashings);

class GoldDust(BossModule module) : Components.StandardAOEs(module, AID.GoldDust, 8f);

class MorbolFruit(BossModule module) : MorbolFruitCleanse(module, (uint)SID.GoldLung, [(uint)OID.MorbolFruit1, (uint)OID.MorbolFruit2, (uint)OID.MorbolFruit3, (uint)OID.MorbolFruit4], "Gold Lung");

class D121LocksmithStates : StateMachineBuilder
{
    public D121LocksmithStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<HundredLashings>()
            .ActivateOnEnter<GoldDust>()
            .ActivateOnEnter<MorbolFruit>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", PrimaryActorOID = (uint)OID.Locksmith, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 5, NameID = 1534)]
public class D121Locksmith(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(36.69f, 6f);
    private static readonly ArenaBoundsCustom ArenaShape = new(41, new([new RelPolygonWithHoles([new(3.3f, -30.75f), new(6.87f, -30.75f), new(7.14f, -30.19f), new(9.81f, -29.66f), new(9.81f, -28.8f), new(10.2f, -28.61f), new(11.19f, -26.11f), new(12.63f, -25.4f), new(15.33f, -22.18f), new(18.31f, -21.38f), new(18.31f, -20.5f), new(20.95f, -18.58f), new(21.91f, -16.65f), new(23.02f, -16.29f), new(22.26f, -14.78f), new(21.31f, -12.16f), new(21.31f, -9.75f), new(21.52f, -8.23f), new(22.19f, -7.56f), new(22.48f, 0.92f), new(22.29f, 0.96f), new(20.54f, 3.18f), new(20.28f, 5.82f), new(19.94f, 5.99f), new(20.36f, 7.02f), new(19.93f, 7.88f), new(15.4f, 9.89f), new(13.84f, 12.5f), new(13.01f, 12.5f), new(11.56f, 13.95f), new(11.56f, 14.75f), new(10.61f, 15.46f), new(10.92f, 17f), new(9.06f, 17f), new(8.56f, 17.66f), new(8.56f, 19.03f), new(7.27f, 19.8f), new(7.08f, 21.32f), new(8.52f, 22.75f), new(7.59f, 23.66f), new(8.09f, 26.36f), new(7.39f, 27.41f), new(3.14f, 28.91f), new(2.35f, 30.08f), new(2.98f, 32.16f), new(4.89f, 33.25f), new(4.36f, 35.37f), new(1.71f, 33.3f), new(-1.76f, 34.37f), new(-2.32f, 32.67f), new(-3.96f, 32.26f), new(-6.45f, 32.76f), new(-7.29f, 32.55f), new(-8.02f, 33.29f), new(-9.59f, 33.01f), new(-9.77f, 33.11f), new(-10.45f, 27.48f), new(-15.8f, 28.13f), new(-15.74f, 28.61f), new(-17.19f, 28.45f), new(-17.19f, 26.8f), new(-17.92f, 26.44f), new(-16.19f, 23.84f), new(-16.19f, 22.08f), new(-16.36f, 21.4f), new(-21.75f, 20.2f), new(-23.3f, 17.71f), new(-22.23f, 16.38f), new(-22.95f, 13.77f), new(-21.69f, 7.71f), new(-21.95f, 2.8f), new(-20.44f, 1.29f), new(-20.44f, -1.11f), new(-18.88f, -1.62f), new(-18.65f, -3.06f), new(-17.44f, -3.78f), new(-17.44f, -4.64f), new(-15.44f, -5.14f), new(-15.44f, -5.88f), new(-15.86f, -6.72f), new(-14.59f, -7.35f), new(-14.19f, -8.54f), new(-14.41f, -11.18f), new(-14.89f, -11.42f), new(-15.2f, -13.25f), new(-14.69f, -16.5f), new(-14.92f, -19.46f), new(-17.33f, -21f), new(-18.71f, -21f), new(-19.96f, -22.88f), new(-19.64f, -25.13f), new(-18.02f, -25.66f), new(-17.44f, -26.64f), new(-17.44f, -27.56f), new(-18.73f, -29.07f), new(-19.69f, -29.39f), new(-19.69f, -31.64f), new(-17.19f, -32.24f), new(2.08f, -32.33f)])]));
}
