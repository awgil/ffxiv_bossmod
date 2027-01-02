namespace BossMod.Stormblood.Dungeon.D11FractalContinuumHard.D111Motherbit;

public enum OID : uint
{
    Boss = 0x20C6, // R2.700, x1
    PrototypeBit = 0x20C7, // R1.200, x10
    GravityVoidzone = 0x1E91C1, // R0.500, x0 (spawn during fight), EventObj type
    Helper = 0x18D6 // R0.500, x42, Helper type
}

public enum AID : uint
{
    AutoAttack = 10147, // Boss->player, no cast, single-target
    ElectrochemicalTransfer = 10148, // Boss->self, 3.0s cast, range 30 circle, powers the bits
    CitadelBuster = 10149, // Boss->self, 8.0s cast, range 20+R width 8 rect
    AllaganGravity = 10150, // Boss->location, 3.0s cast, range 6 circle
    FalseGravity = 10151, // Helper->location, no cast, range 5 circle, voidzone detonating
    DiffractiveLaser = 10152, // PrototypeBit->self, 2.5s cast, range 45+R width 4 rect
    DiffractiveLaserWall = 10153, // PrototypeBit->self, 8.0s cast, range 45+R width 4 rect
    AetherochemicalLaser = 10154, // PrototypeBit->player, no cast, single-target
    Reposition = 10155, // PrototypeBit->location, no cast, single-target
    Hypercurrent = 10156 // Helper->player, no cast, single-target, crossing the bit wall
}

public enum TetherID : uint
{
    BitWall = 60, // PrototypeBit->PrototypeBit
    ElectrochemicalTransfer = 73 // PrototypeBit->Boss
}

class AllaganGravity(BossModule module) : Components.StandardAOEs(module, AID.AllaganGravity, 6);
class GravityVoidzone(BossModule module) : Components.Voidzone(module, 6, OID.GravityVoidzone);
class DiffractiveLaser(BossModule module) : Components.StandardAOEs(module, AID.DiffractiveLaser, new AOEShapeRect(46.2f, 2));

class CitadelBuster(BossModule module) : Components.GenericAOEs(module, AID.CitadelBuster)
{
    private AOEInstance? _side;
    private AOEInstance? _wall;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_side is { } side)
            yield return side;
        if (_wall is { } wall)
            yield return wall;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            _side = new(new AOEShapeRect(20, 20), Module.Center, spell.Rotation, WorldState.FutureTime(3.3f));
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _side = null;
        }
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.BitWall && WorldState.Actors.Find(tether.Target) is { } target)
            _wall = new(new AOEShapeRect(20, 2.5f, 20), Module.Center, Angle.FromDirection(target.Position - source.Position), WorldState.FutureTime(4.2f));
    }

    public override void OnUntethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.BitWall)
            _wall = null;
    }
}

class D111MotherbitStates : StateMachineBuilder
{
    public D111MotherbitStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<AllaganGravity>()
            .ActivateOnEnter<GravityVoidzone>()
            .ActivateOnEnter<DiffractiveLaser>()
            .ActivateOnEnter<CitadelBuster>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 285, NameID = 7056)]
public class D111Motherbit(ModuleInit init) : BossModule(init, new(0, -350), new ArenaBoundsSquare(19.5f));
