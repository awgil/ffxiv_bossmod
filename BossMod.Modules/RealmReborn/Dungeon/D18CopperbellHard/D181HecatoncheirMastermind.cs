namespace BossMod.RealmReborn.Dungeon.D18CopperbellHard.D181HecatoncheirMastermind;

public enum OID : uint
{
    Boss = 0x947, // R1.900, x1
    SprigganMiner = 0x929, // R0.600, x22
    MiningDross = 0x948, // R0.500, x3
    MiningDross1 = 0x949, // R0.500, x3
    MiningDross2 = 0x94A, // R0.500, x3
    Flambeau = 0x94B, // R0.600, x3
    HecatoncheirRockvaulter = 0x94C, // R1.710, x2
    SprigganMiner1 = 0x955, // R0.600, x10
    BrawnyMiner = 0x97A, // R0.500, x1
    StrandedMiner = 0x97B, // R0.500, x1
    StrandedMiner1 = 0x97C, // R0.500, x1
    StrandedMiner2 = 0x97D, // R0.500, x1
    BridgeFire1 = 0x1E8FB2, // R2.000, EventObj type, fire along the bridge at (76,-91), lit by the first Dark Fire III
    BridgeFire2 = 0x1E8FB3, // R2.000, EventObj type, at (84,-78), the second
    BridgeFire3 = 0x1E8FB4, // R2.000, EventObj type, at (85,-64), the third
    BridgeFire4 = 0x1E8FB5, // R2.000, EventObj type, at (72,-49), never lit in three runs
    Actor1E8FE0 = 0x1E8FE0, // R2.000, x2, EventObj type
    Actor1E8FEB = 0x1E8FEB, // R2.000, x2, EventObj type
    Actor1E8FEC = 0x1E8FEC, // R2.000, x2, EventObj type
}

public enum AID : uint
{
    Overpower = 720, // HecatoncheirRockvaulter->self, 2.5s cast, range 6+R 90-degree cone
    FluidSpread = 725, // MiningDross->player, no cast, single-target
    FluidSpread1 = 726, // MiningDross1->player, no cast, single-target
    AutoAttack = 870, // HecatoncheirRockvaulter->player, no cast, single-target
    AutoAttack1 = 872, // MiningDross/MiningDross1/MiningDross2/Flambeau->player, no cast, single-target
    Blizzard = 967, // Boss->player, 1.0s cast, single-target
    GrandSlam = 989, // Boss->self, no cast, range 6+R ?-degree cone
    DarkFireIII = 1679, // Boss->location, 3.5s cast, range 5 circle
    SelfDestruct = 1680, // Flambeau->self, 10.0s cast, range 20 circle
}

class Overpower(BossModule module) : Components.StandardAOEs(module, AID.Overpower, new AOEShapeCone(7.71f, 45.Degrees()));
class DarkFireIII(BossModule module) : Components.StandardAOEs(module, AID.DarkFireIII, 5);

class BridgeFire(BossModule module) : Components.GenericAOEs(module, AID.DarkFireIII)
{
    private static readonly AOEShapeRect _south = new(50, 50);
    private const float Everything = 100;
    private readonly List<(float EdgeZ, DateTime Lights)> _fires = [];

    private static float EdgeZ(OID fire) => fire switch
    {
        OID.BridgeFire1 => -86.0f,
        OID.BridgeFire2 => -72.35f,
        OID.BridgeFire3 => -56.5f,
        _ => Everything
    };

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
        => _fires.Select(f => new AOEInstance(_south, new(Module.Center.X, f.EdgeZ == Everything ? Module.Center.Z + 50 : f.EdgeZ + 0.5f), 180.Degrees(), f.Lights, Risky: f.EdgeZ != Everything));

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_fires.Any(f => f.EdgeZ == Everything))
            hints.Add("The whole bridge burns: finish him!");
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action != WatchedAction)
            return;
        var fire = WorldState.Actors.Where(a => (OID)a.OID is OID.BridgeFire1 or OID.BridgeFire2 or OID.BridgeFire3 or OID.BridgeFire4).MinBy(a => (a.Position - spell.LocXZ).LengthSq());
        if (fire != null && fire.Position.InCircle(spell.LocXZ, 10))
            _fires.Add((EdgeZ((OID)fire.OID), WorldState.FutureTime(5.5f)));
    }
}
class SelfDestruct(BossModule module) : Components.CastHint(module, AID.SelfDestruct, "Kill the Flambeau!", true);
class Flambeau(BossModule module) : Components.Adds(module, (uint)OID.Flambeau, 1);

class D181HecatoncheirMastermindStates : StateMachineBuilder
{
    public D181HecatoncheirMastermindStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Overpower>()
            .ActivateOnEnter<DarkFireIII>()
            .ActivateOnEnter<BridgeFire>()
            .ActivateOnEnter<SelfDestruct>()
            .ActivateOnEnter<Flambeau>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 18, NameID = 2282)]
public class D181HecatoncheirMastermind(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(81.1f, -70.2f);
    private static readonly ArenaBoundsCustom ArenaShape = new(29, new([new RelPolygonWithHoles([new(-13.46f, -22.8f), new(-7.24f, -22.8f), new(-6.99f, -23.8f), new(-3.86f, -23.8f), new(-3.6f, -14.39f), new(-2.42f, -11.57f), new(-1.32f, -10.47f), new(0.99f, -9.55f), new(10.96f, -9.55f), new(11.21f, -9.05f), new(13.2f, -9.05f), new(14.4f, -10.26f), new(14.4f, -1.74f), new(13.36f, 2.41f), new(11.5f, 5.07f), new(8.58f, 6.93f), new(2.33f, 7.92f), new(-0.73f, 10.04f), new(-1.6f, 11.57f), new(-1.6f, 15.03f), new(-2.91f, 18.97f), new(-6.59f, 22.65f), new(-10.79f, 23.7f), new(-14.35f, 23.7f), new(-14.35f, 19.88f), new(-9.72f, 19.95f), new(-7.39f, 18.78f), new(-5.58f, 16.74f), new(-5.09f, 12.09f), new(-3.78f, 8.43f), new(-1.14f, 5.78f), new(2.28f, 4.21f), new(6.51f, 3.95f), new(8.35f, 3.03f), new(10.2f, 0.96f), new(10.89f, -1.59f), new(10.67f, -6.05f), new(1.31f, -6.05f), new(-3.38f, -7.87f), new(-5.01f, -9.5f), new(-6.85f, -12.91f), new(-7.08f, -19.07f), new(-13.46f, -19.3f)])]));
}
