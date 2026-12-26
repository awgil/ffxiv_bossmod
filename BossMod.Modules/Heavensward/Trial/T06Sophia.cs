namespace BossMod.Heavensward.Trial.T06Sophia;

public enum OID : uint
{
    Boss = 0x178A,
    Barbelo = 0x178B,
    TheSecondDemiurge = 0x178D,
    TheThirdDemiurge = 0x178E,
    TheFirstDemiurge = 0x178F,
    Helper1 = 0x19A,
    Helper2 = 0x1B2,
    ArenaTilt = 0x1EA12C,
    RingOfPain = 0x1EA199
}

public enum AID : uint
{
    AutoAttackBoss = 6534,
    AutoAttackFirst = 870,
    AutoAttackThird = 871,
    AutoAttackSecond = 872,
    QuasarVisual = 6510,
    QuasarMeteor = 6511,
    QuasarKnockbackShort = 6512,
    QuasarKnockbackLong = 6513,
    ThunderIII = 6514,
    AeroIII = 6515,
    ThunderII = 6516,
    DischordantDamnation1 = 6517,
    DischordantCleansing1 = 6518,
    DischordantDamnation2 = 6519,
    DischordantCleansing2 = 6520,
    DivineSpark = 6521,
    CureII = 6522,
    GnosticSpear = 6523,
    RingOfPain = 6524,
    VerticalKenoma = 6525,
    HorizontalKenoma = 6526,
    Revengeance = 6527,
    CloudyHeavens = 6528,
    ScalesOfWisdomStart = 6529,
    LightDew = 6530,
    BarbeloSeparate = 6531,
    BarbeloRejoin = 6532,
    Onrush = 6533,
    Cintamani = 6535,
    QuasarKnockbackMicro = 6537,
    QuasarTilt = 6732,
    QuasarProximity = 6792,
    ScalesOfWisdomRaidwide = 6881
}

public enum IconID : uint
{
    Pairs1 = 77,
    Pairs2 = 78
}

class ThunderIII(BossModule module) : Components.StandardAOEs(module, AID.ThunderIII, new AOEShapeDonut(5f, 20f));
class AeroIII(BossModule module) : Components.StandardAOEs(module, AID.AeroIII, 10f);
class ThunderII(BossModule module) : Components.StandardAOEs(module, AID.ThunderII, new AOEShapeCone(20f, 45f.Degrees()));
class QuasarProximity(BossModule module) : Components.StandardAOEs(module, AID.QuasarProximity, 15f);
class LightDew(BossModule module) : Components.SimpleGenericAOE(module, AID.LightDew, new AOEShapeRect(55f, 9f))
{
    private DateTime _pending;

    public override void Update()
    {
        if (_pending != default && Predicted == null && Module.Enemies(OID.Barbelo).FirstOrDefault() is { } b && Math.Abs(b.Position.Z - Arena.Center.Z) >= 12f)
            Predict(b.Position - 3.1f * b.Rotation.ToDirection(), b.Rotation, _pending);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _pending = default;
            Predict(spell.LocXZ, spell.Rotation, Module.CastFinishAt(spell));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.BarbeloSeparate)
            _pending = WorldState.FutureTime(5.1f);
    }
}

class Onrush(BossModule module) : Components.SimpleGenericAOE(module, AID.Onrush, new AOEShapeRect(55f, 8f))
{
    private bool _armed = true;

    public override void Update()
    {
        var boss = Module.PrimaryActor;
        if (boss.IsTargetable)
        {
            _armed = true;
        }
        else if (_armed && Predicted == null && Math.Abs(boss.Position.X - Arena.Center.X) > 18f)
        {
            Predict(boss.Position - 3f * boss.Rotation.ToDirection(), boss.Rotation, WorldState.FutureTime(3.1f));
            _armed = false;
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _armed = false;
            Predict(spell.LocXZ, spell.Rotation, Module.CastFinishAt(spell));
        }
    }
}
class CloudyHeavens(BossModule module) : Components.RaidwideCast(module, AID.CloudyHeavens);
class DivineSpark(BossModule module) : Components.CastGaze(module, AID.DivineSpark);
class CureII(BossModule module) : Components.CastInterruptHint(module, AID.CureII);
class GnosticSpear(BossModule module) : Components.StandardAOEs(module, AID.GnosticSpear, new AOEShapeRect(20.75f, 2f));

class RingOfPainCast(BossModule module) : Components.StandardAOEs(module, AID.RingOfPain, 5);
class RingOfPain(BossModule module) : Components.VoidzoneAtCastTarget(module, 5, AID.RingOfPain, OID.RingOfPain, 1.7f, a => a.EventState == 7);

class SecondDemiurge(BossModule module) : Components.Adds(module, (uint)OID.TheSecondDemiurge, 3);
class ThirdDemiurge(BossModule module) : Components.Adds(module, (uint)OID.TheThirdDemiurge, 2);
class Demiurges(BossModule module) : Components.DirectionalParry(module, (uint)OID.TheFirstDemiurge)
{
    protected override int GetNormalPriority(int slot, Actor player, Actor target) => 1;

    private bool FacingWithFrontBlocked(Actor actor) => ActiveActors.Any(a => a.TargetID == actor.InstanceID && _actorStates.TryGetValue(a.InstanceID, out var s) && ((Side)(s | s >> 4) & Side.Front) != Side.None);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (FacingWithFrontBlocked(actor))
            hints.Add("Stop attacking the First Demiurge!", ActiveActors.Any(a => a.InstanceID == actor.TargetID));
        else
            base.AddHints(slot, actor, hints);
    }

    private static Side KenomaSides(ActorCastInfo spell) => (AID)spell.Action.ID switch
    {
        AID.VerticalKenoma => Side.Front | Side.Back,
        AID.HorizontalKenoma => Side.Left | Side.Right,
        _ => Side.None
    };

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        var sides = KenomaSides(spell);
        if (sides != Side.None)
            PredictParrySide(caster.InstanceID, sides);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        var sides = KenomaSides(spell);
        if (sides != Side.None)
            _actorStates[caster.InstanceID] = (int)sides;
    }
}

