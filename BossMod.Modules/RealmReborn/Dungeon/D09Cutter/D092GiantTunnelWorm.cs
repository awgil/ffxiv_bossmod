namespace BossMod.RealmReborn.Dungeon.D09Cutter.D092GiantTunnelWorm;

public enum OID : uint
{
    Boss = 0x48FF, // R4.500, x1
    Helper = 0x233C, // R0.500, x1
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    SandPillar = 44232, // Helper->self, no cast, range 4 circle, 7 in a line through the center while the boss is submerged
    Earthbreak = 44233, // Boss->self, no cast, range 10 circle, boss resurfaces
    BottomlessDesert = 44234, // Helper->self, no cast, range 65 circle, raidwide draw-in to the center
    Sandstorm = 44235, // Boss->player, no cast, single-target
    SandCyclone = 44236, // Boss->player, no cast, single-target, applies sludge
}

public enum SID : uint
{
    Sludge = 270, // Boss->player, extra=0x0
}

// boss submerges, then pillars erupt every ~0.85s along a line from the arena edge through the center, and it resurfaces with earthbreak one step past the last pillar
// alternatively, it draws everyone to the center and resurfaces there ~3.1s later
class SandPillarEarthbreak(BossModule module) : Components.GenericAOEs(module)
{
    private readonly List<AOEInstance> _aoes = [];
    private static readonly AOEShapeCircle _shapePillar = new(4);
    private static readonly AOEShapeCircle _shapeEarthbreak = new(10);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes.Take(3);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.SandPillar:
                if (_aoes.Count == 0)
                {
                    var step = 4 * (Module.Center - caster.Position).Normalized();
                    for (int i = 1; i <= 7; ++i)
                        _aoes.Add(new(i < 7 ? _shapePillar : _shapeEarthbreak, caster.Position + i * step, default, WorldState.FutureTime(0.85f * i)));
                }
                else
                {
                    _aoes.RemoveAt(0);
                }
                ++NumCasts;
                break;
            case AID.BottomlessDesert:
                _aoes.Add(new(_shapeEarthbreak, caster.Position, default, WorldState.FutureTime(3.1f)));
                break;
            case AID.Earthbreak:
                _aoes.Clear();
                break;
        }
    }
}

class D092GiantTunnelWormStates : StateMachineBuilder
{
    public D092GiantTunnelWormStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SandPillarEarthbreak>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 12, NameID = 1589)]
public class D092GiantTunnelWorm(ModuleInit init) : BossModule(init, new(-142.69f, 154.94f), new ArenaBoundsCircle(25));
