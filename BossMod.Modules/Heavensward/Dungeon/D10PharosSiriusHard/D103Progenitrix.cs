namespace BossMod.Heavensward.Dungeon.D10PharosSiriusHard.D103Progenitrix;

public enum OID : uint
{
    Boss = 0x1447,
    Progenitor = 0x1448,
    LargeBombIncubator = 0x1449,
    GreyBomb1 = 0x144A,
    GreyBomb2 = 0x14C9,
    LavaBomb = 0x144C,
    RemedyBomb = 0x144B
}

public enum AID : uint
{
    AutoAttack = 872,

    ScaldingScolding = 5322,
    Sap = 5323,
    BombshellDrop = 5324,
    BigBurstGrey = 5326,
    BigBurstLava = 5327,
    BigBurstLongVisual = 5328,
    BigBurstLong = 5371,
    BigBurst = 5331,
    BigBurstRemedy = 5474,
    BlueFlame = 5329,
    ScorchedEarth = 5399,
    Incubation = 5321,
    SelfDestruct = 5330
}

public enum SID : uint
{
    FireResistanceDown = 621
}

public enum TetherID : uint
{
    RemedyBomb = 46
}

class ScaldingScolding(BossModule module) : Components.GenericAOEs(module, AID.ScaldingScolding, "GTFO from cleave!")
{
    private DateTime _next;
    private bool _again;
    private static readonly AOEShapeCone _shape = new(11.75f, 60.Degrees());

    private Actor? Source => Module.Enemies(OID.Progenitor).Concat([Module.PrimaryActor]).FirstOrDefault(a => a.IsTargetable && !a.IsDead);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_next != default && WorldState.CurrentTime > _next.AddSeconds(-2.5f) && WorldState.CurrentTime < _next.AddSeconds(0.7f) && Source is { } source && source.TargetID != actor.InstanceID)
            yield return new(_shape, source.Position, WorldState.Actors.Find(source.TargetID) is { } target ? source.AngleTo(target) : source.Rotation, _next);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.BombshellDrop:
                _next = WorldState.FutureTime(6.2f);
                _again = true;
                break;
            case AID.BlueFlame:
                _next = WorldState.FutureTime(6.2f);
                _again = false;
                break;
            case AID.ScaldingScolding:
                ++NumCasts;
                _next = _again ? WorldState.FutureTime(13.4f) : default;
                _again = false;
                break;
        }
    }
}
class Sap(BossModule module) : Components.StandardAOEs(module, AID.Sap, 8f);
class BigBurst(BossModule module) : Components.RaidwideCast(module, AID.BigBurst);
class BigBurstLava(BossModule module) : Components.StandardAOEs(module, AID.BigBurstLava, 6.9f);
class BigBurstGrey(BossModule module) : Components.RaidwideCast(module, AID.BigBurstGrey);
class BlueFlame(BossModule module) : Components.RaidwideCast(module, AID.BlueFlame);
class BigBurstLongVisual(BossModule module) : Components.RaidwideCast(module, AID.BigBurstLongVisual, "Kill the grey bombs!");
class LavaBomb(BossModule module) : Components.Adds(module, (uint)OID.LavaBomb, 1);

class RemedyBomb(BossModule module) : Components.Adds(module, (uint)OID.RemedyBomb, 2)
{
    private readonly IReadOnlyList<Actor> _greys = module.Enemies(OID.GreyBomb2);
    private readonly Dictionary<ulong, DateTime> _explosions = [];

    private Actor? NearestGrey(Actor remedy) => _greys.Where(g => g.IsTargetable && !g.IsDead).MinBy(g => (g.Position - remedy.Position).LengthSq());

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.RemedyBomb)
            _explosions[source.InstanceID] = WorldState.FutureTime(5.1f);
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.RemedyBomb)
            _explosions.Remove(source.InstanceID);
    }

    public override void OnIsDeadChanged(Actor actor)
    {
        if (actor.IsDead)
            _explosions.Remove(actor.InstanceID);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_explosions.Count > 0)
            hints.Add("Bombs are about to blow, kill the grey or hit the blue away!");
        else if (ActiveActors.Any(r => NearestGrey(r) != null))
            hints.Add("Kill grey bombs before the blue ones reach them!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var at in _explosions.Values)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), at);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var r in ActiveActors)
            if (NearestGrey(r) is { } grey)
                Arena.AddLine(r.Position, grey.Position, ArenaColor.Danger);
    }
}
class GreyBombs(BossModule module) : Components.AddsMulti(module, [OID.GreyBomb1, OID.GreyBomb2], 3);

class D103ProgenitrixStates : StateMachineBuilder
{
    public D103ProgenitrixStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<ScaldingScolding>()
            .ActivateOnEnter<Sap>()
            .ActivateOnEnter<BigBurst>()
            .ActivateOnEnter<BigBurstLava>()
            .ActivateOnEnter<BigBurstGrey>()
            .ActivateOnEnter<BlueFlame>()
            .ActivateOnEnter<BigBurstLongVisual>()
            .ActivateOnEnter<LavaBomb>()
            .ActivateOnEnter<RemedyBomb>()
            .ActivateOnEnter<GreyBombs>()
            .Raw.Update = () => module.Enemies(OID.Progenitor).Any(p => p.IsDead);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 40, NameID = 4575)]
public class D103Progenitrix(ModuleInit init) : BossModule(init, new(-95.4f, -291.75f), new ArenaBoundsCircle(19.5f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.Progenitor), ArenaColor.Enemy);
    }
}
