namespace BossMod.RealmReborn.Dungeon.D09Cutter.D091MyrmidonPrincess;

public enum OID : uint
{
    Boss = 0x48FB, // R3.000, x1
    MyrmidonMarshal = 0x48FC, // R2.400, spawn during fight; tethers boss and gives it vuln down
    MyrmidonGuard = 0x48FD, // R1.950, spawn during fight
    MyrmidonSoldier = 0x48FE, // R1.050, spawn during fight
    Helper = 0x233C, // R0.500, x1
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/MyrmidonMarshal/MyrmidonGuard/MyrmidonSoldier->player, no cast, single-target
    StoneIIVisual = 44226, // Boss->self, 2.3+0.7s cast, single-target
    StoneII = 44227, // Helper->location, 3.0s cast, range 5 circle
    Silence = 44228, // Boss->player, 5.0s cast, single-target, interruptible
    MandibleBite = 44229, // Boss->self, 2.5s cast, range 6+R 90-degree cone
    Protection = 44230, // MyrmidonMarshal->Boss, no cast, single-target
    TrapJaws = 44231, // MyrmidonSoldier/MyrmidonGuard->player, no cast, single-target
}

public enum SID : uint
{
    VulnerabilityDown = 350, // MyrmidonMarshal->Boss, extra=0x0
}

public enum TetherID : uint
{
    Protection = 345, // MyrmidonMarshal->Boss
}

class StoneII(BossModule module) : Components.StandardAOEs(module, AID.StoneII, 5);
class Silence(BossModule module) : Components.CastInterruptHint(module, AID.Silence);
class MandibleBite(BossModule module) : Components.StandardAOEs(module, AID.MandibleBite, new AOEShapeCone(9, 45.Degrees()));

// same order the AI uses: the Marshal shields her (tether and Vulnerability Down), so he goes first, then the other myrmidons
class KillOrder(BossModule module) : BossComponent(module)
{
    private bool Up(OID oid) => Module.Enemies(oid).Any(e => e.IsTargetable && !e.IsDead);

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Up(OID.MyrmidonMarshal))
            hints.Add("Target the Myrmidon Marshal first!");
        else if (Up(OID.MyrmidonGuard) || Up(OID.MyrmidonSoldier))
            hints.Add("Target the Myrmidon adds, then the Princess");
    }
}

class D091MyrmidonPrincessStates : StateMachineBuilder
{
    public D091MyrmidonPrincessStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<StoneII>()
            .ActivateOnEnter<Silence>()
            .ActivateOnEnter<MandibleBite>()
            .ActivateOnEnter<KillOrder>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 12, NameID = 1585)]
