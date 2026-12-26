namespace BossMod.Heavensward.Dungeon.D18SohmAlHard.D182Gowrow;

public enum OID : uint
{
    Boss = 0x1916,
    SlashingWind = 0x1917,
    Helper = 0x19A
}

public enum AID : uint
{
    AutoAttack = 870,

    VolcanicHowl = 7220,
    TailSmash = 7221,
    TailSwing = 7222,
    RipperClaw = 7223,
    WindSlash = 7224,
    WildCharge = 7225,
    HotCharge = 7226,
    Fireball = 7227,
    LavaFlowVisual = 7228,
    LavaFlow = 7229
}

public enum SID : uint
{
    Infirmity = 172,
    DamageUp = 290
}

class TailSmash(BossModule module) : Components.StandardAOEs(module, AID.TailSmash, new AOEShapeCone(16.6f, 45f.Degrees()));
class TailSwing(BossModule module) : Components.StandardAOEs(module, AID.TailSwing, 10f);
class RipperClaw(BossModule module) : Components.StandardAOEs(module, AID.RipperClaw, new AOEShapeCone(9.6f, 45f.Degrees()));
class Fireball(BossModule module) : Components.StandardAOEs(module, AID.Fireball, 6f);
class WildCharge(BossModule module) : Components.ChargeAOEs(module, AID.WildCharge, 4f);
class HotCharge(BossModule module) : Components.ChargeAOEs(module, AID.HotCharge, 6f);

class SlashingWind(BossModule module) : Components.GenericAOEs(module, AID.WindSlash)
{
    private readonly List<(Actor wind, DateTime activation)> _winds = [];
    private static readonly AOEShapeCircle _shape = new(6);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _winds.Select(w => new AOEInstance(_shape, w.wind.Position, default, w.activation));

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.SlashingWind)
            _winds.Add((actor, WorldState.FutureTime(5.9f)));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            var i = _winds.FindIndex(w => w.wind == caster);
            if (i >= 0)
                _winds[i] = (caster, Module.CastFinishAt(spell));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _winds.RemoveAll(w => w.wind == caster);
        }
    }

    public override void OnActorDestroyed(Actor actor) => _winds.RemoveAll(w => w.wind == actor);
}

class LavaFlow(BossModule module) : Components.GenericAOEs(module, AID.LavaFlow)
{
    private AOEInstance[] _aoe = [];
    private static readonly AOEShapeCone cone = new(28.6f, 45f.Degrees());
    private DateTime _end;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoe;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.LavaFlowVisual)
        {
            NumCasts = 0;
            _aoe = [new(cone, caster.Position, spell.Rotation, Module.CastFinishAt(spell))];
            _end = Module.CastFinishAt(spell, 5.5f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction && ++NumCasts >= 4)
        {
            _aoe = [];
        }
    }

    public override void Update()
    {
        if (_aoe.Length != 0 && WorldState.CurrentTime > _end)
        {
            _aoe = [];
        }
    }
}

class D182GowrowStates : StateMachineBuilder
{
    public D182GowrowStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<TailSmash>()
            .ActivateOnEnter<TailSwing>()
            .ActivateOnEnter<RipperClaw>()
            .ActivateOnEnter<Fireball>()
            .ActivateOnEnter<WildCharge>()
            .ActivateOnEnter<HotCharge>()
            .ActivateOnEnter<LavaFlow>()
            .ActivateOnEnter<SlashingWind>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 221, NameID = 5530)]
public class D182Gowrow(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(290f, 144.7f), new(294.7f, 144.4f), new(308f, 136f), new(310.6f, 129.9f), new(310.8f, 125.6f), new(310.6f, 121.6f), new(309.2f, 116.3f),
        new(306.5f, 112f), new(301.9f, 108f), new(297.1f, 105.6f), new(290f, 104.3f), new(276.5f, 110.2f), new(272f, 118f), new(270.7f, 125f), new(272.3f, 132.9f), new(275.6f, 138.5f),
        new(277.7f, 139.3f), new(279.3f, 140.9f), new(283.2f, 143.2f)];
    private static readonly WPos ArenaCenter = new(290.75f, 124.5f);
    private static readonly ArenaBoundsCustom arena = new(20.7f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));
}
