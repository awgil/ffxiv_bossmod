namespace BossMod.Stormblood.Dungeon.D12SwallowsCompass.D122Daidarabotchi;

public enum OID : uint
{
    Boss = 0x21D8, // R12.000, x1
    MudSmall = 0x1EA98A, // R0.500, x0 (spawn during fight), EventObj type
    MudMedium = 0x1EA98B, // R0.500, x0 (spawn during fight), EventObj type
    MudLarge = 0x1EA98C, // R0.500, x0 (spawn during fight), EventObj type
    Helper = 0x18D6 // R0.500, x37, Helper type
}

public enum AID : uint
{
    AutoAttack = 11473, // Boss->player, no cast, single-target
    GreaterPalmRightVisual = 11163, // Boss->self, no cast, single-target
    GreaterPalmLeftVisual = 11164, // Boss->self, no cast, single-target
    GreaterPalmRight = 11165, // Helper->self, 4.5s cast, range 40+R width 20 rect
    GreaterPalmLeft = 11166, // Helper->self, 4.5s cast, range 40+R width 20 rect
    TributaryVisual = 11167, // Boss->self, 4.0s cast, single-target
    Tributary = 11168, // Helper->self, 3.0s cast, range 40+R 30-degree cone
    MirageFirst = 11169, // Helper->location, 4.0s cast, range 4 circle
    MirageRest = 11170, // Helper->location, no cast, range 4 circle
    MythmakerVisual = 11171, // Boss->self, no cast, single-target
    Mythmaker = 11172, // Helper->self, no cast, range 40+R circle
    MountainFalls = 11173 // Helper->player, 5.0s cast, range 8 circle
}

public enum IconID : uint
{
    Mirage = 1, // player
    MountainFalls = 135 // player
}

class GreaterPalm(BossModule module) : Components.GroupedAOEs(module, [AID.GreaterPalmRight, AID.GreaterPalmLeft], new AOEShapeRect(40.5f, 10));
class Tributary(BossModule module) : Components.StandardAOEs(module, AID.Tributary, new AOEShapeCone(40.5f, 15.Degrees()));
class Mirage(BossModule module) : Components.StandardChasingAOEs(module, new AOEShapeCircle(4), AID.MirageFirst, AID.MirageRest, 5, 1, 5);
class MountainFalls(BossModule module) : Components.SpreadFromCastTargets(module, AID.MountainFalls, 8);

class Mythmaker(BossModule module) : Components.RaidwideInstant(module, AID.Mythmaker, 5)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.MythmakerVisual)
            Activation = WorldState.FutureTime(Delay);
    }
}

class MudSmall(BossModule module) : Components.Voidzone(module, 8, OID.MudSmall);
class MudMedium(BossModule module) : Components.Voidzone(module, 11, OID.MudMedium);
class MudLarge(BossModule module) : Components.Voidzone(module, 14, OID.MudLarge);

class D122DaidarabotchiStates : StateMachineBuilder
{
    public D122DaidarabotchiStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<GreaterPalm>()
            .ActivateOnEnter<Tributary>()
            .ActivateOnEnter<Mirage>()
            .ActivateOnEnter<MountainFalls>()
            .ActivateOnEnter<Mythmaker>()
            .ActivateOnEnter<MudSmall>()
            .ActivateOnEnter<MudMedium>()
            .ActivateOnEnter<MudLarge>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 536, NameID = 7202)]
public class D122Daidarabotchi(ModuleInit init) : BossModule(init, new(25.82f, 314.5f), new ArenaBoundsCircle(19.5f));
