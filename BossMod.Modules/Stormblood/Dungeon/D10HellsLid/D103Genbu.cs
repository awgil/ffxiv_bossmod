namespace BossMod.Stormblood.Dungeon.D10HellsLid.D103Genbu;

public enum OID : uint
{
    Boss = 0x20BF, // R3.500, x1
    ChelonianGate = 0x2116, // R9.000, x0 (spawn during fight)
    Helper = 0x18D6, // R0.500, x62, Helper type
    GateCollision = 0x1EA1A1, // R2.000, EventObj type
    SinisterTide1 = 0x1EA922, // R0.500, x1, EventObj type
    SinisterTide2 = 0x1EA923, // R0.500, x1, EventObj type
    SinisterTide3 = 0x1EA924, // R0.500, x1, EventObj type
    SinisterTide4 = 0x1EA925, // R0.500, x1, EventObj type
    SinisterTide5 = 0x1EA926, // R0.500, x1, EventObj type
    ShellShower = 0x1EA927 // R0.500, x1, EventObj type
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    Caduceus = 10191, // Boss->player, no cast, single-target
    HellOfWater = 10192, // Boss->self, 3.0s cast, range 50 width 7 cross
    HellOfWasteVisual = 10193, // Boss->self, 3.0s cast, single-target
    HellOfWaste = 10194, // Helper->players, no cast, range 8 circle
    HellOfWavesGate = 10195, // Boss->self, 3.0s cast, range 40+R circle, knockback 10, then the gate goes up
    SinisterTideVisual = 10196, // Boss->self, 1.0s cast, single-target
    SinisterTide = 10197, // Helper->self, no cast, one tile
    DivineCataract = 10199, // Boss->self, no cast, range 40+R circle
    ShellShower = 10320, // Helper->self, no cast, one tile
    HellOfWaves = 10878 // Boss->self, 3.0s cast, range 40+R circle, knockback 10
}

public enum IconID : uint
{
    HellOfWaste = 43 // player
}

class HellOfWater(BossModule module) : Components.StandardAOEs(module, AID.HellOfWater, new AOEShapeCross(50, 3.5f));
class HellOfWaste(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.HellOfWaste, AID.HellOfWaste, 8, 3.1f);
class HellOfWavesGate(BossModule module) : Components.RaidwideCast(module, AID.HellOfWavesGate);
class HellOfWaves(BossModule module) : Components.RaidwideCast(module, AID.HellOfWaves);
class HellOfWavesGateKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.HellOfWavesGate, 10, stopAtWall: true);
class HellOfWavesKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.HellOfWaves, 10, stopAtWall: true);

class ChelonianGate(BossModule module) : Components.Adds(module, (uint)OID.ChelonianGate, 1)
{
    private bool GateUp => ActiveActors.Any();

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (GateUp)
            hints.Add("Raidwide when the gate breaks");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (ActiveActors.Any(a => a.HPMP.CurHP < a.HPMP.MaxHP * 0.15f))
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), WorldState.FutureTime(2));
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID != OID.GateCollision || !actor.Position.AlmostEqual(Module.Center, 1))
            return;
        if (state == 0x00010002)
            Arena.Bounds = D103Genbu.GateBounds;
        else if (state == 0x00040008)
            Arena.Bounds = D103Genbu.NormalBounds;
    }
}

abstract class Tiles(BossModule module, AID aid) : Components.GenericAOEs(module, aid)
{
    protected readonly List<AOEInstance> AOEs = [];

    private static readonly AOEShapeCustom _tile = new(new(D103Genbu.Hexagon));

    protected void AddTile(int tile, float delay) => AOEs.Add(new(_tile, Module.Center + D103Genbu.Tiles[tile], default, WorldState.FutureTime(delay)));

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => AOEs;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            AOEs.RemoveAll(a => a.Origin.AlmostEqual(caster.Position, 3));
        }
    }
}

