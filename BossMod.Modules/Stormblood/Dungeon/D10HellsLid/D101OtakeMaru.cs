namespace BossMod.Stormblood.Dungeon.D10HellsLid.D101OtakeMaru;

public enum OID : uint
{
    Boss = 0x20BC, // R5.600, x1
    Helper = 0x18D6 // R0.500, x62, Helper type
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    HundredTonzeSwing = 10174, // Boss->self, 4.0s cast, range 8+R circle
    TenTonzeSlash = 10175, // Boss->self, 3.0s cast, range 40+R 60-degree cone
    LiquidCarapace = 10176, // Helper->player, no cast, single-target
    DisrobeVisual = 10177, // Boss->self, no cast, single-target
    Disrobe = 10178, // Helper->location, 3.0s cast, range 4 circle
    StoneCudgel = 10179, // Boss->self, no cast, range 6+R circle
    EruptiveLeap = 10180, // Boss->location, no cast, single-target
    VolcanicDebris = 10181 // Helper->location, 3.0s cast, range 6 circle
}

public enum IconID : uint
{
    Prey = 1 // player
}

class HundredTonzeSwing(BossModule module) : Components.StandardAOEs(module, AID.HundredTonzeSwing, 13.6f);
class TenTonzeSlash(BossModule module) : Components.StandardAOEs(module, AID.TenTonzeSlash, new AOEShapeCone(45.6f, 30.Degrees()));
class Disrobe(BossModule module) : Components.StandardAOEs(module, AID.Disrobe, 4);
class VolcanicDebris(BossModule module) : Components.StandardAOEs(module, AID.VolcanicDebris, 6);

class StoneCudgel(BossModule module) : Components.GenericAOEs(module, AID.StoneCudgel)
{
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes;

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Disrobe)
            _aoes.Add(new(new AOEShapeCircle(11.6f), spell.LocXZ, default, WorldState.FutureTime(8.5f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.EruptiveLeap:
                for (var i = 0; i < _aoes.Count; ++i)
                {
                    var next = _aoes[i].Origin.AlmostEqual(spell.TargetXZ, 2);
                    _aoes[i] = _aoes[i] with { Activation = WorldState.FutureTime(next ? 1.1f : 4.9f), Color = next ? ArenaColor.Danger : 0 };
                }
                break;
            case AID.StoneCudgel:
                ++NumCasts;
                _aoes.RemoveAll(a => a.Origin.AlmostEqual(caster.Position, 2));
                break;
        }
    }
}

class LiquidCarapace(BossModule module) : Components.GenericAOEs(module, AID.LiquidCarapace)
{
    private Actor? _target;
    private bool _chasing;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_chasing)
            yield return new(new AOEShapeCircle(6.5f), Module.PrimaryActor.Position);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (actor == _target)
            hints.Add("Kite the boss!", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (_chasing && actor == _target)
            hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, 10), WorldState.FutureTime(1));
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Prey)
            _target = actor;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.DisrobeVisual:
                _chasing = true;
                break;
            case AID.EruptiveLeap:
                if (_chasing)
                {
                    _chasing = false;
                    _target = null;
                }
                break;
        }
    }
}

class D101OtakeMaruStates : StateMachineBuilder
{
    public D101OtakeMaruStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<HundredTonzeSwing>()
            .ActivateOnEnter<TenTonzeSlash>()
            .ActivateOnEnter<Disrobe>()
            .ActivateOnEnter<StoneCudgel>()
            .ActivateOnEnter<VolcanicDebris>()
            .ActivateOnEnter<LiquidCarapace>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 284, NameID = 6994)]
public class D101OtakeMaru(ModuleInit init) : BossModule(init, new(-71.5f, 129.6f), arena)
{
    private static readonly ArenaBoundsCustom arena = new(20.7f, new(new List<WDir>
    {
        new(1.15f, -19.76f), new(-5.11f, -19.76f), new(-7.24f, -19.19f), new(-11.73f, -17.28f), new(-13.04f, -16.10f), new(-14.07f, -14.02f), new(-16.49f, -10.67f), new(-17.53f, -9.74f),
        new(-18.80f, -4.99f), new(-19.94f, -3.13f), new(-20.38f, -1.71f), new(-20.65f, 1.53f), new(-20.36f, 3.72f), new(-19.18f, 5.35f), new(-16.21f, 11.28f), new(-13.51f, 13.73f),
        new(-13.14f, 14.40f), new(-7.88f, 18.74f), new(-2.86f, 19.81f), new(5.38f, 19.81f), new(11.01f, 17.19f), new(13.97f, 14.70f), new(16.70f, 11.51f), new(20.15f, 6.08f),
        new(20.69f, 3.84f), new(20.52f, -1.05f), new(19.70f, -5.11f), new(16.59f, -10.51f), new(15.96f, -12.58f), new(14.10f, -14.73f), new(12.53f, -15.32f), new(7.40f, -18.81f), new(5.63f, -19.77f)
    }));
}
