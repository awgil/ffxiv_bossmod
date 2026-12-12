#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A11Cetus;

public enum OID : uint
{
    Boss = 0x13F7, // R8.000, x1
    _Gen_Hybodus = 0x13F8, // R3.300, x0 (spawn during fight)
    _Gen_HybodusPup = 0x13F9, // R1.950, x0 (spawn during fight)
    _Gen_Hydrocore = 0x13FA, // R2.400, x0 (spawn during fight)
    _Gen_Cetus = 0x13FB, // R0.500, x4, mixed types
    _Gen_ = 0x1401, // R8.000, x1
    _Gen_Hydrosphere = 0xEEE, // R1.600, x0 (spawn during fight)
    _Gen_1 = 0xEEF, // R1.000, x1

    ImmersionPuddle = 0x1E9E3D,
}

public enum AID : uint
{
    _AutoAttack_Attack = 872, // Boss->player, no cast, single-target
    _Weaponskill_Hydrocannon = 5155, // Boss->self, no cast, range 22+R width 6 rect
    _Weaponskill_ElectricSwipe = 5156, // Boss->self, 2.5s cast, range 17+R 60-degree cone
    _Weaponskill_BodySlam = 5158, // Boss->location, 4.0s cast, range 10 circle
    _Weaponskill_Immersion = 5159, // Boss->self, 3.0s cast, range 80+R circle
    _Ability_Symbiosis = 5157, // Boss->self, 2.0s cast, single-target
    _AutoAttack_Attack1 = 870, // 13F8->player, no cast, single-target
    _Weaponskill_Hydrobomb = 5162, // 13FB->self, no cast, range 10 circle
    _Weaponskill_Jaws = 5165, // 13F8->player, no cast, single-target
    _Weaponskill_ElectricWhorl = 5161, // Boss->self, 4.0s cast, range 60 circle
    _Weaponskill_FeedingCall = 5163, // Boss->self, no cast, range 80 ???
    _Weaponskill_FeedingCall1 = 5164, // 13FB->self, no cast, range 80 ???
    _Weaponskill_FeedingCall2 = 5395, // 13FB->self, no cast, range 80 ???
    _Spell_Water = 5168, // 13FA->player, 1.0s cast, single-target
    _Weaponskill_Expulsion = 5160, // Boss->self, 3.0s cast, range 6+R circle
    _Weaponskill_BiteAndRun = 5166, // 13F9->player, 15.0s cast, width 5 rect charge
}

public enum SID : uint
{
    _Gen_Paralysis = 17, // Boss->player, extra=0x0
    _Gen_Dropsy = 272, // none->player, extra=0x0
    _Gen_Hover = 412, // none->13FB/Boss, extra=0x0
    _Gen_Electrocution = 271, // Boss->player, extra=0x0
    _Gen_Stun = 149, // none->player, extra=0x0
    _Gen_Dropsy1 = 531, // none->player, extra=0x1/0x2
    _Gen_Throttle = 938, // none->player, extra=0x0
    _Gen_VulnerabilityDown = 406, // none->13FA, extra=0x4/0x3/0x2
    _Gen_Windburn = 269, // Boss->player, extra=0x0
    _Gen_Stun1 = 2, // Boss->player, extra=0x0

}

public enum IconID : uint
{
    _Gen_Icon_bahamut_wyvn_glider_target_02tm = 20, // player->self
}

