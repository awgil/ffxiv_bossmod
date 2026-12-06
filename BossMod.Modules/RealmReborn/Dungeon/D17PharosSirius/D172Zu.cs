namespace BossMod.RealmReborn.Dungeon.D17PharosSirius.D172Zu;

public enum OID : uint
{
    Boss = 0x8F4, // R3.600, x1
    ZuCockerel = 0x8F5, // R0.400, hatches from a spotted egg
    ZuPullet = 0x8F6, // R0.400, hatches from an egg
    ZuEggSpotted = 0x8F7, // R2.000, x10
    ZuEgg = 0x8F8, // R2.000, x6
    GlowingEgg = 0x8FA, // R0.500
}

public enum AID : uint
{
    FrontalCleave = 1488, // Boss->players, no cast, range 9+R cone, auto-attack
    FlyingFrenzy = 1489, // Boss->player, no cast, range 6 circle
    CausticVomit = 1490, // ZuCockerel->player, no cast, single-target
    BreathWing = 1491, // Boss->self, 2.5s cast, range 50 circle
    Climb = 1493, // Boss->self, no cast, single-target, flies up untargetable
    SonicStorm = 1494, // Boss->location, 1.2s cast, range 6 circle
    Alight = 1495, // Boss->self, no cast, single-target, lands
    AutoAttackHatchling = 1496, // ZuPullet/ZuCockerel->player, no cast, range 9+R cone
    SonicBoom = 1497, // Boss->player, no cast, single-target
    BreathWingPullet = 1543, // ZuPullet->self, 2.5s cast, range 50 circle
    BroodRage = 1544, // ZuEgg/ZuEggSpotted->Boss, no cast, single-target, a killed egg enrages him
    Hatch = 1545, // ZuEgg/ZuEggSpotted->self, 15.0s cast, single-target
}

public enum SID : uint
{
    Windburn = 235,
    BroodRage = 372, // more than one egg killed
    Hover = 412, // flying, untargetable
}

public enum TetherID : uint
{
    Hatchling = 6, // ZuCockerel->player
}

class BreathWing(BossModule module) : Components.RaidwideCast(module, AID.BreathWing);
class BreathWingPullet(BossModule module) : Components.RaidwideCast(module, AID.BreathWingPullet);
class SonicStorm(BossModule module) : Components.StandardAOEs(module, AID.SonicStorm, 6);
class FrontalCleave(BossModule module) : Components.Cleave(module, AID.FrontalCleave, new AOEShapeCone(12.6f, 45.Degrees()));
class Hatchlings(BossModule module) : Components.AddsMulti(module, [(uint)OID.ZuCockerel, (uint)OID.ZuPullet], 1);

class Eggs(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
            if ((OID)e.Actor.OID is OID.ZuEgg or OID.ZuEggSpotted)
                e.Priority = AIHints.Enemy.PriorityForbidden;
    }
}

class D172ZuStates : StateMachineBuilder
{
    public D172ZuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BreathWing>()
            .ActivateOnEnter<BreathWingPullet>()
            .ActivateOnEnter<SonicStorm>()
            .ActivateOnEnter<FrontalCleave>()
            .ActivateOnEnter<Hatchlings>()
            .ActivateOnEnter<Eggs>();
    }
}

[ModuleInfo(Contributors = "wen & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 17, NameID = 2261)]
public class D172Zu(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsCircle(20.5f));
