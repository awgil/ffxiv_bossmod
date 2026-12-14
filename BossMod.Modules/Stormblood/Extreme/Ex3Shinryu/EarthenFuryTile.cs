namespace BossMod.Stormblood.Extreme.Ex3Shinryu;

// the tile only breaks ~2s after the cast ends, so the zone stays until its platform breaks
class EarthenFuryTile(BossModule module) : Components.GenericAOEs(module, AID.EarthenFuryTile)
{
    private static readonly AOEShapeRect _shape = new(10, 10, 10);
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes;

    public override void Update()
    {
        _aoes.RemoveAll(aoe => WorldState.CurrentTime > aoe.Activation.AddSeconds(5));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            _aoes.Add(new(_shape, Ex3Shinryu.TileCenter(caster.Position + (caster.Position - Arena.Center).Normalized() * 10), default, Module.CastFinishAt(spell)));
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.Platform && (state >> 16) == 2)
        {
            var center = Ex3Shinryu.TileCenter(actor.Position);
            _aoes.RemoveAll(aoe => aoe.Origin.AlmostEqual(center, 1));
        }
    }
}
