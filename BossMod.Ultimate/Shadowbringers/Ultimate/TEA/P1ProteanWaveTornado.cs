namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1ProteanWaveTornado : Components.GenericBaitAway
{
    private readonly IReadOnlyList<Actor> _liquidRage;

    private static readonly AOEShapeCone _shape = new(40, 15.Degrees());

    readonly BitMask AllowedBaiters;

    public P1ProteanWaveTornado(BossModule module, bool enableHints) : base(module, AID.ProteanWaveTornadoInvis)
    {
        _liquidRage = module.Enemies(OID.LiquidRage);
        EnableHints = enableHints;
        AllowedBaiters = Module.FindComponent<P1LivingLiquidAI>()?.ProteanBaiters ?? default;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        // if (EnableHints)
        //     base.AddAIHints(slot, actor, assignment, hints);

        if (!AllowedBaiters[slot])
            foreach (var d in _liquidRage)
                hints.AddForbiddenZone(ShapeDistance.Circle(d.Position, 9.5f), DateTime.MaxValue);
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        foreach (var tornado in _liquidRage)
        {
            var target = Raid.WithoutSlot().Closest(tornado.Position);
            if (target != null)
                CurrentBaits.Add(new(tornado, target, _shape));
        }
    }
}

class P1ProteanWaveTornadoVisCast(BossModule module) : Components.StandardAOEs(module, AID.ProteanWaveTornadoVis, new AOEShapeCone(40, 15.Degrees()));
class P1ProteanWaveTornadoVisBait(BossModule module) : P1ProteanWaveTornado(module, false);
class P1ProteanWaveTornadoInvis(BossModule module) : P1ProteanWaveTornado(module, true);
