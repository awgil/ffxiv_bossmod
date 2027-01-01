namespace BossMod.Shadowbringers.Trial.T06EmeraldWeapon;

public enum OID : uint
{
    Boss = 0x303A, // R6.996, x1, phase 1
    BossP2 = 0x3153, // R6.996, x1
    Helper = 0x233C, // R0.500, x23, Helper type
    MagneticMine = 0x303D, // R2.040, spawns in sets of 3
    Energy = 0x303C, // R0.500, orbs released by claw bits
    ClawBit = 0x303E, // R1.000
    ClawBit2 = 0x303B, // R1.000
    Bitblade = 0x3163, // R1.000
    Bitblade2 = 0x3162, // R1.000
    ImperialImage = 0x303F, // R0.850
    BlackWolfsImage = 0x2DD0, // R1.000
    CrusherNorth = 0x316D, // R6.996
    CrusherWest = 0x316E, // R6.996
}

public enum AID : uint
{
    PrimusTerminusEstCircle = 19262, // Bitblade2->self, 10.7s cast, range 5 circle
    OuterRing = 20380, // Helper->self, 4.7s cast, range 7-30 donut
    HeatRayFirst = 20381, // Helper->self, 5.7s cast, range 25 60-degree cone
    RingFar = 20503, // Helper->self, 2.5s cast, range 20-25 donut
    RingNear = 20504, // Helper->self, 2.5s cast, range 15-20 donut
    EmeraldBeamCW = 21802, // Boss->self, 5.7s cast, visual
    EmeraldBeamCCW = 21808, // Boss->self, 5.7s cast, visual
    HeatRayCW1 = 21810, // Helper->self, no cast, range 25 60-degree cone
    HeatRayCW2 = 21811, // Helper->self, no cast, range 25 60-degree cone
    PhotonLaserIn = 21812, // Helper->self, 2.7s cast, range 12 circle
    DivideEtImpera = 21813, // Boss->self, 4.7s cast, tankbuster
    PhotonLaserMiddle = 21814, // Helper->self, 2.7s cast, range 10-17 donut
    PhotonLaserOut = 21816, // Helper->self, 2.7s cast, range 16-23 donut
    DivideEtImperaP2 = 21817, // BossP2->self, 4.7s cast, tankbuster
    Split = 21818, // Boss->self, 2.7s cast
    EmeraldCrusher = 21820, // CrusherNorth/West->self, 6.7s cast, range 6 circle
    EmeraldCrusherKnockback = 21822, // Helper->self, 0.7s cast, knockback 18
    Sidescathe1 = 21823, // Boss->self, 3.7s cast, range 50 width 25 rect
    Sidescathe2 = 21824, // Boss->self, 3.7s cast, range 50 width 25 rect
    Sidescathe3 = 21825, // Boss->self, 3.7s cast, range 50 width 25 rect
    Sidescathe4 = 21826, // Boss->self, 3.7s cast, range 50 width 25 rect
    PulseLaser = 21832, // Helper->self, 2.7s cast, range 50 width 6 rect
    Aetheroplasm = 21841, // Energy->self, no cast, range 4 circle
    EmeraldShot = 21844, // Boss->player, 4.7s cast, tankbuster
    OptimizedUltima = 21845, // Boss->self, 4.7s cast, raidwide
    ShotsFired = 21855, // ImperialImage->self, 1.7s cast, range 50 width 5 rect
    PrimusTerminusEst = 21859, // Bitblade->self, no cast, range 50 width 5 rect, knockback 30
    SecundusTerminusEst1 = 21864, // Bitblade2->players, no cast, range 5 circle
    SecundusTerminusEst2 = 21865, // Bitblade->players, no cast, range 5 circle
    SecundusTerminusEstCross = 21866, // Helper->self, 6.7s cast, range 25 width 10 cross
    TertiusTerminusEst = 21868, // Bitblade->self, 2.7s cast, range 5 circle
    TertiusTerminusEstCross = 21869, // Helper->self, 6.7s cast, range 25 width 10 cross
    DivideEtImperaCone = 21871, // Helper->self, 5.7s cast, range 40 30-degree cone
    Explosion = 23300, // MagneticMine->self, no cast, range 12 circle
    OptimizedUltimaP2 = 23311, // BossP2->self, 4.7s cast, raidwide
    HeatRayCCW1 = 23460, // Helper->self, no cast, range 25 60-degree cone
    HeatRayCCW2 = 23461, // Helper->self, no cast, range 25 60-degree cone
}

