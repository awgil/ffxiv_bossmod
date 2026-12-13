namespace BossMod.RealmReborn.Dungeon.D12AurumVale.D123MisersMistress;

public enum OID : uint
{
    MisersMistress = 0x4B0E, // R3.85
    MorbolFruit1 = 0x1E8EE3, // R0.5
    MorbolFruit2 = 0x1E8EE1, // R0.5
    MorbolFruit3 = 0x1E8EDE, // R0.5
    MorbolFruit4 = 0x1E8EDF, // R0.5
    MorbolFruit5 = 0x1E8EE0, // R0.5
    MorbolFruit6 = 0x1E8EE2, // R0.5
    MorbolFruit = 0x4B10, // R0.6-1.8
    MorbolSeedling = 0x4B0F, // R0.9
}

public enum AID : uint
{
    AutoAttack1 = 1350, // MisersMistress->player, no cast, single-target
    AutoAttack2 = 1041, // MorbolSeedling->player, no cast, single-target

    VineProbe = 45997, // MisersMistress->player, 5.0s cast, single-target
    BadBreath = 45996, // MisersMistress->self, 4.0s cast, range 12+R 120-degree cone
    BurrBurrow = 45998, // MisersMistress->self, 3.0s cast, ???
    HookedBurrs = 45999, // MisersMistress->player, no cast, single-target
    Sow = 46000, // MisersMistress->self, 3.0s cast, single-target
    Germinate = 46001 // MorbolFruit->self, 15.0s cast, single-target
}

public enum SID : uint
{
    Burrs = 303 // Boss->player, extra=0x1/0x2/0x3
}

class BurrBurrow(BossModule module) : Components.RaidwideCast(module, AID.BurrBurrow);

class VineProbe(BossModule module) : Components.SingleTargetDelayableCast(module, AID.VineProbe);

class BadBreath(BossModule module) : Components.StandardAOEs(module, AID.BadBreath, new AOEShapeCone(15.85f, 60f.Degrees()));

class MorbolFruit(BossModule module) : MorbolFruitCleanse(module, (uint)SID.Burrs, [(uint)OID.MorbolFruit1, (uint)OID.MorbolFruit2, (uint)OID.MorbolFruit3, (uint)OID.MorbolFruit4, (uint)OID.MorbolFruit5, (uint)OID.MorbolFruit6], "Burrs");

class D123MisersMistressStates : StateMachineBuilder
{
    public D123MisersMistressStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BurrBurrow>()
            .ActivateOnEnter<VineProbe>()
            .ActivateOnEnter<BadBreath>()
            .ActivateOnEnter<MorbolFruit>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", PrimaryActorOID = (uint)OID.MisersMistress, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 5, NameID = 1532)]
public class D123MisersMistress(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-399.84f, -126.05f);
    private static readonly ArenaBoundsCustom ArenaShape = new(36, new([new RelPolygonWithHoles([new(9.09f, -18.06f), new(9.09f, -16.72f), new(10.29f, -15.92f), new(13.83f, -15.42f), new(14.5f, -14.73f), new(15.96f, -14.98f), new(17.75f, -13.7f), new(19.95f, -13.7f), new(21.49f, -14.63f), new(30.07f, -10.6f), new(30.1f, -10.65f), new(30.59f, -10.16f), new(30.59f, -8.7f), new(29.2f, -8.7f), new(28.75f, -7.35f), new(28.34f, -7.14f), new(28.34f, -5.89f), new(27.88f, -5.66f), new(28.1f, -3.89f), new(27.36f, -1.92f), new(27.69f, -0.62f), new(25.17f, 0.21f), new(24.61f, 1.05f), new(23.61f, 1.05f), new(22.88f, 2.13f), new(23.5f, 4.19f), new(25.02f, 4.96f), new(25.44f, 6.63f), new(23.84f, 7.16f), new(23.2f, 5.9f), new(22.25f, 5.33f), new(19.82f, 6f), new(19.34f, 6.32f), new(19.34f, 7.48f), new(18.34f, 8.72f), new(18.34f, 10.44f), new(15.8f, 11.07f), new(14.09f, 10.39f), new(14.09f, 8.74f), new(12.61f, 7.05f), new(10.54f, 7.05f), new(9.84f, 7.75f), new(9.84f, 8.8f), new(8.84f, 9.55f), new(8.84f, 10.61f), new(8.52f, 11.91f), new(3.94f, 13.93f), new(2.46f, 16.66f), new(0.01f, 18.13f), new(-0.78f, 21.05f), new(-1.66f, 21.05f), new(-2.41f, 22.05f), new(-8.6f, 22.05f), new(-8.89f, 19.73f), new(-10.19f, 17.99f), new(-12.96f, 17.3f), new(-21.94f, 18.05f), new(-24.59f, 17.52f), new(-26.7f, 16.32f), new(-26.44f, 14.29f), new(-27.28f, 13.74f), new(-26.48f, 11.88f), new(-27.63f, 10.52f), new(-27.85f, 9.35f), new(-29.3f, 8.39f), new(-30.27f, 6.45f), new(-28.11f, 4.3f), new(-27.91f, 2.75f), new(-29.37f, 1.3f), new(-28.41f, 0.34f), new(-28.41f, -0.55f), new(-29.26f, -1.98f), new(-28.2f, -3.39f), new(-26.12f, -3.91f), new(-24.84f, -4.95f), new(-23.93f, -4.95f), new(-23.2f, -6.03f), new(-23.83f, -8.11f), new(-25.74f, -9.2f), new(-25.21f, -11.32f), new(-22.57f, -9.26f), new(-19.75f, -10.26f), new(-20.34f, -12.6f), new(-21.49f, -13.18f), new(-21.04f, -15f), new(-16.4f, -14.42f), new(-15.4f, -13.18f), new(-12.54f, -12.96f), new(-9.9f, -14.89f), new(-7.24f, -15.89f), new(-6.92f, -13.34f), new(-6.35f, -12.2f), new(-3.91f, -12.2f), new(-2.47f, -12.4f), new(-1.16f, -14.6f), new(-1.16f, -15.91f), new(0.97f, -18.04f), new(2.68f, -17.35f), new(4.15f, -14.89f), new(4.97f, -14.73f), new(6.16f, -15.52f), new(6.63f, -17.18f), new(7.66f, -18.54f)])]));
    private static readonly DistFn SludgeBand = ShapeDistance.Intersection([BandInsideEdge(ShapeDistance.Polygon(ArenaCenter, default, ArenaShape.Poly)),
        ShapeDistance.Rect(new WPos(-415, -136), new WDir(1, 0), 25, 25, 14)]);
    private static DistFn BandInsideEdge(DistFn edge) => new(p => -edge.Call(p) - 1);

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        hints.AddForbiddenZone(SludgeBand);

        var count = hints.PotentialTargets.Count;
        for (var i = 0; i < count; ++i)
        {
            var e = hints.PotentialTargets[i];
            e.Priority = e.Actor.OID switch
            {
                (uint)OID.MorbolFruit => 2,
                (uint)OID.MorbolSeedling => 1,
                _ => 0
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.MorbolFruit), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.MorbolSeedling), ArenaColor.Enemy);
    }
}
