namespace BossMod.Heavensward.Dungeon.D12LostCityOfAmdaporHard.D123Kuribu;

public enum OID : uint
{
    Boss = 0x14D3,
    Helper = 0xD25,
    HighPutto = 0x14D4,
    LowPutto = 0x14D5,
    RegenHeal = 0x1E9F53,
    RegenBleed = 0x1E9F54
}

public enum AID : uint
{
    AutoAttack = 870,

    Glory = 5604,
    RegenNormal = 5596,
    RegenReverse = 5597,
    Transference = 5598,
    CureIVLight = 5599,
    CureIVDark = 5600,
    CureIIISelf = 5593,
    CureIIIVisual = 5594,
    CureIII = 5595,
    Reverse = 5592,
    DecoyHigh = 5601,
    DecoyLow = 5602
}

public enum SID : uint
{
    SeedOfLife = 1015,
    Reverse = 1013,
    Rehabilitation = 279,
    Bleeding = 320,
    Prey = 904,
    BleedingLowPutto = 940,
    HealingPotencyDown = 1063
}

public enum IconID : uint
{
    CureIII = 74
}

class Glory(BossModule module) : Components.StandardAOEs(module, AID.Glory, new AOEShapeCone(42.7f, 45f.Degrees()));
class CureIII(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.CureIII, AID.CureIII, 10f, 3.5f)
{
    public override void Update() => Spreads.RemoveAll(s => s.Activation < WorldState.FutureTime(-1.5f));
}
class CureIVDark(BossModule module) : Components.ProximityAOEs(module, AID.CureIVDark, 15f);

class Puttos(BossModule module) : Components.AddsMulti(module, [OID.HighPutto, OID.LowPutto], 2);

class RegenBleed(BossModule module) : Components.VoidzoneAtCastTarget(module, 8, AID.RegenReverse, OID.RegenBleed, 0.2f);

class RegenHeal(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _zones = module.Enemies(OID.RegenHeal);
    private IEnumerable<Actor> Active => _zones.Where(z => z.EventState != 7);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.InstanceID == Module.PrimaryActor.TargetID && Active.Any(z => Module.PrimaryActor.Position.InCircle(z.Position, 8)))
            hints.Add("Pull Kuribu out of the Regen circle!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.InstanceID == Module.PrimaryActor.TargetID)
            foreach (var z in Active)
                hints.AddForbiddenZone(ShapeDistance.Circle(z.Position, 12));
    }
}

class CureIVLight(BossModule module) : Components.CastCounter(module, AID.CureIVLight)
{
    private Actor? _caster;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _caster = caster;
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _caster = null;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_caster != null)
        {
            hints.Add("Stand next to Kuribu to block Cure IV!");
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_caster != null)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(_caster.Position, 4f, 5f));
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (_caster != null)
        {
            Arena.ZoneCircle(_caster.Position, 6f, ArenaColor.SafeFromAOE);
        }
    }
}

class D123KuribuStates : StateMachineBuilder
{
    public D123KuribuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Glory>()
            .ActivateOnEnter<CureIII>()
            .ActivateOnEnter<CureIVDark>()
            .ActivateOnEnter<CureIVLight>()
            .ActivateOnEnter<Puttos>()
            .ActivateOnEnter<RegenBleed>()
            .ActivateOnEnter<RegenHeal>()
            .Raw.Update = () =>
            {
                var boss = module.PrimaryActor;
                return boss.IsDestroyed || boss.HPMP.CurHP <= 1u && !boss.IsTargetable && boss.FindStatus((uint)SID.SeedOfLife) == null;
            };
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 140, NameID = 4747)]
public class D123Kuribu(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(232f, 428.8f), new(236.9f, 428.3f), new(240f, 427.3f), new(243f, 425.7f), new(247f, 422.6f), new(250.9f, 416.9f), new(252.1f, 413.5f),
        new(252.8f, 408.2f), new(252.5f, 404.5f), new(251.5f, 400.9f), new(249.8f, 397.5f), new(246.2f, 393.1f), new(243f, 390.9f), new(232f, 387.8f), new(228.1f, 388f), new(224.4f, 389.1f),
        new(219.4f, 392f), new(216.7f, 394.7f), new(214.5f, 397.7f), new(212.9f, 401.1f), new(211.9f, 404.6f), new(211.6f, 408.2f), new(211.9f, 411.8f), new(213.5f, 416.7f), new(216.1f, 421.1f),
        new(218.4f, 423.6f), new(224f, 427.1f), new(228.7f, 428.5f)];
    private static readonly WPos ArenaCenter = new(232.2f, 408.3f);
    private static readonly ArenaBoundsCustom arena = new(20.7f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));

    protected override void DrawEnemies(int pcSlot, Actor pc) => Arena.Actor(PrimaryActor, ArenaColor.Enemy, true);
}