public enum IconID : uint
{
    RotateCW = 167, // Boss
    RotateCCW = 168, // Boss
    Tankbuster = 218, // player
    PrimusTerminusEst = 247, // player
    SecundusTerminusEst1 = 253, // player
    SecundusTerminusEst2 = 254, // player
}

public enum TetherID : uint
{
    Magnetism = 38, // MagneticMine->MagneticMine
}

class EmeraldShot(BossModule module) : Components.SingleTargetCast(module, AID.EmeraldShot);
class DivideEtImpera(BossModule module) : Components.CastHint(module, AID.DivideEtImpera, "Tankbuster");
class DivideEtImperaP2(BossModule module) : Components.CastHint(module, AID.DivideEtImperaP2, "Tankbuster");
class DivideEtImperaCone(BossModule module) : Components.StandardAOEs(module, AID.DivideEtImperaCone, new AOEShapeCone(40, 15.Degrees()));
class OptimizedUltima(BossModule module) : Components.RaidwideCast(module, AID.OptimizedUltima);
class OptimizedUltimaP2(BossModule module) : Components.RaidwideCast(module, AID.OptimizedUltimaP2);

class HeatRay(BossModule module) : Components.GenericRotatingAOE(module)
{
    private static readonly AOEShapeCone Shape = new(25, 30.Degrees());

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        var increment = (IconID)iconID switch
        {
            IconID.RotateCW => -15.Degrees(),
            IconID.RotateCCW => 15.Degrees(),
            _ => default
        };
        if (increment == default)
            return;
        for (var i = 0; i < 2; ++i)
            Sequences.Add(new(Shape, Module.Center, (180 * i).Degrees(), increment, WorldState.FutureTime(6), 0.45f, 24, 3));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var s in Sequences)
        {
            var spot = Module.Center + 7 * (s.Rotation - (s.Increment.Rad > 0 ? 50 : -50).Degrees()).ToDirection();
            hints.GoalZones.Add(p => VV.Max(VFloat.Zero, VFloat.One - (p - spot).Length() / 4) * 5);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.HeatRayFirst or AID.HeatRayCW1 or AID.HeatRayCW2 or AID.HeatRayCCW1 or AID.HeatRayCCW2)
        {
            var index = Sequences.FindIndex(s => s.Rotation.AlmostEqual(spell.Rotation, 0.1f));
            if (index >= 0)
                AdvanceSequence(index, WorldState.CurrentTime);
        }
    }
}

class PhotonLaserIn(BossModule module) : Components.StandardAOEs(module, AID.PhotonLaserIn, 12);
class PhotonLaserMiddle(BossModule module) : Components.StandardAOEs(module, AID.PhotonLaserMiddle, new AOEShapeDonut(10, 17));
class PhotonLaserOut(BossModule module) : Components.StandardAOEs(module, AID.PhotonLaserOut, new AOEShapeDonut(16, 23));
class RingFar(BossModule module) : Components.StandardAOEs(module, AID.RingFar, new AOEShapeDonut(20, 25));
class RingNear(BossModule module) : Components.StandardAOEs(module, AID.RingNear, new AOEShapeDonut(15, 20));
class OuterRing(BossModule module) : Components.StandardAOEs(module, AID.OuterRing, new AOEShapeDonut(7, 30));

