namespace BossMod.Heavensward.Dungeon.D09SaintMociannesArboretum.D093Belladonna;

public enum OID : uint
{
    Boss = 0x1434, // R5.0
    BloatedBulb = 0x1435, // R0.75
    LilyOfTheSaint = 0x1436, // R1.0)
    Helper = 0x1B2
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target

    Deracinator = 5219, // Boss->player, no cast, single-target
    AtropineSpore = 5215, // Boss->self, 4.0s cast, range 9-40 donut
    SoulVacuum = 5221, // Boss->self, 4.0s cast, range 40 circle
    MildewSpawn = 5379, // Boss->self, no cast, single-target
    Mildew = 5222, // BloatedBulb->self, no cast, range 6 circle
    FrondFatale = 5216, // Boss->self, 4.0s cast, range 40 circle, gaze
    FrondFataleFail = 5220, // Helper->player, no cast, single-target, gaze fail, no idea why it is an extra AID
    PetalShower = 5217, // Boss->self, no cast, single-target
    Petal = 5218, // Helper->player, no cast, range 8 circle
    Decay = 5223 // LilyOfTheSaint->self, 12.0s cast, range 40 circle
}

public enum IconID : uint
{
    Spreadmarker = 43 // player->self
}

class AtropineSpore(BossModule module) : Components.StandardAOEs(module, AID.AtropineSpore, new AOEShapeDonut(9f, 40f));
class SoulVacuum(BossModule module) : Components.RaidwideCast(module, AID.SoulVacuum);
class FrondFatale(BossModule module) : Components.CastGaze(module, AID.FrondFatale);
class Petal(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Spreadmarker, AID.Petal, 8f, 3.1f);

class Deracinator(BossModule module) : Components.SingleTargetInstant(module, AID.Deracinator, 4.2f)
{
    private bool _bulbsSeen;

    private void Expect(float delay)
    {
        if (Raid.TryFindSlot(Module.PrimaryActor.TargetID, out var slot))
            Targets.Add((slot, WorldState.FutureTime(delay)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.Deracinator:
                Targets.Clear();
                break;
            case AID.FrondFatale:
                Expect(Delay);
                break;
            case AID.MildewSpawn when !_bulbsSeen:
                _bulbsSeen = true;
                Expect(17.2f);
                break;
        }
    }
}

class Mildew(BossModule module) : Components.GenericAOEs(module, AID.Mildew)
{
    private readonly List<(Actor bulb, DateTime activation)> _bulbs = [];
    private static readonly AOEShapeCircle _shape = new(6);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _bulbs.Select(b => new AOEInstance(_shape, b.bulb.Position, default, b.activation));

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if ((OID)actor.OID != OID.BloatedBulb)
            return;
        _bulbs.RemoveAll(b => b.bulb == actor);
        if (animState1 == 1)
            _bulbs.Add((actor, WorldState.FutureTime(10)));
    }

    public override void OnActorDestroyed(Actor actor) => _bulbs.RemoveAll(b => b.bulb == actor);
}

class LilyOfTheSaint(BossModule module) : Components.Adds(module, (uint)OID.LilyOfTheSaint, 1);

class D093BelladonnaStates : StateMachineBuilder
{
    public D093BelladonnaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<AtropineSpore>()
            .ActivateOnEnter<SoulVacuum>()
            .ActivateOnEnter<FrondFatale>()
            .ActivateOnEnter<Petal>()
            .ActivateOnEnter<Deracinator>()
            .ActivateOnEnter<Mildew>()
            .ActivateOnEnter<LilyOfTheSaint>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 41, NameID = 4658)]
public class D093Belladonna(ModuleInit init) : BossModule(init, default, new ArenaBoundsCircle(19.5f));