public class D091MyrmidonPrincess(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    // vnavmesh floor (inflated 0.5y to the wall) with its six rock pillars, closed across the north corridor mouth
    private static readonly WPos ArenaCenter = new(-25, 201);
    private static readonly ArenaBoundsCustom ArenaShape = new(51, new([new RelPolygonWithHoles([new(-20.03f, -36.73f), new(-19.25f, -35.96f), new(-19.25f, -32.57f), new(-21.78f, -29.76f), new(-22f, -28.7f), new(-22f, -26.95f), new(-20.42f, -28.52f), new(-19.31f, -31.03f), new(-16.25f, -30.81f), new(-16.25f, -32f), new(-13.7f, -32f), new(-13.25f, -32.45f), new(-13.25f, -33.5f), new(-10.24f, -33.5f), new(-9.5f, -34.42f), new(-9.5f, -35.54f), new(-10.61f, -36.65f), new(-10.14f, -37.58f), new(-9f, -38.44f), new(-7.66f, -38.97f), new(-4.07f, -40f), new(-0.89f, -40f), new(2.82f, -38.26f), new(4.88f, -38.56f), new(5.21f, -37.21f), new(5.96f, -36.28f), new(11.52f, -36.97f), new(13.23f, -38.69f), new(14.96f, -39.26f), new(19.79f, -38.46f), new(21.75f, -35.66f), new(21.75f, -32.41f), new(22f, -32.02f), new(24.86f, -32.24f), new(25.51f, -32.57f), new(28.21f, -31.07f), new(28.96f, -25.56f), new(31.09f, -24.38f), new(32.49f, -22.43f), new(32.75f, -18.46f), new(32.05f, -15.18f), new(35.15f, -12.57f), new(35.76f, -11.34f), new(35.51f, -9.11f), new(36.04f, -8.25f), new(36.64f, -8.25f), new(38.5f, -0.54f), new(38.24f, 2.64f), new(36.99f, 5.13f), new(36.76f, 7.65f), new(37.25f, 8.63f), new(37.25f, 12.18f), new(35.75f, 13.93f), new(35.75f, 14.36f), new(37f, 16.36f), new(37f, 18.04f), new(37.52f, 18.56f), new(37.2f, 21.75f), new(34.2f, 21.75f), new(33.5f, 22.45f), new(33.5f, 24.75f), new(30.56f, 24.75f), new(31.02f, 28.07f), new(30.15f, 30.08f), new(28.16f, 31.5f), new(25.05f, 31.5f), new(24.05f, 31.69f), new(22.87f, 33.59f), new(20.68f, 35.24f), new(17f, 35.5f), new(13.43f, 35.26f), new(12.91f, 35.78f), new(12.13f, 37.09f), new(10.17f, 38.49f), new(6.6f, 38.74f), new(1.11f, 40.99f), new(-3.58f, 41.26f), new(-7.11f, 39.9f), new(-7.31f, 39.5f), new(-12.84f, 40.27f), new(-16.28f, 38.43f), new(-16.65f, 39.16f), new(-18.25f, 39.69f), new(-18.25f, 38.02f), new(-18.94f, 37.56f), new(-19.39f, 35.75f), new(-21.58f, 35.75f), new(-22.55f, 36.52f), new(-22.85f, 37.7f), new(-25.61f, 38.05f), new(-26.52f, 34.99f), new(-26.05f, 33.58f), new(-26.23f, 33.3f), new(-29.89f, 33.77f), new(-32.99f, 31.51f), new(-33.23f, 26.99f), new(-36.73f, 23.99f), new(-37f, 20.24f), new(-36.53f, 16.24f), new(-39.7f, 13.52f), new(-40.68f, 9.34f), new(-41.25f, 9.06f), new(-41.25f, 7.35f), new(-42.5f, 4.1f), new(-42.75f, -1.08f), new(-40.75f, -6.07f), new(-41.01f, -10.88f), new(-39.82f, -12.75f), new(-40.74f, -14.34f), new(-41.26f, -19.08f), new(-39.63f, -22.61f), new(-36.35f, -24.38f), new(-36.06f, -24.81f), new(-37.01f, -27.18f), new(-36.48f, -33.03f), new(-35.63f, -33.59f), new(-34.89f, -35.08f), new(-32.91f, -36.5f), new(-30.65f, -36.5f), new(-29.15f, -35.85f), new(3.89f, 19.42f), new(3.18f, 21.79f), new(0.03f, 24.37f), new(-1.44f, 23.39f), new(-0.91f, 22.6f), new(-1.6f, 22.87f), new(-1.86f, 23.67f), new(-3.24f, 24.01f), new(-4.73f, 23.71f), new(-6.67f, 22.01f), new(-10.05f, 22.26f), new(-11.55f, 21.82f), new(-12.73f, 23.39f), new(-12.44f, 26.5f), new(-11.06f, 26.5f), new(-10.78f, 25.94f), new(-7.75f, 26.44f), new(-7.75f, 25.58f), new(-5.98f, 25.28f), new(-5.37f, 24.66f), new(-3.91f, 25.25f), new(0.42f, 25.25f), new(0.69f, 26.9f), new(3.61f, 28.25f), new(5.72f, 28.49f), new(7.76f, 28.03f), new(7.98f, 27.81f), new(7.76f, 25.21f), new(7.53f, 24.98f), new(5.02f, 24.73f), new(4.05f, 23.75f), new(2.44f, 23.75f), new(3.32f, 21.99f), new(4.3f, 20.68f), new(5.17f, 20.89f), new(4.27f, 19.32f), new(22.92f, 16.5f), new(20.75f, 16.5f), new(20.21f, 17.21f), new(19.2f, 22.04f), new(16.32f, 24.12f), new(15.5f, 24.95f), new(15.5f, 25.35f), new(16.34f, 25.57f), new(16.92f, 26.73f), new(17.53f, 27.55f), new(18.1f, 27.69f), new(18.83f, 26.96f), new(20.77f, 22.85f), new(21.84f, 19.4f), new(23.73f, 18.45f), new(25.85f, 19.19f), new(26.01f, 19.03f), new(26.22f, 16.73f), new(25.5f, 16.19f), new(23.87f, 15.78f), new(22.22f, -9.17f), new(21.98f, -6.52f), new(20.75f, -5.29f), new(20.75f, -4.04f), new(20.09f, -3.39f), new(21f, -1.36f), new(21f, 2.66f), new(19.08f, 5.29f), new(19.51f, 6.15f), new(19.26f, 10f), new(20.66f, 11f), new(23.61f, 11f), new(23.25f, 9.55f), new(23.48f, 5.41f), new(22.24f, 3.91f), new(22.49f, 0.55f), new(21.48f, -3.53f), new(23.22f, -8.03f), new(23.03f, -8.79f), new(22.6f, -9.36f), new(-24.37f, -5.56f), new(-27.41f, -5.05f), new(-27.7f, -4.47f), new(-26.75f, -2.1f), new(-26.75f, 2.63f), new(-28.61f, 3.16f), new(-30f, 7.08f), new(-30f, 9f), new(-29.79f, 10.44f), new(-29.34f, 10.75f), new(-27.37f, 10.75f), new(-26.68f, 10.4f), new(-26.25f, 8.43f), new(-26.25f, 7.48f), new(-24.47f, 6.3f), new(-24f, 6.14f), new(-24f, 4.91f), new(-25.24f, 3.18f), new(-25.51f, -0.86f), new(-23.1f, -5.4f), new(-23.95f, -6.25f), new(-24.14f, -6.25f), new(-10.92f, -24.71f), new(-11.73f, -24.91f), new(-11.75f, -23.91f), new(-11.4f, -23.39f), new(-8.25f, -22.08f), new(-8.25f, -20.18f), new(-9.12f, -16.98f), new(-15.33f, -17.26f), new(-16.31f, -19.46f), new(-18.81f, -19.24f), new(-20.04f, -19.65f), new(-20.53f, -18.93f), new(-21.47f, -19.16f), new(-20.65f, -15.35f), new(-19.84f, -15.76f), new(-17.81f, -15.51f), new(-14.61f, -17f), new(-12.19f, -17f), new(-11.97f, -16.56f), new(-10.72f, -16.82f), new(-10.39f, -16.16f), new(-8.38f, -15.56f), new(-7.98f, -15.97f), new(-7.47f, -20.52f), new(-4.17f, -23.05f), new(-3.5f, -24.83f), new(-4.28f, -25.81f), new(-7.66f, -26.71f), new(13.48f, -27.31f), new(13.26f, -25.06f), new(13.77f, -23.81f), new(13.52f, -22.38f), new(14f, -21.75f), new(15.83f, -21.75f), new(19.31f, -20.68f), new(21.37f, -17.82f), new(21.95f, -17.25f), new(22.57f, -17.25f), new(24.85f, -19.3f), new(23.46f, -21.06f), new(20.95f, -21.82f), new(20.21f, -22.79f), new(16.98f, -23.29f), new(15.67f, -24.92f), new(16.44f, -26.73f), new(16.15f, -27.33f), new(13.94f, -27.93f)], [120, 156, 176, 196, 218, 246])]));

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.MyrmidonMarshal), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.MyrmidonGuard), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.MyrmidonSoldier), ArenaColor.Enemy);
    }

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = (OID)e.Actor.OID switch
            {
                OID.MyrmidonMarshal => 2,
                OID.MyrmidonGuard or OID.MyrmidonSoldier => 1,
                OID.Boss => 0,
                _ => e.Priority
            };
        }
    }
}
