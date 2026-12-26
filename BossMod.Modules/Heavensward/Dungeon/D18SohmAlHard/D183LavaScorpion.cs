namespace BossMod.Heavensward.Dungeon.D18SohmAlHard.D183LavaScorpion;

public enum OID : uint
{
    Boss = 0x1918,
    ScorpionsTail = 0x12AC,
    ScorpionsClaw = 0x1919,
    Helper = 0x19A,
    Lava = 0x1EA260,
    LavaPuddleSmall = 0x1EA261,
    LavaPuddleMedium = 0x1EA262,
    LavaPuddleLarge = 0x1EA263
}

public enum AID : uint
{
    AutoAttack = 870,

    FlyingPress = 7230,
    VolcanicActivity = 7231,
    DeadlyThrust = 7232,
    RealmShaker = 7233,
    MoltenSilkDonut = 7234,
    MoltenSilkCone1 = 7235,
    MoltenSilkCone2 = 7236,
    Hiss = 7237,
    Borehole = 7238,
    DeadlyThrustTail = 7240
}

public enum SID : uint
{
    Burns = 284
}

public enum IconID : uint
{
    FlyingPress = 23
}

class FlyingPress(BossModule module) : Components.SpreadFromCastTargets(module, AID.FlyingPress, 6f);
class VolcanicActivity(BossModule module) : Components.StandardAOEs(module, AID.VolcanicActivity, 4f);
class DeadlyThrust(BossModule module) : Components.SingleTargetCast(module, AID.DeadlyThrust);
class DeadlyThrustTail(BossModule module) : Components.SingleTargetCast(module, AID.DeadlyThrustTail);
class RealmShaker(BossModule module) : Components.StandardAOEs(module, AID.RealmShaker, 6.6f);
class MoltenSilkDonut(BossModule module) : Components.StandardAOEs(module, AID.MoltenSilkDonut, new AOEShapeDonut(5f, 13.6f));
class MoltenSilkCone(BossModule module) : Components.GroupedAOEs(module, [AID.MoltenSilkCone1, AID.MoltenSilkCone2], new AOEShapeCone(11.6f, 135f.Degrees()));
class ScorpionsTail(BossModule module) : Components.Adds(module, (uint)OID.ScorpionsTail, 1);

class ScorpionsClaw(BossModule module) : Components.Adds(module, (uint)OID.ScorpionsClaw, 2);

class ArenaChange(BossModule module) : BossComponent(module)
{
    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.Lava && state == 0x00020004u && Arena.Bounds != D183LavaScorpion.LavaArena)
            Arena.Bounds = D183LavaScorpion.LavaArena;
    }
}

class LavaPuddleSmall(BossModule module) : Components.Voidzone(module, 4, OID.LavaPuddleSmall, a => a.EventState == 7);

class LavaPuddleMedium(BossModule module) : Components.Voidzone(module, 7, OID.LavaPuddleMedium, a => a.EventState == 7);
class LavaPuddleLarge(BossModule module) : Components.Voidzone(module, 10, OID.LavaPuddleLarge, a => a.EventState == 7);

class D183LavaScorpionStates : StateMachineBuilder
{
    public D183LavaScorpionStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<FlyingPress>()
            .ActivateOnEnter<VolcanicActivity>()
            .ActivateOnEnter<DeadlyThrust>()
            .ActivateOnEnter<DeadlyThrustTail>()
            .ActivateOnEnter<RealmShaker>()
            .ActivateOnEnter<MoltenSilkDonut>()
            .ActivateOnEnter<MoltenSilkCone>()
            .ActivateOnEnter<ScorpionsTail>()
            .ActivateOnEnter<ScorpionsClaw>()
            .ActivateOnEnter<LavaPuddleSmall>()
            .ActivateOnEnter<LavaPuddleMedium>()
            .ActivateOnEnter<LavaPuddleLarge>()
            .ActivateOnEnter<ArenaChange>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 221, NameID = 5531)]
public class D183LavaScorpion(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(131.4f, -278.3f), new(136.9f, -278.3f), new(138.9f, -281.5f), new(143.3f, -284.1f), new(146.9f, -287.3f), new(149.9f, -291f),
        new(152f, -295.1f), new(153.3f, -299.3f), new(153.9f, -305.5f), new(153.6f, -309.5f), new(152f, -315f), new(149.3f, -319.8f), new(147f, -322.6f), new(143f, -326.1f),
        new(138.4f, -328.8f), new(131.4f, -330.7f), new(127.6f, -331f), new(119.7f, -329.8f), new(114f, -326.9f), new(110.5f, -324.1f), new(106f, -318.8f), new(103.8f, -314.4f),
        new(102.4f, -309.5f), new(102.1f, -304.3f), new(102.8f, -299.1f), new(104.5f, -294f), new(107.4f, -289.3f), new(111.1f, -285.4f), new(113.3f, -283.6f), new(120.5f, -279.4f),
        new(123.1f, -278.6f)];
    private static readonly WPos ArenaCenter = new(128, -304.65f);
    private static readonly ArenaBoundsCustom arena = new(28, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));

    private static readonly WDir[] LavaTileShape = [new(-6.03f, 1.20f), new(-3.97f, 2.52f), new(-3.91f, 4.82f), new(-1.77f, 5.21f),
        new(0.19f, 4.91f), new(2.13f, 5.84f), new(2.98f, 5.20f), new(4.02f, 4.71f), new(4.07f, 3.55f), new(4.69f, 2.33f),
        new(5.93f, 1.42f), new(6.38f, 0.08f), new(4.57f, -2.46f), new(3.97f, -4.86f), new(2.06f, -5.84f), new(-0.57f, -5.28f),
        new(-2.25f, -5.40f), new(-4.07f, -4.57f), new(-4.74f, -2.78f), new(-6.21f, -0.92f)];
    private static readonly (WPos Center, bool Inverted)[] LavaOuterTiles = [(new(121.54f, -289.45f), false), (new(131.55f, -292.93f), false),
        (new(141.55f, -296.41f), true), (new(143.53f, -306.94f), false), (new(135.51f, -313.99f), true), (new(127.48f, -321.04f), false),
        (new(117.48f, -317.56f), true), (new(115.50f, -307.03f), false), (new(113.52f, -296.50f), true)];

    private static PolygonClipper.Operand Contour(IEnumerable<WPos> verts) => new(verts.Select(v => v - ArenaCenter));
    private static IEnumerable<WPos> Rect(WPos c, float hw, float hl) => [c + new WDir(-hw, -hl), c + new WDir(hw, -hl), c + new WDir(hw, hl), c + new WDir(-hw, hl)];

    public static readonly ArenaBoundsCustom LavaArena = new(28, new PolygonClipper().UnionAll(
        Contour(LavaOuterTiles.Select(t => t.Center)),
        [.. LavaOuterTiles.Select(t => Contour(LavaTileShape.Select(d => t.Inverted ? t.Center - d : t.Center + d))),
        Contour(Rect(new(113.3f, -301.8f), 1.6f, 0.6f)),
        Contour(Rect(new(143.7f, -301.7f), 1.6f, 0.6f)),
        Contour(CurveApprox.Circle(1.2f, 1 / 90f).Select(d => new WPos(127.2f, -290.5f) + d))]));
}