class SinisterTide(BossModule module) : Tiles(module, AID.SinisterTide)
{
    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => AOEs.Select((a, i) => i == 0 && AOEs.Count > 1 ? a with { Color = ArenaColor.Danger } : a);

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        int[] tiles = ((OID)actor.OID, state) switch
        {
            (OID.SinisterTide1, 0x00200004) => [5, 6, 1],
            (OID.SinisterTide1, 0x00400008) => [4, 0, 1],
            (OID.SinisterTide1, 0x00800010) => [3, 2, 1],
            (OID.SinisterTide2, 0x00200004) => [1, 6, 5],
            (OID.SinisterTide2, 0x00400008) => [2, 0, 5],
            (OID.SinisterTide2, 0x00800010) => [3, 4, 5],
            (OID.SinisterTide3, 0x00100004) => [5, 6, 0, 4, 3],
            (OID.SinisterTide3, 0x00200008) => [2, 1, 0, 4, 3],
            (OID.SinisterTide4, 0x00100004) => [6, 1, 0, 4, 5],
            (OID.SinisterTide4, 0x00200008) => [3, 2, 0, 4, 5],
            (OID.SinisterTide5, 0x00100004) => [1, 2, 0, 5, 6],
            (OID.SinisterTide5, 0x00200008) => [4, 3, 0, 5, 6],
            _ => []
        };
        for (var i = 0; i < tiles.Length; ++i)
            AddTile(tiles[i], 5.1f + i);
    }
}

class ShellShower(BossModule module) : Tiles(module, AID.ShellShower)
{
    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID != OID.ShellShower)
            return;
        if (state == 0x00010000)
            AOEs.Clear();
        int[] tiles = state switch
        {
            0x00080000 => [1, 3, 4, 5],
            0x00200000 => [1, 2, 4, 6],
            0x00800000 => [2, 4, 5, 6],
            0x02000000 => [1, 2, 3, 5],
            _ => []
        };
        foreach (var tile in tiles)
            AddTile(tile, 5.1f);
    }
}

class D103GenbuStates : StateMachineBuilder
{
    public D103GenbuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<HellOfWater>()
            .ActivateOnEnter<HellOfWaste>()
            .ActivateOnEnter<HellOfWavesGate>()
            .ActivateOnEnter<HellOfWaves>()
            .ActivateOnEnter<HellOfWavesGateKnockback>()
            .ActivateOnEnter<HellOfWavesKnockback>()
            .ActivateOnEnter<ChelonianGate>()
            .ActivateOnEnter<SinisterTide>()
            .ActivateOnEnter<ShellShower>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 284, NameID = 6996)]
public class D103Genbu(ModuleInit init) : BossModule(init, new(62, -475), NormalBounds)
{
    public static readonly WDir[] Tiles = [default, new(0, -13.337f), new(11.55f, -6.668f), new(11.55f, 6.668f), new(0, 13.337f), new(-11.55f, 6.668f), new(-11.55f, -6.668f)];
    public static readonly List<WDir> Hexagon = [new(7.7f, 0), new(3.85f, 6.668f), new(-3.85f, 6.668f), new(-7.7f, 0), new(-3.85f, -6.668f), new(3.85f, -6.668f)];

    private static readonly List<WDir> _outline = [
        new(-3.56f, -19.5f), new(3.56f, -19.5f), new(7.41f, -12.84f), new(15.11f, -12.84f), new(18.67f, -6.67f), new(14.82f, 0), new(18.67f, 6.67f), new(15.11f, 12.84f), new(7.41f, 12.84f),
        new(4.15f, 18.5f), new(-4.15f, 18.5f), new(-7.41f, 12.84f), new(-15.11f, 12.84f), new(-18.67f, 6.67f), new(-14.82f, 0), new(-18.67f, -6.67f), new(-15.11f, -12.84f), new(-7.41f, -12.84f)
    ];

    public static readonly ArenaBoundsCustom NormalBounds = new(19.9f, new(_outline));
    public static readonly ArenaBoundsCustom GateBounds = new(19.9f, new PolygonClipper().Difference(new(_outline), new(Hexagon)));
}