class Explosion(BossModule module) : Components.GenericAOEs(module, AID.Explosion)
{
    private static readonly AOEShapeCircle Shape = new(12);
    private readonly Dictionary<ulong, WPos> _destinations = [];
    private DateTime _activation;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_activation == default)
            yield break;
        foreach (var mine in Module.Enemies(OID.MagneticMine).Where(m => !m.IsDestroyed))
            yield return new(Shape, _destinations.TryGetValue(mine.InstanceID, out var dest) ? dest : mine.Position, default, _activation);
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Magnetism && WorldState.Actors.Find(tether.Target) is var target && target != null)
        {
            _destinations[source.InstanceID] = source.Position + 7 * (source.Position - target.Position).Normalized();
            _destinations[target.InstanceID] = target.Position + 7 * (target.Position - source.Position).Normalized();
            _activation = WorldState.FutureTime(8.4f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Explosion)
        {
            _destinations.Clear();
            _activation = default;
        }
    }
}

class Sidescathe1(BossModule module) : Components.StandardAOEs(module, AID.Sidescathe1, new AOEShapeRect(50, 12.5f));
class Sidescathe2(BossModule module) : Components.StandardAOEs(module, AID.Sidescathe2, new AOEShapeRect(50, 12.5f));
class Sidescathe3(BossModule module) : Components.StandardAOEs(module, AID.Sidescathe3, new AOEShapeRect(50, 12.5f));
class Sidescathe4(BossModule module) : Components.StandardAOEs(module, AID.Sidescathe4, new AOEShapeRect(50, 12.5f));
class EmeraldCrusher(BossModule module) : Components.StandardAOEs(module, AID.EmeraldCrusher, 6);

class EmeraldCrusherKnockback(BossModule module) : Components.Knockback(module, AID.EmeraldCrusherKnockback)
{
    private Source? _source;

    public override IEnumerable<Source> Sources(int slot, Actor actor) => Utils.ZeroOrOne(_source);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EmeraldCrusher)
            _source = new(caster.Position, 18, Module.CastFinishAt(spell, 0.2f));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.EmeraldCrusherKnockback)
            _source = null;
    }
}

class PulseLaser(BossModule module) : Components.StandardAOEs(module, AID.PulseLaser, new AOEShapeRect(50, 3));
class Aetheroplasm(BossModule module) : Components.Voidzone(module, 4, OID.Energy);
class ShotsFired(BossModule module) : Components.GenericAOEs(module, AID.ShotsFired)
{
    private readonly List<(ulong Caster, WPos Origin, Angle Rotation, DateTime Activation)> _lines = [];

    private static readonly AOEShapeRect _shape = new(50, 2.5f);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var line in _lines)
        {
            if (line.Activation > _lines[0].Activation.AddSeconds(1))
                yield break;
            yield return new(_shape, line.Origin, line.Rotation, line.Activation);
        }
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if ((OID)actor.OID != OID.ImperialImage || id != 0x11D1)
            return;
        var offset = actor.Position - Module.Center;
        var rotation = MathF.Abs(offset.X) > MathF.Abs(offset.Z) ? (offset.X < 0 ? 90 : -90).Degrees() : (offset.Z < 0 ? 0 : 180).Degrees();
        _lines.Add((actor.InstanceID, actor.Position, rotation, WorldState.FutureTime(10)));
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action != WatchedAction)
            return;
        ++NumCasts;
        var index = _lines.FindIndex(l => l.Caster == caster.InstanceID);
        if (index >= 0)
            _lines.RemoveAt(index);
    }
}

class PrimusTerminusEst(BossModule module) : Components.Knockback(module, AID.PrimusTerminusEst)
{
    private static readonly AOEShapeRect Shape = new(50, 2.5f);
    private readonly List<Actor> _targets = [];
    private DateTime _activation;

    private WPos Origin(Actor target) => new(target.Position.X, Module.Center.Z - 22);

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (_targets.Contains(actor))
            yield return new(Origin(actor), 30, _activation, Shape, default, Kind.DirForward);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var t in _targets.Where(t => t != pc))
            Shape.Draw(Arena, Origin(t), default);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.PrimusTerminusEst)
        {
            _targets.Add(actor);
            _activation = WorldState.FutureTime(9.1f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.PrimusTerminusEst)
            _targets.Clear();
    }
}
class BlackWolfsImage(BossModule module) : Components.Adds(module, (uint)OID.BlackWolfsImage, 1);
class PrimusTerminusEstCircle(BossModule module) : Components.StandardAOEs(module, AID.PrimusTerminusEstCircle, 5);

