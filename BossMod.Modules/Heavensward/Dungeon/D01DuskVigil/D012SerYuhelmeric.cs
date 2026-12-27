namespace BossMod.Heavensward.Dungeon.D01DuskVigil.D012SerYuhelmeric;

public enum OID : uint
{
    Boss = 0xE8A, // R0.900, x1
    Helper = 0xD25, // R0.500, x14, Helper type
    FrozenKnight = 0xE8B, // R0.700, x7
    FrozenChirurgeon = 0xE8C, // R0.700, x7
    HailstormSprite = 0xEE6, // R0.960, x9
    BarracksDoor = 0x1E98B9, // R2.000, x2, EventObj type
    TornJournalPage = 0x1E98BD, // R0.500, x2, EventObj type
    TornJournalPage1 = 0x1E98BF, // R0.500, x2, EventObj type
    Actor1E98C1 = 0x1E98C1, // R2.000, x2, EventObj type
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/FrozenKnight->player/3943, no cast, single-target
    Skullsplinter = 3677, // Boss->player, 5.0s cast, single-target
    Tumulus = 3678, // Boss->self, 3.0s cast, range 6 circle
    LifelessWail = 3679, // range 10 circle
    DeathSpiral = 3680, // Boss->self, 3.0s cast, range 10-30 donut
    Widowmaker = 3681, // range 6+R 120-degree cone
    Overturn = 3682, // FrozenKnight->self, 5.0s cast, range 20+R 90-degree cone
    DeadAlive = 3683, // FrozenKnight->self, 3.0s cast, single-target
    Rictus = 3684, // FrozenKnight->self, 5.0s cast, range 10 circle
    IronTempest = 3685, // range 10 circle
    Blizzard = 3686, // FrozenChirurgeon->player/3945, 3.0s cast, single-target
    BlackEruptionVisual = 3687, // FrozenChirurgeon->self, 3.0s cast, single-target
    BlackEruption = 3688, // Helper->location, 3.0s cast, range 5 circle
    LifelessWind = 3689, // FrozenChirurgeon->self, 5.0s cast, range 10 circle
    BrainDrain = 3691, // Boss->self, 3.0s cast, range 60+R circle
    DarkBlizzardIII = 4833, // FrozenChirurgeon->location, 3.0s cast, range 5 circle
    HellSlash = 5019, // Boss->player, no cast, single-target
}

public enum IconID : uint
{
    Skullsplinter = 218, // player
}

class Skullsplinter(BossModule module) : Components.SingleTargetCast(module, AID.Skullsplinter);
class Tumulus(BossModule module) : Components.StandardAOEs(module, AID.Tumulus, 6);
class LifelessWail(BossModule module) : Components.StandardAOEs(module, AID.LifelessWail, 10);
class DeathSpiral(BossModule module) : Components.StandardAOEs(module, AID.DeathSpiral, new AOEShapeDonut(10, 30));
class Widowmaker(BossModule module) : Components.StandardAOEs(module, AID.Widowmaker, new AOEShapeCone(6.7f, 60.Degrees()));
class Overturn(BossModule module) : Components.StandardAOEs(module, AID.Overturn, new AOEShapeCone(20.7f, 45.Degrees()));
class Rictus(BossModule module) : Components.StandardAOEs(module, AID.Rictus, 10);
class IronTempest(BossModule module) : Components.StandardAOEs(module, AID.IronTempest, 10);
class Blizzard(BossModule module) : Components.SingleTargetCast(module, AID.Blizzard);
class BlackEruption(BossModule module) : Components.StandardAOEs(module, AID.BlackEruption, 5);
class LifelessWind(BossModule module) : Components.StandardAOEs(module, AID.LifelessWind, 10);
class BrainDrain(BossModule module) : Components.RaidwideCast(module, AID.BrainDrain);
class DarkBlizzardIII(BossModule module) : Components.StandardAOEs(module, AID.DarkBlizzardIII, 5);

class BuffCircles(BossModule module) : BossComponent(module)
{
    private readonly List<Actor> _casters = [];

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.Rictus or AID.LifelessWind)
            _casters.Add(caster);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.Rictus or AID.LifelessWind)
            _casters.Remove(caster);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Role == Role.Tank && _casters.Any(c => Module.PrimaryActor.Position.InCircle(c.Position, 10 + Module.PrimaryActor.HitboxRadius)))
            hints.Add("Move the boss out of the circles!");
    }
}

class FrozenAdds(BossModule module) : Components.AddsMulti(module, [OID.FrozenKnight, OID.FrozenChirurgeon], 1);

class D012SerYuhelmericStates : StateMachineBuilder
{
    public D012SerYuhelmericStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<FrozenAdds>()
            .ActivateOnEnter<BuffCircles>()
            .ActivateOnEnter<Skullsplinter>()
            .ActivateOnEnter<Tumulus>()
            .ActivateOnEnter<LifelessWail>()
            .ActivateOnEnter<DeathSpiral>()
            .ActivateOnEnter<Widowmaker>()
            .ActivateOnEnter<Overturn>()
            .ActivateOnEnter<Rictus>()
            .ActivateOnEnter<IronTempest>()
            .ActivateOnEnter<Blizzard>()
            .ActivateOnEnter<BlackEruption>()
            .ActivateOnEnter<LifelessWind>()
            .ActivateOnEnter<BrainDrain>()
            .ActivateOnEnter<DarkBlizzardIII>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 36, NameID = 3406)]
public class D012SerYuhelmeric(ModuleInit init) : BossModule(init, new(192, -120), new ArenaBoundsSquare(20.5f));