class Pairs(BossModule module) : BossComponent(module)
{
    private const float Radius = 1.7f;
    private BitMask _black;
    private BitMask _white;
    private DateTime _activation;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID is not (IconID.Pairs1 or IconID.Pairs2) || !Raid.TryFindSlot(actor.InstanceID, out var slot))
            return;
        if (iconID == (uint)IconID.Pairs1)
            _black.Set(slot);
        else
            _white.Set(slot);
        _activation = WorldState.FutureTime(5.1f);
    }

    public override void Update()
    {
        if (_activation != default && WorldState.CurrentTime > _activation.AddSeconds(0.5f))
        {
            _black.Reset();
            _white.Reset();
            _activation = default;
        }
    }

    private BitMask Partners(int slot) => _black[slot] ? _white : _white[slot] ? _black : default;
    private bool Paired(int slot, Actor actor) => Raid.WithSlot().Exclude(slot).IncludedInMask(Partners(slot)).InRadius(actor.Position, Radius).Any();

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Partners(slot).Any())
            hints.Add("Stack with opposite color!", !Paired(slot, actor));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var partners = Raid.WithSlot().IncludedInMask(Partners(slot)).ToList();
        if (partners.Count == 0)
            return;
        var reach = 6 * Math.Max(0, (float)(_activation - WorldState.CurrentTime).TotalSeconds) + Radius;
        var own = (_black[slot] ? _black : _white) & ~BitMask.Build(slot);
        var open = partners.Where(p => p.Item2.Position.InCircle(actor.Position, reach) && !Raid.WithSlot().IncludedInMask(own).InRadius(p.Item2.Position, Radius).Any()).ToList();
        hints.AddForbiddenZone(ShapeDistance.Union([.. (open.Count > 0 ? open : partners).Select(p => ShapeDistance.Circle(p.Item2.Position, Radius - 0.7f))]).Inverted(), _activation);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (_, p) in Raid.WithSlot().IncludedInMask(Partners(pcSlot)))
            Arena.AddCircle(p.Position, Radius, ArenaColor.Safe);
    }
}

abstract class Tilt(BossModule module, bool walls) : Components.Knockback(module, AID.QuasarTilt, stopAtWall: walls)
{
    protected const float DistanceShort = 19;
    protected const float DistanceLong = 25;
    protected float Distance;
    protected Angle Direction;
    protected DateTime Activation;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (Distance > 0)
            yield return new(Module.Center, Distance, Activation, null, Direction, Kind.DirForward);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
            Distance = 0;
    }
}

class ScalesOfWisdom(BossModule module) : Tilt(module, true)
{
    private bool _active;
    private int _tilts;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.ScalesOfWisdomStart:
                _active = true;
                _tilts = 0;
                Distance = DistanceShort;
                Direction = -90.Degrees();
                Activation = WorldState.FutureTime(7.9f);
                break;
            case AID.QuasarTilt:
                if (_active && ++_tilts == 1)
                {
                    Distance = DistanceShort;
                    Direction = 90.Degrees();
                    Activation = WorldState.FutureTime(5);
                }
                break;
            case AID.ScalesOfWisdomRaidwide:
                _active = false;
                break;
        }
    }
}

class Quasar(BossModule module) : Tilt(module, false)
{
    public override PointTest DestinationOutOfBounds(int slot, Actor actor) => new(p => ~p.InRect(Arena.Center, new WDir(0, 1), 15, 15, 18));

    private int _left;
    private int _right;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID != AID.QuasarMeteor)
            return;
        if (spell.LocXZ.X < Module.Center.X)
            ++_left;
        else
            ++_right;
        var diff = Math.Abs(_left - _right);
        Distance = diff == 0 ? 0 : diff == 1 ? DistanceShort : DistanceLong;
        Direction = (_left > _right ? -90 : 90).Degrees();
        Activation = Module.CastFinishAt(spell, 0.7f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
        {
            _left = 0;
            _right = 0;
        }
    }
}

class T06SophiaStates : StateMachineBuilder
{
    public T06SophiaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<RingOfPain>()
            .ActivateOnEnter<RingOfPainCast>()
            .ActivateOnEnter<Demiurges>()
            .ActivateOnEnter<SecondDemiurge>()
            .ActivateOnEnter<ThirdDemiurge>()
            .ActivateOnEnter<Pairs>()
            .ActivateOnEnter<ScalesOfWisdom>()
            .ActivateOnEnter<Quasar>()
            .ActivateOnEnter<ThunderIII>()
            .ActivateOnEnter<AeroIII>()
            .ActivateOnEnter<ThunderII>()
            .ActivateOnEnter<QuasarProximity>()
            .ActivateOnEnter<LightDew>()
            .ActivateOnEnter<Onrush>()
            .ActivateOnEnter<CloudyHeavens>()
            .ActivateOnEnter<DivineSpark>()
            .ActivateOnEnter<CureII>()
            .ActivateOnEnter<GnosticSpear>();
    }
}

[ModuleInfo(Contributors = "LTS & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 183, NameID = 5199)]
public class T06Sophia(ModuleInit init) : BossModule(init, default, new ArenaBoundsRect(20f, 15f));
