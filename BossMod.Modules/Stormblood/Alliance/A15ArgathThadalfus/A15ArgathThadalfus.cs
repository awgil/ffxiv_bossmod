namespace BossMod.Stormblood.Alliance.A15ArgathThadalfus;

public enum OID : uint
{
    Boss = 0x1F97, // R5.000, x1
    Helper = 0x18D6, // R0.500, x24, Helper type
    Heartless = 0x1F98, // R1.000, x0 (spawn during fight)
    Shade = 0x1F99, // R0.500, x0 (spawn during fight)
    ShardOfEmptiness = 0x1F9A, // R1.600, x0 (spawn during fight)

    BleedPuddle = 0x1EA7ED,
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/1F99->player, no cast, single-target
    CripplingBlow = 9773, // Boss->player, 3.0s cast, single-target
    CrushWeaponCast = 9768, // Boss->self, 3.0s cast, single-target
    CrushWeaponAOE = 10003, // 18D6->location, 3.5s cast, range 6 circle
    Soulfix = 9770, // Boss->self, 4.0s cast, range 12 circle
    MaskOfLies = 9753, // Boss->self, no cast, single-target
    MaskOfTruth = 9754, // Boss->self, no cast, single-target
    TheWord = 9376, // 18D6->self, no cast, range 100 circle, divine commandment resolve
    FireIV = 9774, // Boss->self, 4.0s cast, range 80+R circle
    JudgmentBlade = 9769, // Boss->self, 3.0s cast, single-target
    ColdbloodVisual = 9765, // Boss->self, no cast, single-target
    ColdbloodDonut = 9766, // Boss->self, 12.0s cast, range 6-66 donut
    ColdbloodProximity = 9767, // Boss->self, 8.0s cast, range 66 circle
    Heartless = 9778, // 1F98->self, 4.0s cast, range 60+R width 11 rect
    RoyalBlood = 9758, // Boss->self, 5.0s cast, single-target
    UnrelentingCast = 9771, // Boss->self, 2.5s cast, single-target
    Unrelenting = 9772, // 18D6->self, 3.0s cast, range 60+R 20-degree cone
    EmptySoul = 9759, // Boss->self, 5.0s cast, single-target
    Unk1 = 9995, // Boss->location, no cast, ???
    Unk2 = 9777, // 1F9A->Boss, no cast, single-target
    DarkUltima = 9760, // Boss->self, 2.5s cast, range 80+R circle
    GnawingDread = 9761, // Boss->self, 5.0s cast, single-target, applies misdirection
    Trepidation = 9762, // Boss->self, 3.0s cast, single-target

    SelfDetonate = 9775, // player->self, 3.0s cast, range 6+R circle (zombie soldier transfiguration)
}

public enum SID : uint
{
    Unnerved = 1426, // Boss->player, extra=0x1/0x2, from divine commandment failure
    DivineCommandmentFlee = 1424, // none->player, extra=0x0
    DivineCommandmentTurn = 1425, // none->player, extra=0x0
    TheDeceiver = 1445, // Boss->18D6/Boss, extra=0x0
    TheUpholder = 1446, // Boss->18D6/Boss, extra=0x0
    Bleeding1 = 642, // none->player, extra=0x0
    Bleeding2 = 273, // Boss->player, extra=0x0, cleansable
    TemporaryMisdirection = 1422, // none->player, extra=0x2D0
    Craven = 1421, // Boss->player, extra=0x4E
    Transfiguration = 1459, // none->player, extra=0x4D
}

public enum IconID : uint
{
    Tankbuster = 381, // player->self
    Move = 123, // player->self
    Gaze = 124, // player->self
    Cross = 125, // player->self
}

public enum TetherID : uint
{
    ShadePlayer = 17, // 1F99->player
    ShadeShade = 1, // 1F99->1F99
}

class CripplingBlow(BossModule module) : Components.SingleTargetCast(module, AID.CripplingBlow);
class CrushWeapon(BossModule module) : Components.StandardAOEs(module, AID.CrushWeaponAOE, 6);
class Soulfix(BossModule module) : Components.StandardAOEs(module, AID.Soulfix, 12);

enum Commandment
{
    None,
    Truth,
    Lie
}

class DivineCommandmentFlee(BossModule module) : Components.StayMove(module)
{
    Commandment Cur;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID.Move && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
            switch (Cur)
            {
                case Commandment.Truth:
                    SetState(slot, new(Requirement.Move, WorldState.FutureTime(5.1f)));
                    break;
                case Commandment.Lie:
                    SetState(slot, new(Requirement.Stay, WorldState.FutureTime(5.1f)));
                    break;
                default:
                    ReportError($"Flee icon appeared, but current commandment is nothing");
                    break;
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.MaskOfTruth:
                Cur = Commandment.Truth;
                break;
            case AID.MaskOfLies:
                Cur = Commandment.Lie;
                break;
            case AID.TheWord:
                Cur = Commandment.None;
                Array.Fill(PlayerStates, default);
                break;
        }
    }
}

class DivineCommandmentTurn(BossModule module) : Components.GenericGaze(module)
{
    Commandment Cur;

