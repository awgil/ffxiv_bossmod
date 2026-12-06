namespace BossMod.RealmReborn.Dungeon.D21HalataliHard.D211Pyracmon;

public enum OID : uint
{
    Boss = 0xAC5, // R4.000, x1
    Helper = 0x1B2, // R0.500, x31, Helper type
    MammetAdmirer022A = 0xAC8, // R0.150, x1
    MammetActivator = 0x1E92B9, // R2.000, EventObj type, west of the boss's start; touching it makes the mammet cast Microwall
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    Microwall = 2074, // MammetAdmirer022A->self, 6.5s cast, range 6 circle
    ThousandTonzeSwing = 2075, // Boss->self, 16.0s cast, range 20+R circle
    PredatorialInstinct = 2076, // Boss->self, no cast, range 50+R circle
    PiercingGlower = 2077, // Boss->self, 2.3s cast, range 17+R width 7 rect
    HundredTonzeSwing = 2080, // Boss->self, 4.0s cast, range 8+R circle
    EyeOfTheBeholder = 2081, // Boss->self, 1.0s cast, range 8-15+R 270-degree donut segment
    IronBall = 2141, // Helper->self, 0.7s cast, range 2+R circle (training skulls in the corridors, not in this room)
}

public enum TetherID : uint
{
    Tether1 = 1, // Helper->MammetAdmirer022A
}

class Microwall(BossModule module) : Components.GenericAOEs(module, AID.Microwall, invertedText: "Get into the Microwall!")
{
    private static readonly AOEShapeCircle _shape = new(6);
    private Actor? _mammet;
    private DateTime _at;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_mammet != null)
            yield return new(_shape, _mammet.Position, default, _at, Inverted: true);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            (_mammet, _at) = (caster, Module.CastFinishAt(spell));
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction && caster == _mammet)
            _mammet = null;
    }
}

class MammetActivator(BossModule module) : BossComponent(module)
{
    private Actor? Activator => Module.Enemies(OID.MammetActivator).FirstOrDefault(a => a.IsTargetable);
    private bool Active(Actor actor) => Module.PrimaryActor.CastInfo?.IsSpell(AID.ThousandTonzeSwing) == true && !actor.IsDead && Activator != null;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active(actor))
            hints.Add("Touch the Mammet Activator for a Microwall!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active(actor) && Activator is var act && act != null)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(act.Position, 2, 5));
            hints.InteractWithTarget = act;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active(pc) && Activator is var act && act != null)
            Arena.AddCircle(act.Position, 2, ArenaColor.Safe);
    }
}

class ThousandTonzeSwing(BossModule module) : Components.RaidwideCast(module, AID.ThousandTonzeSwing, "Raidwide: stand in the Microwall");
class PiercingGlower(BossModule module) : Components.StandardAOEs(module, AID.PiercingGlower, new AOEShapeRect(21, 3.5f));
class HundredTonzeSwing(BossModule module) : Components.StandardAOEs(module, AID.HundredTonzeSwing, 12);
class EyeOfTheBeholder(BossModule module) : Components.StandardAOEs(module, AID.EyeOfTheBeholder, new AOEShapeDonutSector(8, 19, 135.Degrees()));

class D211PyracmonStates : StateMachineBuilder
{
    public D211PyracmonStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MammetActivator>()
            .ActivateOnEnter<Microwall>()
            .ActivateOnEnter<ThousandTonzeSwing>()
            .ActivateOnEnter<PiercingGlower>()
            .ActivateOnEnter<HundredTonzeSwing>()
            .ActivateOnEnter<EyeOfTheBeholder>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 21, NameID = 2597)]
public class D211Pyracmon(ModuleInit init) : BossModule(init, new(-68.8f, -103.5f), new ArenaBoundsCircle(21.4f));
