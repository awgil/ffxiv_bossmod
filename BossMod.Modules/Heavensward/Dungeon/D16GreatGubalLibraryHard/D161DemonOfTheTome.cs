namespace BossMod.Heavensward.Dungeon.D16GreatGubalLibraryHard.D161DemonOfTheTome;

public enum OID : uint
{
    Boss = 0x1767,
    TopShelfTome = 0x1768,
    MiddleShelfTome = 0x1769,
    UnboundTome = 0x176A,
    Helper = 0x19A
}

public enum AID : uint
{
    AutoAttack = 870,
    Triclip = 6458,
    FrightfulRoar = 6459,
    Folio = 6460,
    IssueTop = 6461,
    IssueTopPush = 6462,
    IssueMiddle = 6463,
    DiscontinueMiddle = 6464,
    IssueUnbound = 6465,
    DiscontinueUnbound = 6466,
    DiscontinueTop = 6467
}

class FrightfulRoar(BossModule module) : Components.StandardAOEs(module, AID.FrightfulRoar, 7.7f);
class IssueTop(BossModule module) : Components.StandardAOEs(module, AID.IssueTop, new AOEShapeRect(21.5f, 7f));
class IssueMiddle(BossModule module) : Components.StandardAOEs(module, AID.IssueMiddle, new AOEShapeRect(3.5f, 10f));
class DiscontinueMiddle(BossModule module) : Components.StandardAOEs(module, AID.DiscontinueMiddle, new AOEShapeRect(18.5f, 10f));
class IssueUnbound(BossModule module) : Components.StandardAOEs(module, AID.IssueUnbound, new AOEShapeRect(2.5f, 5f));
class DiscontinueUnbound(BossModule module) : Components.StandardAOEs(module, AID.DiscontinueUnbound, new AOEShapeRect(20.5f, 5f));

class IssueTopPush(BossModule module) : Components.Knockback(module, AID.IssueTopPush, stopAtWall: true)
{
    private DateTime _activation;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (_activation != default)
            yield return new(actor.Position, 5, _activation, Direction: (actor.Position.X < Arena.Center.X ? -90f : 90f).Degrees(), Kind: Kind.DirForward);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.IssueTop)
            _activation = Module.CastFinishAt(spell, 0.6f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
            _activation = default;
    }

    public override void Update()
    {
        if (_activation != default && WorldState.CurrentTime > _activation.AddSeconds(1))
            _activation = default;
    }
}

class D161DemonOfTheTomeStates : StateMachineBuilder
{
    public D161DemonOfTheTomeStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<FrightfulRoar>()
            .ActivateOnEnter<IssueTop>()
            .ActivateOnEnter<IssueMiddle>()
            .ActivateOnEnter<DiscontinueMiddle>()
            .ActivateOnEnter<IssueUnbound>()
            .ActivateOnEnter<DiscontinueUnbound>()
            .ActivateOnEnter<IssueTopPush>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 196, NameID = 5216)]
public class D161DemonOfTheTome(ModuleInit init) : BossModule(init, default, new ArenaBoundsRect(19.6f, 9.5f));