class SecundusTerminusEst1(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.SecundusTerminusEst1, AID.SecundusTerminusEst1, 5, 5.6f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.SecundusTerminusEst1 or AID.SecundusTerminusEst2)
            Spreads.Clear();
    }
}
class SecundusTerminusEst2(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.SecundusTerminusEst2, AID.SecundusTerminusEst2, 5, 5.6f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.SecundusTerminusEst1 or AID.SecundusTerminusEst2)
            Spreads.Clear();
    }
}
class SecundusTerminusEstCross(BossModule module) : Components.StandardAOEs(module, AID.SecundusTerminusEstCross, new AOEShapeCross(25, 5));
class TertiusTerminusEst(BossModule module) : Components.StandardAOEs(module, AID.TertiusTerminusEst, 5);
class TertiusTerminusEstCross(BossModule module) : Components.StandardAOEs(module, AID.TertiusTerminusEstCross, new AOEShapeCross(25, 5));

class ArenaChanges(BossModule module) : BossComponent(module)
{
    public override void OnMapEffect(byte index, uint state)
    {
        ArenaBounds? bounds = (index, state) switch
        {
            (0, 0x00020001) => new ArenaBoundsCircle(19.5f),
            (0, 0x00200010) => new ArenaBoundsCircle(14.5f),
            (1, 0x00020001) => new ArenaBoundsSquare(20),
            _ => null
        };
        if (bounds != null)
            Arena.Bounds = bounds;
    }
}

class T06EmeraldWeaponStates : StateMachineBuilder
{
    public T06EmeraldWeaponStates(BossModule module) : base(module)
    {
        SimplePhase(0, id => SimpleState(id, 10000, "Enrage")
            .ActivateOnEnter<EmeraldShot>()
            .ActivateOnEnter<DivideEtImpera>()
            .ActivateOnEnter<DivideEtImperaP2>()
            .ActivateOnEnter<DivideEtImperaCone>()
            .ActivateOnEnter<OptimizedUltima>()
            .ActivateOnEnter<OptimizedUltimaP2>()
            .ActivateOnEnter<HeatRay>()
            .ActivateOnEnter<PhotonLaserIn>()
            .ActivateOnEnter<PhotonLaserMiddle>()
            .ActivateOnEnter<PhotonLaserOut>()
            .ActivateOnEnter<RingFar>()
            .ActivateOnEnter<RingNear>()
            .ActivateOnEnter<OuterRing>()
            .ActivateOnEnter<Explosion>()
            .ActivateOnEnter<Sidescathe1>()
            .ActivateOnEnter<Sidescathe2>()
            .ActivateOnEnter<Sidescathe3>()
            .ActivateOnEnter<Sidescathe4>()
            .ActivateOnEnter<EmeraldCrusher>()
            .ActivateOnEnter<EmeraldCrusherKnockback>()
            .ActivateOnEnter<PulseLaser>()
            .ActivateOnEnter<Aetheroplasm>()
            .ActivateOnEnter<ShotsFired>()
            .ActivateOnEnter<BlackWolfsImage>()
            .ActivateOnEnter<PrimusTerminusEst>()
            .ActivateOnEnter<PrimusTerminusEstCircle>()
            .ActivateOnEnter<SecundusTerminusEst1>()
            .ActivateOnEnter<SecundusTerminusEst2>()
            .ActivateOnEnter<SecundusTerminusEstCross>()
            .ActivateOnEnter<TertiusTerminusEst>()
            .ActivateOnEnter<TertiusTerminusEstCross>()
            .ActivateOnEnter<ArenaChanges>(), "P1+P2")
            .Raw.Update = () => Module.PrimaryActor.IsDeadOrDestroyed && Module.Enemies(OID.BossP2).All(b => b.IsDeadOrDestroyed);
    }
}

[ModuleInfo(Contributors = "Censored", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 762, NameID = 9696)]
public class T06EmeraldWeapon(ModuleInit init) : BossModule(init, new(100, 100), new ArenaBoundsCircle(24.5f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.BossP2), ArenaColor.Enemy);
    }
}
