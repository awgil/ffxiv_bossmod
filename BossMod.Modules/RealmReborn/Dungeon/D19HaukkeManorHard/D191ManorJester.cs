namespace BossMod.RealmReborn.Dungeon.D19HaukkeManorHard.D191ManorJester;

public enum OID : uint
{
    Boss = 0x96C, // R0.750, x1
    ManorButler = 0x96D, // R0.900, x6, two lie dead at the start, more walk in through the two doors
    ManorSteward = 0x96E, // R1.500, x1, appears dead late in the fight (195s in, 2026-11-29 MCH run), the next Danse Macabre raises it
    DanseMacabre = 0x8EE, // R0.500, x2, casts Danse Macabre
    IcePatch = 0x1E8FBD, // R0.500, EventObj type, left by Icefall
}

public enum AID : uint
{
    AutoAttack = 870, // ManorButler->player, no cast, single-target
    HellSlash = 341, // ManorButler->player, no cast, single-target
    HellSlashSteward = 1711, // ManorSteward->player, no cast, single-target
    NetherBurst = 1699, // ManorSteward->self, no cast, range 50 circle, every ~22-24s
    Blizzard = 967, // Boss->player, 1.0s cast, single-target
    VoidBlizzardIII = 1696, // Boss->player, 3.0s cast, single-target
    VoidBlizzard = 1697, // Boss->player, 2.5s cast, single-target, Slow
    Icefall = 1698, // Boss->location, no cast, range 5 circle, leaves an ice patch
    DanseMacabre = 1612, // DanseMacabre->self, 11.0s cast, range 8+R circle, raises the dead Butlers in it
}

public enum SID : uint
{
    Slow = 9, // Void Blizzard
    Frostbite = 285, // standing in an ice patch
}

class VoidBlizzardIII(BossModule module) : Components.SingleTargetCast(module, AID.VoidBlizzardIII);
class SlowCleanse(BossModule module) : Components.CleanseHint(module, (uint)SID.Slow, hint: "Esuna Slow!");
class IcePatch(BossModule module) : Components.Voidzone(module, 5, (uint)OID.IcePatch);
class DanseMacabre(BossModule module) : Components.CastHint(module, AID.DanseMacabre, "Dead adds get back up: kill the Jester or be ready to re-kill them", true);
class Butlers(BossModule module) : Components.Adds(module, (uint)OID.ManorButler, 1);
class Steward(BossModule module) : Components.Adds(module, (uint)OID.ManorSteward, 1)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveActors.Any())
            hints.Add("Manor Steward up: room-wide Nether Burst every ~23s");
    }
}

class D191ManorJesterStates : StateMachineBuilder
{
    public D191ManorJesterStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Butlers>()
            .ActivateOnEnter<Steward>()
            .ActivateOnEnter<VoidBlizzardIII>()
            .ActivateOnEnter<SlowCleanse>()
            .ActivateOnEnter<IcePatch>()
            .ActivateOnEnter<DanseMacabre>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 19, NameID = 426)]
public class D191ManorJester(ModuleInit init) : BossModule(init, new(-2.4f, 4.4f), new ArenaBoundsRect(21.5f, 15.75f));