    BitMask Targets;
    DateTime Activation;

    public override IEnumerable<Eye> ActiveEyes(int slot, Actor actor)
    {
        if (Cur != Commandment.None && Targets[slot])
            yield return new(Module.PrimaryActor.Position, Activation);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID.Gaze && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
            Targets.Set(slot);
            if (Activation == default)
                Activation = WorldState.FutureTime(5.1f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.MaskOfTruth:
                Cur = Commandment.Truth;
                break;
            case AID.MaskOfLies:
                Cur = Commandment.Lie;
                Inverted = true;
                break;
            case AID.TheWord:
                Cur = Commandment.None;
                Inverted = false;
                Activation = default;
                Targets.Reset();
                break;
        }
    }
}

class FireIV(BossModule module) : Components.RaidwideCast(module, AID.FireIV);

class HeartlessBait(BossModule module) : BossComponent(module)
{
    BitMask Targets;
    DateTime Activation;

    static readonly AOEShape Cross = new AOEShapeCross(60, 5.5f);

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID.Cross && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
            Targets.Set(slot);
            Activation = WorldState.FutureTime(9);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Targets[pcSlot])
            Cross.Outline(Arena, pc.Position, default, ArenaColor.Danger);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Targets[slot])
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Arena.Center, 3), Activation);
    }

    public override void Update()
    {
        if (Activation != default && Activation < WorldState.CurrentTime)
        {
            Activation = default;
            Targets.Reset();
        }
    }
}
class Heartless(BossModule module) : Components.StandardAOEs(module, AID.Heartless, new AOEShapeRect(60, 5.5f));
class BleedPuddle(BossModule module) : Components.GenericAOEs(module)
{
    readonly List<(Actor, DateTime)> _squares = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _squares.Select(s => new AOEInstance(new AOEShapeRect(5.5f, 5.5f, 5.5f), s.Item1.Position, s.Item1.Rotation, s.Item2));

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.BleedPuddle)
        {
            if (actor.TimelineState == 0x10)
                _squares.Add((actor, WorldState.FutureTime(3.4f)));
            if (actor.TimelineState == 1)
                _squares.RemoveAll(s => s.Item1 == actor);
        }
    }
}
class ColdbloodProximity(BossModule module) : Components.ProximityAOEs(module, AID.ColdbloodProximity, 35);

class ColdbloodDonut(BossModule module) : Components.StandardAOEs(module, AID.ColdbloodDonut, new AOEShapeDonut(6, 66));

class Unrelenting(BossModule module) : Components.StandardAOEs(module, AID.Unrelenting, new AOEShapeCone(60, 10.Degrees()));

class Shade(BossModule module) : Components.Adds(module, (uint)OID.Shade, 1, true)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var target in hints.PotentialTargets.Where(t => t.Actor.OID == ObjectID))
        {
            target.Priority = Priority;
            target.ForbidDOTs = true;
            if (!target.Actor.Position.InCircle(Module.PrimaryActor.Position, 8))
                target.DesiredPosition = Module.PrimaryActor.Position;
        }
    }
}
class ShardOfEmptiness(BossModule module) : Components.Adds(module, (uint)OID.ShardOfEmptiness, 1, true);

class DarkUltima(BossModule module) : Components.RaidwideCast(module, AID.DarkUltima);

// can't use a standard AOE component because player-initiated casts are ignored
class SelfDetonate(BossModule module) : Components.GenericAOEs(module, AID.SelfDetonate)
{
    readonly List<Actor> Casters = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Casters.Select(c => new AOEInstance(new AOEShapeCircle(6.5f), c.Position, c.Rotation, Module.CastFinishAt(c.CastInfo)));

    public override void Update()
    {
        foreach (var a in WorldState.Actors)
            if (a.CastInfo?.IsSpell(AID.SelfDetonate) == true && !Casters.Contains(a))
                Casters.Add(a);

        Casters.RemoveAll(c => c.CastInfo == null);
    }
}

class A15ArgathThadalfusStates : StateMachineBuilder
{
    public A15ArgathThadalfusStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<CripplingBlow>()
            .ActivateOnEnter<CrushWeapon>()
            .ActivateOnEnter<Soulfix>()
            .ActivateOnEnter<DivineCommandmentFlee>()
            .ActivateOnEnter<DivineCommandmentTurn>()
            .ActivateOnEnter<FireIV>()
            .ActivateOnEnter<Heartless>()
            .ActivateOnEnter<HeartlessBait>()
            .ActivateOnEnter<BleedPuddle>()
            .ActivateOnEnter<ColdbloodProximity>()
            .ActivateOnEnter<ColdbloodDonut>()
            .ActivateOnEnter<Shade>()
            .ActivateOnEnter<Unrelenting>()
            .ActivateOnEnter<ShardOfEmptiness>()
            .ActivateOnEnter<DarkUltima>()
            .ActivateOnEnter<SelfDetonate>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 281, NameID = 6925)]
public class A15ArgathThadalfus(ModuleInit init) : BossModule(init, new(106, -386), new ArenaBoundsSquare(26.5f));
