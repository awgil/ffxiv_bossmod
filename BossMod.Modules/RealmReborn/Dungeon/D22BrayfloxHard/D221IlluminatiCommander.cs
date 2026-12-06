namespace BossMod.RealmReborn.Dungeon.D22BrayfloxHard.D221IlluminatiCommander;

public enum OID : uint
{
    Boss = 0xAE7, // R1.400, x1
    IlluminatiSniper = 0xAE8, // R0.700, add, tethers a player
    HotCrossBomb = 0xAF0, // R0.400, thrown onto the floor, its cross goes off ~4.4s later
    HotCrossHelper = 0x19A, // R0.500, x16, along the west and north walls, cast the Burst lines
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    GoblinRush = 2181, // Boss->player, no cast, single-target, three hits on the tank
    BombToss = 2182, // Boss->location, 3.5s cast, range 6 circle
    Burst = 1923, // HotCrossHelper->self, 2.5s cast, range 50 width 3 rect, one east-west and one north-south line through each bomb
    SniperShot = 2190, // IlluminatiSniper->player, no cast, single-target, at its tether target
}

public enum TetherID : uint
{
    Sniper = 84, // IlluminatiSniper->player
}

class BombToss(BossModule module) : Components.StandardAOEs(module, AID.BombToss, 6);

class HotCrossBomb(BossModule module) : Components.GenericAOEs(module, AID.Burst)
{
    private static readonly AOEShapeCross _shape = new(50, 1.5f);
    private readonly List<(Actor bomb, DateTime activation)> _bombs = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _bombs.Where(b => !b.bomb.IsDestroyed).Select(b => new AOEInstance(_shape, b.bomb.Position, default, b.activation));

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.HotCrossBomb)
            _bombs.Add((actor, WorldState.FutureTime(4.4f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _bombs.RemoveAll(b => b.activation <= WorldState.FutureTime(1));
        }
    }
}

class Sniper(BossModule module) : Snipers(module, (uint)OID.IlluminatiSniper);

class D221IlluminatiCommanderStates : StateMachineBuilder
{
    public D221IlluminatiCommanderStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Sniper>()
            .ActivateOnEnter<BombToss>()
            .ActivateOnEnter<HotCrossBomb>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 20, NameID = 2548)]
public class D221IlluminatiCommander(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(114f, -26f);
    private static readonly ArenaBoundsCustom ArenaShape = new(23, new([new RelPolygonWithHoles([new(-6.25f, 19.44f), new(-13.43f, 11.52f), new(-15.74f, 5.61f), new(-15.97f, 2.82f), new(-16.53f, 2.55f), new(-15.49f, -9.68f), new(-9.25f, -18.89f), new(-9.25f, -19.54f), new(4.25f, -19.7f), new(5.54f, -18.41f), new(9.13f, -15.84f), new(10.04f, -14.25f), new(10.94f, -14.25f), new(13.7f, -11.77f), new(14.47f, -8.67f), new(15.74f, -5.89f), new(16.5f, -0.28f), new(16.24f, 9.21f), new(14.42f, 11.03f), new(13.35f, 12.63f), new(11.75f, 13.53f), new(11.75f, 14.45f), new(8.69f, 17.76f), new(7.98f, 19.73f)])]));
}
