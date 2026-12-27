namespace BossMod.Heavensward.Dungeon.D14HullbreakerIsleHard.D143Slafyrsyn;

public enum OID : uint
{
    Boss = 0x1646,
    Mistbeard = 0x1647,
    FiresandKeg = 0x1649,
    TreasureCoffer = 0x167A,
    PotionChest = 0x1EA0D9,
    BombChest = 0x1EA0DA
}

public enum AID : uint
{
    AutoAttackSlafyrsyn = 870,
    AutoAttackMistbeard = 873,

    GaladionRam = 6129,
    Maelstrike = 6130,
    GhomoroSplitterVisual = 6131,
    GhomoroSplitter = 6132,
    SpreadShot = 6133,
    LegGraze = 6134,
    GrenadoShot = 6135,
    PoisonMist = 6136,
    BulletHell = 6137,
    Theriac = 6138,
    BlastTrap = 6139,
    FiresandKegs = 6140,
    Explosion = 6141,
    LeadShot = 6142
}

public enum SID : uint
{
    DirtyVenom = 1067,
    Heavy = 1107
}

public enum IconID : uint
{
    Target = 1
}

abstract class TimedCleave(BossModule module, AID aid, AOEShape shape, uint enemyOID = 0) : Components.Cleave(module, aid, shape, enemyOID)
{
    private bool Imminent => NextExpected != default && WorldState.CurrentTime >= NextExpected.AddSeconds(-2.5f);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Imminent)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Imminent)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Imminent)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class GaladionRam : TimedCleave
{
    public GaladionRam(BossModule module) : base(module, AID.GaladionRam, new AOEShapeCone(20.6f, 45f.Degrees()))
    {
        NextExpected = WorldState.FutureTime(3.5f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.GaladionRam)
            NextExpected = WorldState.FutureTime(10);
        else if ((AID)spell.Action.ID is AID.Maelstrike or AID.GhomoroSplitterVisual)
            NextExpected = WorldState.FutureTime(4.3f);
    }
}

class GhomoroSplitter(BossModule module) : Components.StandardAOEs(module, AID.GhomoroSplitter, 4f);
class SpreadShot(BossModule module) : TimedCleave(module, AID.SpreadShot, new AOEShapeCone(8.6f, 45f.Degrees()), (uint)OID.Mistbeard)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        NextExpected = (AID)spell.Action.ID switch
        {
            AID.SpreadShot => default,
            AID.LeadShot => WorldState.FutureTime(0.5f),
            AID.GrenadoShot => WorldState.FutureTime(5),
            AID.BulletHell => WorldState.FutureTime(7),
            _ => NextExpected
        };
    }
}
class BulletHell(BossModule module) : Components.RaidwideCast(module, AID.BulletHell);
class GrenadoShot(BossModule module) : Components.StandardAOEs(module, AID.GrenadoShot, 5f);
class Heavy(BossModule module) : Components.CleanseHint(module, (uint)SID.Heavy);

class GrenadoShotBait(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeCircle(5), (uint)IconID.Target, AID.GrenadoShot, 11, true)
{
    public override Actor? BaitSource(Actor target) => target.Type == ActorType.Player ? Module.Enemies(OID.Mistbeard).FirstOrDefault() : null;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.GrenadoShot)
            CurrentBaits.Clear();
    }
}

class FiresandKegs(BossModule module) : Components.GenericAOEs(module, AID.Explosion)
{
    private readonly Dictionary<ulong, DateTime> _marked = [];
    private static readonly AOEShapeCircle _shape = new(10);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (id, activation) in _marked)
            if (WorldState.Actors.Find(id) is { IsDead: false } keg)
                yield return new(_shape, keg.Position, default, activation);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Target && (OID)actor.OID == OID.FiresandKeg)
            _marked[actor.InstanceID] = WorldState.FutureTime(7);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _marked.Remove(caster.InstanceID);
        }
        else if ((AID)spell.Action.ID == AID.LeadShot)
        {
            _marked[spell.MainTargetID] = WorldState.FutureTime(1.6f);
        }
    }

    public override void OnActorDestroyed(Actor actor) => _marked.Remove(actor.InstanceID);
}

class TreasureChests(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _potions = module.Enemies(OID.PotionChest);
    private readonly IReadOnlyList<Actor> _bombs = module.Enemies(OID.BombChest);
    private readonly HashSet<ulong> _used = [];
    private DateTime _openable;
    private const float BombRadius = 2.5f;
    private const float PotionRadius = 1.5f;

    private IEnumerable<Actor> Active(IReadOnlyList<Actor> chests) => chests.Where(c => !_used.Contains(c.InstanceID) && c.EventState != 7);

    private Actor? AssignedPotion(int slot)
    {
        var potions = Active(_potions).ToList();
        foreach (var (s, p) in Raid.WithSlot())
        {
            if (p.FindStatus(SID.DirtyVenom) == null)
                continue;
            var best = potions.MinBy(x => (x.Position - p.Position).LengthSq());
            if (s == slot)
                return best;
            if (best != null)
                potions.Remove(best);
        }
        return null;
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.PotionChest)
            _openable = WorldState.FutureTime(8);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID is OID.PotionChest or OID.BombChest && state is 0x01000200u or 0x04000800u)
            _used.Add(actor.InstanceID);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active(_bombs).Any(b => actor.Position.InCircle(b.Position, BombRadius)))
            hints.Add("Avoid bomb chest!");
        if (actor.FindStatus(SID.DirtyVenom) != null && Active(_potions).Any())
            hints.Add(WorldState.CurrentTime < _openable ? $"Potion chests open in {(_openable - WorldState.CurrentTime).TotalSeconds:f0}s" : "Touch a potion chest to cure the poison!", WorldState.CurrentTime >= _openable);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var b in Active(_bombs))
            hints.AddForbiddenZone(ShapeDistance.Circle(b.Position, BombRadius));
        if (actor.FindStatus(SID.DirtyVenom) != null && AssignedPotion(slot) is Actor potion && WorldState.FutureTime((potion.Position - actor.Position).Length() / 6 + 0.5f) >= _openable)
            hints.GoalZones.Add(AIHints.GoalSingleTarget(potion.Position, 1, 10));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var b in Active(_bombs))
            Arena.ZoneCircle(b.Position, BombRadius, ArenaColor.AOE);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var p in Active(_potions))
            Arena.AddCircle(p.Position, PotionRadius, ArenaColor.Safe);
    }
}

class D143SlafyrsynStates : StateMachineBuilder
{
    public D143SlafyrsynStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<GaladionRam>()
            .ActivateOnEnter<GhomoroSplitter>()
            .ActivateOnEnter<SpreadShot>()
            .ActivateOnEnter<BulletHell>()
            .ActivateOnEnter<GrenadoShot>()
            .ActivateOnEnter<Heavy>()
            .ActivateOnEnter<FiresandKegs>()
            .ActivateOnEnter<GrenadoShotBait>()
            .ActivateOnEnter<TreasureChests>()
            .Raw.Update = () => module.Enemies(OID.Mistbeard).Any(m => m.IsDeadOrDestroyed || m.HPMP.CurHP <= 1);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 172, NameID = 4913)]
public class D143Slafyrsyn(ModuleInit init) : BossModule(init, new(-353.55f, 56.55f), new ArenaBoundsCircle(20))
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
            if ((OID)e.Actor.OID == OID.FiresandKeg)
                e.Priority = AIHints.Enemy.PriorityInvincible;
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.Mistbeard), ArenaColor.Enemy);
    }
}
