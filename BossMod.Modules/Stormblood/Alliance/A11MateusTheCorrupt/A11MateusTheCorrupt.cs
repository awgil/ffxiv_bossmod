namespace BossMod.Stormblood.Alliance.A11MateusTheCorrupt;

public enum OID : uint
{
    Boss = 0x1F9B, // R4.500, x1
    Helper = 0x18D6, // R0.500, x16 (spawn during fight)
    IceAzer = 0x1F9C, // R1.040, x0 (spawn during fight)
    Totema = 0x1F9D, // R1.000, x0 (spawn during fight)
    BlizzardIII = 0x1FA0, // R1.500, x0 (spawn during fight)
    AquaSphere = 0x1F9F, // R1.800, x0 (spawn during fight)
    AquaBubble = 0x1F9E, // R1.000, x0 (spawn during fight)
    IceSlave = 0x2062, // R1.000, x0 (spawn during fight)
    BlizzardIV = 0x1FA4, // R0.700, x0 (spawn during fight)
    Icicle = 0x1FA2, // R1.000, x0 (spawn during fight)
    FlumeToad = 0x1FA1, // R1.920, x0 (spawn during fight)

    Froth = 0x1FA3, // R1.400
}

public enum AID : uint
{
    AutoAttack = 872, // Boss/2062/1FA1->player, no cast, single-target
    Blizzard = 9784, // 1F9C->player, 1.0s cast, single-target
    FlashFreeze = 9799, // Boss->self, no cast, range 12+R 120?-degree cone
    HypothermalCombustion = 9785, // 1F9C->self, 5.0s cast, range 8+R circle
    Unbind = 9779, // Boss->self, 5.0s cast, single-target
    Unk1 = 10004, // 1F9D->self, no cast, single-target
    Unk2 = 9890, // Boss->self, no cast, single-target
    DreadTide = 10046, // 1F9E->self, no cast, range 4 circle
    BallOfIce = 9780, // 18D6->self, no cast, range 2 circle
    FreezeVisual = 9783, // 18D6->self, no cast, single-target
    DarkBlizzardIII = 10045, // 2062->players, 3.0s cast, range 5 circle, player-targeted aoe (spread)
    Rebind = 9781, // Boss->self, 5.0s cast, single-target
    IceMaidenRevert = 9782, // 1F9D->Boss, no cast, single-target
    Dualcast = 9788, // Boss->self, 5.0s cast, single-target
    IceSummonVisual = 9787, // Boss->self, no cast, single-target, ff12 blizzaja ice summoning animation
    BlizzardIVCast = 9789, // Boss->self, 10.0s cast, single-target
    BlizzardIVProximity = 9790, // 1FA4->location, 10.0s cast, range 100 circle
    Froth = 9791, // 1FA1->self, no cast, single-target
    TheWhiteWhisper = 10030, // 1FA0->self, 15.0s cast, single-target
    Snowpierce = 9792, // 1FA2->player, 10.0s cast, width 3 rect charge
}

public enum SID : uint
{
    Sleep = 3, // 1F9C->player, extra=0x0
    Heavy = 1141, // none->1F9D, extra=0x4
    Drenched = 1427, // 1F9E->player, extra=0x0
    DeepFreeze = 3480, // 18D6->player, extra=0x0
    Dualcast = 1378, // Boss->18D6/Boss, extra=0x0
    Breathless = 1429, // none->player, extra=0x1/0x2/0x3/0x4/0x5/0x6/0x7/0x8/0x9
}

public enum TetherID : uint
{
    IceTether = 8, // player->1FA0
}

class IceAzer(BossModule module) : Components.Adds(module, (uint)OID.IceAzer, 1, true);
class FlashFreeze(BossModule module) : Components.Cleave(module, AID.FlashFreeze, new AOEShapeCone(16.5f, 60.Degrees()), activeWhileCasting: false);
class HypothermalCombustion(BossModule module) : Components.StandardAOEs(module, AID.HypothermalCombustion, 9.04f);
class AquaSphere(BossModule module) : Components.Adds(module, (uint)OID.AquaSphere, 1);
class IceSlave(BossModule module) : Components.Adds(module, (uint)OID.IceSlave, 1, true);
class DarkBlizzardIII(BossModule module) : Components.SpreadFromCastTargets(module, AID.DarkBlizzardIII, 5);
class BlizzardIII(BossModule module) : Components.Adds(module, (uint)OID.BlizzardIII, 1, true);
class BlizzardIV(BossModule module) : Components.ProximityAOEs(module, AID.BlizzardIVProximity, 15);
class FlumeToad(BossModule module) : Components.Adds(module, (uint)OID.FlumeToad, 1, true);

class Froth(BossModule module) : Components.GenericAOEs(module)
{
    readonly List<Actor> Bubbles = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (actor.FindStatus(SID.Breathless) == null)
            yield break;

        foreach (var b in Bubbles)
            yield return new(new AOEShapeCircle(1.9f), b.Position, default, WorldState.FutureTime(3), Inverted: true);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.FindStatus(SID.Breathless) == null)
            return;

        var safety = ShapeDistance.Union([.. Bubbles.Select(d => ShapeDistance.Circle(d.Position, 1.9f))]).Inverted();
        hints.AddForbiddenZone(safety, WorldState.FutureTime(3));
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Froth)
            Bubbles.Add(actor);
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.Froth)
            Bubbles.Remove(actor);
    }
}

class Snowpierce(BossModule module) : Components.BaitAwayChargeCast(module, AID.Snowpierce, 1.5f);

class A11MateusTheCorruptStates : StateMachineBuilder
{
    public A11MateusTheCorruptStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<IceAzer>()
            .ActivateOnEnter<FlashFreeze>()
            .ActivateOnEnter<HypothermalCombustion>()
            .ActivateOnEnter<AquaSphere>()
            .ActivateOnEnter<IceSlave>()
            .ActivateOnEnter<DarkBlizzardIII>()
            .ActivateOnEnter<BlizzardIII>()
            .ActivateOnEnter<BlizzardIV>()
            .ActivateOnEnter<FlumeToad>()
            .ActivateOnEnter<Froth>()
            .ActivateOnEnter<Snowpierce>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 281, NameID = 6929)]
public class A11MateusTheCorrupt(ModuleInit init) : BossModule(init, new(-320, 240), new ArenaBoundsSquare(29.5f));

