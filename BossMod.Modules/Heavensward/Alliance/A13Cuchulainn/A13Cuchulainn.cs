#pragma warning disable CA1707 // Identifiers should not contain underscores
using BossMod.Pathfinding;

namespace BossMod.Heavensward.Alliance.A13Cuchulainn;

public enum OID : uint
{
    Boss = 0x1413, // R6.875, x1
    _Gen_Cuchulainn = 0x1418, // R0.500, x9
    _Gen_Gyrtower = 0x1414, // R2.000, x0 (spawn during fight)
    _Gen_PlanarFissure = 0x1416, // R2.000, x0 (spawn during fight)
    _Gen_Foobar = 0x1417, // R2.400, x0 (spawn during fight)
    _Gen_BlackPhlegm = 0x1415, // R1.500, x0 (spawn during fight)

    Bile = 0x1E9E4C,
}

public enum AID : uint
{
    _AutoAttack_Attack = 872, // Boss/1417->player, no cast, single-target
    _Weaponskill_CorrosiveBile = 5174, // Boss->self, 2.0s cast, single-target
    _Weaponskill_CorrosiveBile1 = 5175, // 1418->self, no cast, range 18+R 120?-degree cone
    _Weaponskill_Malaise = 5176, // Boss->self, no cast, single-target
    _Weaponskill_BileBombardment = 5177, // 1418->location, 3.0s cast, range 8 circle
    _Weaponskill_FlailingTentacles = 5178, // Boss->self, 5.0s cast, single-target
    _Weaponskill_FlailingTentacles1 = 5179, // 1418->self, 5.0s cast, range 32+R width 7 rect
    _Weaponskill_IdolOfImpurity = 5180, // Boss->self, 3.0s cast, single-target
    _Weaponskill_VoidPact = 5183, // Boss->self, 3.0s cast, single-target
    _Weaponskill_Beckon = 5184, // Boss->self, 7.0s cast, range 30+R 60-degree cone
    _Weaponskill_Pestilence = 5188, // Boss->self, 4.0s cast, range 80+R circle
    _Weaponskill_BlackLung = 5182, // Boss->self, 3.0s cast, range 80+R circle
    _Weaponskill_Corruption = 5191, // 1415->self, no cast, range 5+R circle
    _Weaponskill_BileBelow = 5181, // Boss->self, 6.0s cast, range 80 ???
}

public enum SID : uint
{
    _Gen_Bleeding = 940, // none->player, extra=0x1/0x5/0x4/0x3/0x2
    _Gen_Poison = 560, // 1418->player, extra=0x1/0x2/0x3/0x4/0x5
    _Gen_Poison1 = 18, // none->player, extra=0x0
    _Gen_Concussion = 266, // 1418->player, extra=0x0
    _Gen_VulnerabilityDown = 350, // none->1418/Boss, extra=0x0
    _Gen_StoneskinPhysical = 152, // none->1418/Boss, extra=0x0
    _Gen_StoneskinMagical = 153, // none->1418/Boss, extra=0x0
}

class CorrosiveBile(BossModule module) : Components.GenericAOEs(module, AID._Weaponskill_CorrosiveBile1)
{
    AOEInstance? _active;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_active);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID._Weaponskill_CorrosiveBile)
            _active = new(new AOEShapeCone(24.875f, 60.Degrees()), spell.LocXZ, spell.Rotation, Module.CastFinishAt(spell, 1.1f));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            if (NumCasts >= 5)
                _active = null;
        }
    }
}

class BileBombardment(BossModule module) : Components.VoidzoneAtCastTarget(module, 8, AID._Weaponskill_BileBombardment, OID.Bile, 0.9f);

class FlailingTentacles(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_FlailingTentacles1, new AOEShapeRect(32.5f, 3.5f));

class Gyrtower(BossModule module) : Components.Adds(module, (uint)OID._Gen_Gyrtower, 1, true);
class Foobar(BossModule module) : Components.Adds(module, (uint)OID._Gen_Foobar, 0, true);

class Beckon(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Beckon, new AOEShapeCone(36.875f, 30.Degrees()));

class Stoneskin(BossModule module) : BossComponent(module)
{
    // stoneskin breaks after absorbing X damage, but it also expires after some time
    // player deals 0 damage but it doesn't break combo
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Module.PrimaryActor.FindStatus(SID._Gen_StoneskinPhysical) != null && actor.Class.GetClassCategory() is ClassCategory.Tank or ClassCategory.Melee or ClassCategory.PhysRanged)
            hints.SetPriority(Module.PrimaryActor, AIHints.Enemy.PriorityPointless);

        if (Module.PrimaryActor.FindStatus(SID._Gen_StoneskinMagical) != null && actor.Class.GetClassCategory() is ClassCategory.Healer or ClassCategory.Caster)
            hints.SetPriority(Module.PrimaryActor, AIHints.Enemy.PriorityPointless);
    }
}

// raised platforms can be dropped off, but it's not possible to walk back up
class Platforms(BossModule module) : BossComponent(module)
{
    public const float CenterOffset = 13.9f;
    public const float HalfSide = 3.35f;

    private readonly List<JumpEdge> _edges = [.. new WDir[] { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) }.SelectMany(dir => PlatformEdges(module.Center + dir * CenterOffset))];

    private static IEnumerable<JumpEdge> PlatformEdges(WPos center) => JumpEdge.Platform([center + new WDir(-HalfSide, -HalfSide), center + new WDir(HalfSide, -HalfSide), center + new WDir(HalfSide, HalfSide), center + new WDir(-HalfSide, HalfSide)]);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) => hints.JumpEdges.AddRange(_edges);
}

class Pestilence(BossModule module) : Components.RaidwideCast(module, AID._Weaponskill_Pestilence);
class BlackLung(BossModule module) : Components.RaidwideCast(module, AID._Weaponskill_BlackLung);

class A13CuchulainnStates : StateMachineBuilder
{
    public A13CuchulainnStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Platforms>()
            .ActivateOnEnter<CorrosiveBile>()
            .ActivateOnEnter<BileBombardment>()
            .ActivateOnEnter<FlailingTentacles>()
            .ActivateOnEnter<Gyrtower>()
            .ActivateOnEnter<Foobar>()
            .ActivateOnEnter<Beckon>()
            .ActivateOnEnter<Stoneskin>()
            .ActivateOnEnter<Pestilence>()
            .ActivateOnEnter<BlackLung>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 120, NameID = 4626)]
public class A13Cuchulainn(ModuleInit init) : BossModule(init, new(288, 138.69191f), new ArenaBoundsCircle(29.5f));

