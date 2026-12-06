namespace BossMod.RealmReborn.Dungeon.D24TamTaraHard.D243AvereBravearm;

public enum OID : uint
{
    Boss = 0xBF3, // R1.800, x1
    GroomToBe = 0xBF0, // R0.500, x14
    BestGargoyle = 0xBF1, // R2.300, x6
    BestVodoriga = 0xBF2, // R1.200, x4
    EddaPureheart = 0xBF4, // R0.500, x1
    EddaCircle = 0x1E963E, // R0.500, x1, EventObj type, the bleeding circle around Edda for the whole fight
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    RedWedding = 2402, // EddaPureheart->self, no cast, range 50+R circle
    GroomArrives = 2646, // GroomToBe->EddaPureheart, no cast, a groom reached her (about 4.4y out) and lit a rune
    EyesForYou = 2403, // Boss->self, no cast, range 6+R cone, at his target
    HeadOverHeels = 2404, // Boss->player, no cast, single-target
    Desolation = 2406, // BestGargoyle->self, 2.5s cast, range 55+R width 6 rect
    TerrorEye = 2407, // BestVodoriga->location, 2.5s cast, range 6 circle
}

class Desolation(BossModule module) : Components.StandardAOEs(module, AID.Desolation, new AOEShapeRect(57.3f, 3));
class TerrorEye(BossModule module) : Components.StandardAOEs(module, AID.TerrorEye, 6);

class EddaCircle(BossModule module) : Components.Voidzone(module, 6, OID.EddaCircle);

class RedWedding(BossModule module) : Components.RaidwideInstant(module, AID.RedWedding, 36.1f)
{
    private int _runes;

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if ((OID)actor.OID == OID.EddaPureheart && modelState == 12)
        {
            Activation = WorldState.FutureTime(Delay);
            _runes = 0;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID == (uint)AID.GroomArrives)
            ++_runes;
    }

    private bool Soon => Activation != default && Activation < WorldState.FutureTime(8);

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Soon)
            hints.Add($"Red Wedding in {(Activation - WorldState.CurrentTime).TotalSeconds:f0}s" + (_runes > 0 ? $", {_runes} rune(s) lit" : ""));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Soon)
            base.AddAIHints(slot, actor, assignment, hints);
    }
}

class GroomToBeAdds(BossModule module) : Components.Adds(module, (uint)OID.GroomToBe, 1);

class EyesForYou(BossModule module) : Components.Cleave(module, AID.EyesForYou, new AOEShapeCone(7.8f, 60.Degrees()))
{
    private DateTime _last;

    private bool Soon => WorldState.CurrentTime >= _last.AddSeconds(8);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
        {
            _last = WorldState.CurrentTime;
            NextExpected = _last.AddSeconds(10);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Soon)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Soon)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Soon)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class D243AvereBravearmStates : StateMachineBuilder
{
    public D243AvereBravearmStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<GroomToBeAdds>()
            .ActivateOnEnter<EyesForYou>()
            .ActivateOnEnter<EddaCircle>()
            .ActivateOnEnter<RedWedding>()
            .ActivateOnEnter<Desolation>()
            .ActivateOnEnter<TerrorEye>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 24, NameID = 2860)]
public class D243AvereBravearm(ModuleInit init) : BossModule(init, new(-50.9f, -12.2f), new ArenaBoundsCircle(20));
