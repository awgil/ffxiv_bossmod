namespace BossMod.Stormblood.Dungeon.D10HellsLid.D102Kamaitachi;

public enum OID : uint
{
    Boss = 0x20BD, // R4.200, x1
    TsumujiKaze = 0x20BE, // R1.200, x4
    Northerly = 0x20F1, // R0.600, x5
    Gale = 0x20F2, // R1.000, x4
    Helper = 0x18D6 // R0.500, x62, Helper type
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    Aero = 969, // TsumujiKaze->player, 1.0s cast, single-target
    Tornado = 9342, // TsumujiKaze->location, 5.0s cast, range 6 circle
    WhippingWhittret = 10182, // Boss->player, no cast, single-target
    ThePatientBlade = 10183, // Boss->self, 5.0s cast, range 40+R 180-degree cone
    CirclingWinds = 10184, // Boss->self, 5.0s cast, range 10-20 donut
    RollingWinds = 10185, // Boss->self, 5.0s cast, range 80+R width 10 rect
    WhisperInTheWind = 10186, // Boss->self, 3.0s cast, single-target
    ReapersGale = 10187, // Boss->self, 5.0s cast, range 40+R circle, proximity
    LateHarvest = 10188, // Boss->location, no cast, width 10 rect charge
    Windage = 10189, // Northerly->self, no cast, range 4 circle
    TheStormsGrip = 10190, // Helper->player, no cast, single-target, hits anyone near a gale every ~1s
    Jump = 10319, // Boss->location, no cast, single-target
    ReapersGaleVisual = 10599 // Helper->self, 5.0s cast, range 45+R circle
}

public enum TetherID : uint
{
    LateHarvest = 72 // Gale->Gale
}

class ThePatientBlade(BossModule module) : Components.StandardAOEs(module, AID.ThePatientBlade, new AOEShapeCone(44.2f, 90.Degrees()));
class CirclingWinds(BossModule module) : Components.StandardAOEs(module, AID.CirclingWinds, new AOEShapeDonut(10, 20));
class RollingWinds(BossModule module) : Components.StandardAOEs(module, AID.RollingWinds, new AOEShapeRect(84.2f, 5));
class ReapersGale(BossModule module) : Components.ProximityAOEs(module, AID.ReapersGale, 25);
class Tornado(BossModule module) : Components.StandardAOEs(module, AID.Tornado, 6);
class Windage(BossModule module) : Components.Voidzone(module, 4, OID.Northerly, a => a.IsDead);
class TsumujiKaze(BossModule module) : Components.Adds(module, (uint)OID.TsumujiKaze, 1);

class TheStormsGrip(BossModule module) : Components.GenericAOEs(module, AID.TheStormsGrip, "GTFO from tornado!")
{
    private readonly List<(Actor Gale, Angle End)> _gales = [];
    private static readonly AOEShapeCircle _shape = new(3.5f);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (gale, end) in _gales)
        {
            yield return new(_shape, gale.Position, default, default, ArenaColor.Danger);

            if (Path(gale, end, 0, 20) is var (shape, dir))
                yield return new(shape, Arena.Center, dir, WorldState.FutureTime(1.5f));
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var (gale, end) in _gales)
            if (Path(gale, end, 20, 77) is var (shape, dir))
                hints.AddForbiddenZone(shape, Arena.Center, dir, WorldState.FutureTime(4.5f));
    }

    private (AOEShapeDonutSector, Angle)? Path(Actor gale, Angle end, float from, float to)
    {
        var cur = Angle.FromDirection(gale.Position - Arena.Center);
        var left = (cur - end).Normalized().Deg;
        var half = (Math.Min(to, left + 12) - from) * 0.5f;
        return left > 1 && half > 1 ? (new(13.5f, 20.5f, half.Degrees()), cur - (from + half).Degrees()) : null;
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Gale)
            _gales.Add((actor, Angle.FromDirection(actor.Position - Arena.Center) - 65.Degrees()));
    }

    public override void OnActorDestroyed(Actor actor) => _gales.RemoveAll(g => g.Gale == actor);

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (id == 0x8F)
            _gales.RemoveAll(g => g.Gale == actor);
    }
}

class LateHarvest(BossModule module) : Components.GenericAOEs(module, AID.LateHarvest)
{
    private readonly List<(Actor From, Actor To, DateTime Activation)> _dashes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (from, to, activation) in _dashes)
        {
            var dir = to.Position - from.Position;
            yield return new(new AOEShapeRect(dir.Length(), 5), from.Position, Angle.FromDirection(dir), activation);
        }
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.LateHarvest && WorldState.Actors.Find(tether.Target) is { } target)
            _dashes.Add((source, target, WorldState.FutureTime(6.1f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.LateHarvest)
        {
            ++NumCasts;
            var hit = _dashes.FindIndex(d => d.To.Position.AlmostEqual(spell.TargetXZ, 2));
            if (hit >= 0)
                _dashes.RemoveAt(hit);
        }
    }
}

class D102KamaitachiStates : StateMachineBuilder
{
    public D102KamaitachiStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<ThePatientBlade>()
            .ActivateOnEnter<CirclingWinds>()
            .ActivateOnEnter<RollingWinds>()
            .ActivateOnEnter<ReapersGale>()
            .ActivateOnEnter<Tornado>()
            .ActivateOnEnter<Windage>()
            .ActivateOnEnter<TsumujiKaze>()
            .ActivateOnEnter<TheStormsGrip>()
            .ActivateOnEnter<LateHarvest>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 284, NameID = 6995)]
public class D102Kamaitachi(ModuleInit init) : BossModule(init, new(59, -120), arena)
{
    private static readonly ArenaBoundsCustom arena = new(19.5f, new PolygonClipper().Simplify(new(CurveApprox.Circle(19.5f, 0.05f).Select(p => new WDir(p.X, Math.Clamp(p.Z, -18.13f, 17.93f))))));
}