class Hydrocannon(BossModule module) : Components.Cleave(module, AID._Weaponskill_Hydrocannon, new AOEShapeRect(30, 3), activeWhileCasting: false);
class ElectricSwipe(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_ElectricSwipe, new AOEShapeCone(25, 30.Degrees()));
class Paralysis(BossModule module) : Components.CleanseHint(module, (uint)SID._Gen_Paralysis, hint: "Cleanse paralysis!");
class BodySlam(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_BodySlam, 10);
class Immersion(BossModule module) : Components.RaidwideCast(module, AID._Weaponskill_Immersion);
class ImmersionPuddle(BossModule module) : Components.Voidzone(module, 3, OID.ImmersionPuddle, activationDelay: 5.6f);
class Hybodus(BossModule module) : Components.Adds(module, (uint)OID._Gen_Hybodus, forbidDots: true);
class HybodusPup(BossModule module) : Components.Adds(module, (uint)OID._Gen_HybodusPup, forbidDots: true);
class BiteAndRun(BossModule module) : Components.BaitAwayChargeCast(module, AID._Weaponskill_BiteAndRun, 2.5f);
// TODO: isn't this just an overengineered Exaflare
class Hydrobomb(BossModule module) : Components.GenericAOEs(module, AID._Weaponskill_Hydrobomb)
{
    enum Mode
    {
        Inactive,
        Targeting,
        Bombing
    }
    Mode CurrentMode;
    WPos Origin;
    Angle Direction;
    Actor? Target;
    int NumCastsInLine;
    DateTime NextActivation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (CurrentMode == Mode.Inactive)
            yield break;

        if (CurrentMode == Mode.Targeting && actor == Target)
            yield break;

        foreach (var (i, (t, d)) in CalculatePositions().Take(4).Index())
            yield return new(new AOEShapeCircle(10), t, default, d, i == 0 ? ArenaColor.Danger : ArenaColor.AOE);
    }

    IEnumerable<(WPos, DateTime)> CalculatePositions()
    {
        if (CurrentMode != Mode.Inactive)
        {
            for (var i = NumCastsInLine; ; i++)
            {
                var dest = Origin + Direction.ToDirection() * 7.8f * i;
                if (!Arena.InBounds(dest))
                    yield break;
                yield return (dest, NextActivation.AddSeconds((i - NumCastsInLine) * 1.6f));
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (CurrentMode == Mode.Targeting && pc == Target)
        {
            Arena.Actor(Module.PrimaryActor, ArenaColor.Object, true);

            foreach (var (t, _) in CalculatePositions().Take(4))
            {
                if (Arena.Config.ShowOutlinesAndShadows)
                    Arena.AddCircle(t, 10, 0xFF000000, 2);
                Arena.AddCircle(t, 10, ArenaColor.Danger);
            }
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID._Gen_Icon_bahamut_wyvn_glider_target_02tm)
        {
            NumCastsInLine = 0;
            Target = actor;
            CurrentMode = Mode.Targeting;
            NextActivation = WorldState.FutureTime(6.3f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            CurrentMode = Mode.Bombing;
            Direction = Module.PrimaryActor.Rotation;
            Target = null;
            NumCastsInLine++;
            NextActivation = WorldState.FutureTime(1.6f);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (actor == Target && CurrentMode == Mode.Targeting)
            hints.AddForbiddenZone(ShapeDistance.Cone(Origin, 100, (Arena.Center - Origin).ToAngle(), 45.Degrees()), NextActivation);
    }

    public override void Update()
    {
        if (Target != null)
        {
            Origin = Module.PrimaryActor.Position;
            Direction = Module.PrimaryActor.AngleTo(Target);
        }

        if (Module.PrimaryActor.IsTargetable)
            CurrentMode = Mode.Inactive;
    }
}

class ElectricWhorl(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_ElectricWhorl, new AOEShapeDonut(8, 60));
class Expulsion(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Expulsion, 14);

class Hydrosphere(BossModule module) : Components.Adds(module, (uint)OID._Gen_Hydrosphere, forbidDots: true);

class A11CetusStates : StateMachineBuilder
{
    public A11CetusStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Hydrocannon>()
            .ActivateOnEnter<ElectricSwipe>()
            .ActivateOnEnter<Paralysis>()
            .ActivateOnEnter<BodySlam>()
            .ActivateOnEnter<Immersion>()
            .ActivateOnEnter<ImmersionPuddle>()
            .ActivateOnEnter<Hybodus>()
            .ActivateOnEnter<HybodusPup>()
            .ActivateOnEnter<BiteAndRun>()
            .ActivateOnEnter<Hydrobomb>()
            .ActivateOnEnter<ElectricWhorl>()
            .ActivateOnEnter<Expulsion>()
            .ActivateOnEnter<Hydrosphere>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4613)]
public class A11Cetus(ModuleInit init) : BossModule(init, new(-288, 0), new ArenaBoundsCircle(29.5f));

