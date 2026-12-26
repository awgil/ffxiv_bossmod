namespace BossMod.Heavensward.Dungeon.D18SohmAlHard.D181Leightonward;

public enum OID : uint
{
    Boss = 0x1913,
    SporeSac = 0x1914,
    SmallSporeSac = 0x1915,
    Helper = 0x19A
}

public enum AID : uint
{
    AutoAttack = 1461,

    WildHorn = 7213,
    Excretion = 7214,
    SporeSac = 7215,
    InflammableFumesVisual = 7216,
    InflammableFumes = 7217,
    GloriousBlazeBig = 7218,
    GloriousBlazeSmall = 7219
}

public enum SID : uint
{
    Heavy = 14
}

class WildHorn(BossModule module) : Components.Cleave(module, AID.WildHorn, new AOEShapeCone(16.96f, 60f.Degrees()))
{
    private DateTime _from;
    private DateTime _to;
    private bool _pulled;
    private bool _again;

    private bool Active => WorldState.CurrentTime >= _from && WorldState.CurrentTime < _to;

    private void Expect(float from, float hit)
    {
        _from = WorldState.FutureTime(from);
        _to = WorldState.FutureTime(hit + 0.4f);
        NextExpected = WorldState.FutureTime(hit);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active)
            base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Excretion)
            _to = default;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.AutoAttack:
                if (!_pulled && caster == Module.PrimaryActor)
                {
                    _pulled = true;
                    Expect(0, 5.2f);
                }
                break;
            case AID.InflammableFumesVisual:
                Expect(7, 9.2f);
                break;
            case AID.Excretion:
                _again = true;
                Expect(1.5f, 4.1f);
                break;
            case AID.WildHorn:
                if (_again)
                    Expect(3.5f, 6.1f);
                else
                    _to = default;
                _again = false;
                break;
        }
    }
}
class Excretion(BossModule module) : Components.SingleTargetCast(module, AID.Excretion);
class Heavy(BossModule module) : Components.CleanseHint(module, (uint)SID.Heavy, AID.Excretion);
class InflammableFumes(BossModule module) : Components.RaidwideCastDelay(module, AID.InflammableFumesVisual, AID.InflammableFumes, 4f);

class SporeSacs(BossModule module) : Components.GenericAOEs(module)
{
    private readonly List<(Actor sac, AOEShape shape, DateTime activation)> _sacs = [];
    private static readonly AOEShapeCircle _small = new(8), _big = new(20);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _sacs.Select(s => new AOEInstance(s.shape, s.sac.Position, default, s.activation));

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var s in _sacs)
            if (s.shape == _big)
                hints.AddPredictedDamage(Raid.WithSlot().Mask(), s.activation);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_sacs.Any(s => s.shape == _big))
            hints.Add("Get far away from the big spore sac!");
    }

    public override void OnActorCreated(Actor actor)
    {
        AOEShape? shape = (OID)actor.OID switch
        {
            OID.SmallSporeSac => _small,
            OID.SporeSac => _big,
            _ => null
        };
        if (shape != null)
            _sacs.Add((actor, shape, WorldState.FutureTime(10.1f)));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID.GloriousBlazeSmall or AID.GloriousBlazeBig)
        {
            var i = _sacs.FindIndex(s => s.sac == caster);
            if (i >= 0)
                _sacs[i] = _sacs[i] with { activation = Module.CastFinishAt(spell) };
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.GloriousBlazeSmall or AID.GloriousBlazeBig)
        {
            ++NumCasts;
            _sacs.RemoveAll(s => s.sac == caster);
        }
    }

    public override void OnActorDestroyed(Actor actor) => _sacs.RemoveAll(s => s.sac == actor);
}

class D181LeightonwardStates : StateMachineBuilder
{
    public D181LeightonwardStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<WildHorn>()
            .ActivateOnEnter<Excretion>()
            .ActivateOnEnter<Heavy>()
            .ActivateOnEnter<InflammableFumes>()
            .ActivateOnEnter<SporeSacs>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 221, NameID = 5529)]
public class D181Leightonward(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(154.4f, 280.3f), new(172.2f, 276.5f), new(174f, 275.1f), new(178.6f, 270f), new(180.9f, 265.8f), new(182.4f, 261.1f), new(182.9f, 256.2f),
        new(182.5f, 251.2f), new(181f, 246.3f), new(180.9f, 243.4f), new(167f, 231.7f), new(159.3f, 231.1f), new(154.4f, 231.4f), new(149.8f, 232.5f), new(145.6f, 234.4f), new(141.9f, 237f),
        new(138.7f, 240f), new(134.6f, 247.3f), new(133.5f, 251.1f), new(133f, 256.8f), new(133.4f, 260.5f), new(135f, 265.8f), new(137.7f, 270.4f), new(139.9f, 273.2f), new(147.1f, 278.6f),
        new(152.5f, 280.3f)];
    private static readonly WPos ArenaCenter = new(157.95f, 255.7f);
    private static readonly ArenaBoundsCustom arena = new(26.0f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));
}
