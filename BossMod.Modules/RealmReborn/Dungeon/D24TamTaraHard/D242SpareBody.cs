namespace BossMod.RealmReborn.Dungeon.D24TamTaraHard.D242SpareBody;

public enum OID : uint
{
    Boss = 0xBED, // R1.000, x1
    Dantalion = 0x1B2, // R0.500, x5
    NamelessSpirit = 0xBEB, // R1.000, x10
    NamelessSoul = 0xBEC, // R2.000, x2
    PaiyoReiyo = 0xBEE, // R0.500, x1, the captive in the middle
    DefiledCoffin = 0x1E947C, // R2.000, x4, EventObj type
    TornFolio = 0x1E954E, // R0.500, x4, EventObj type
    CloudcoverPuddle = 0x1E963D, // R0.500, x3, EventObj type, appears 1.5s after Cloudcover lands and bleeds for ~25s
}

public enum AID : uint
{
    AutoAttack = 1461, // Boss->player, no cast, single-target
    IronJustice = 2320, // Boss->self, no cast, range 8+R 120-degree cone
    IronJustice1 = 2396, // Boss->self, no cast, range 8+R 120-degree cone
    Cloudcover = 2397, // Boss->location, 3.0s cast, range 6 circle
    SoulBurst = 2399, // NamelessSoul->self, no cast, range 12 circle
    SpiritBurst = 2400, // NamelessSpirit->self, no cast, range 6 circle
    SoulCharge = 2401, // NamelessSoul->Boss, no cast, single-target
}

class Cloudcover(BossModule module) : Components.StandardAOEs(module, AID.Cloudcover, 6);
class CloudcoverPuddle(BossModule module) : Components.Voidzone(module, 6, OID.CloudcoverPuddle)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Module.FindComponent<CatchSpirits>()?.TakesSoul(slot) != true)
            base.AddAIHints(slot, actor, assignment, hints);
    }
}

class CatchSpirits(BossModule module) : Components.GenericTowers(module)
{
    private static readonly AOEShapeCircle SoulShape = new(12.5f);
    private readonly List<(Actor Soul, int Slot)> _souls = [];
    private readonly Dictionary<ulong, DateTime> _spawned = [];
    private BitMask _openNearest;

    private WPos Ahead(Actor a, float dist)
    {
        var dir = Module.PrimaryActor.Position - a.Position;
        return dir.LengthSq() > dist * dist ? a.Position + dist * dir.Normalized() : a.Position;
    }

    public override void Update()
    {
        Towers.Clear();
        foreach (var s in Module.Enemies(OID.NamelessSpirit).Where(a => !a.IsDead))
            Towers.Add(new(Ahead(s, 1), 1.2f));
        BitMask taken = default;
        _souls.Clear();
        _openNearest = default;
        foreach (var s in Module.Enemies(OID.NamelessSoul).Where(a => !a.IsDead))
        {
            var (slot, claimant) = Raid.WithSlot().ExcludedFromMask(taken).Where(p => !p.Item2.IsDead).MinBy(p => (p.Item2.Position - s.Position).LengthSq());
            var spawned = _spawned.GetValueOrDefault(s.InstanceID, WorldState.CurrentTime);
            var open = WorldState.CurrentTime > spawned.AddSeconds(3) && (claimant == null || !claimant.Position.InCircle(s.Position, s.HitboxRadius + 1.5f));
            if (open)
            {
                Towers.Add(new(Ahead(s, 1), 1.5f));
                _openNearest.Set(slot);
                continue;
            }
            taken.Set(slot);
            _souls.Add((s, slot));
            Towers.Add(new(Ahead(s, 1), 1.5f, forbiddenSoakers: ~BitMask.Build(slot)));
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.NamelessSoul)
            _spawned[actor.InstanceID] = WorldState.CurrentTime;
    }

    public bool TakesSoul(int slot) => _openNearest[slot] || _souls.Any(s => s.Slot == slot);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_souls.FirstOrDefault(s => s.Slot == slot).Soul is { } mine)
            hints.Add("Catch your Soul now!", !actor.Position.InCircle(mine.Position, mine.HitboxRadius + 1));
        else if (_souls.Any(s => actor.Position.InCircle(s.Soul.Position, 12.5f)))
            hints.Add("Keep 12y off the Soul!");
        else if (Module.Enemies(OID.NamelessSoul).Any(a => !a.IsDead))
            hints.Add("Catch the Soul, anyone!");
        else if (Towers.Count > 0)
            hints.Add("Run through the Spirits", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (!TakesSoul(slot))
            foreach (var (soul, _) in _souls)
                hints.AddForbiddenZone(SoulShape, soul.Position);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Module.Enemies(OID.NamelessSoul).Any(a => !a.IsDead))
            hints.Add("Catch the Souls at their portals now, anyone!");
    }
}

class PaiyoReiyo(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var p in Module.Enemies(OID.PaiyoReiyo))
            hints.SetPriority(p, AIHints.Enemy.PriorityForbidden);
    }
}

class D242SpareBodyStates : StateMachineBuilder
{
    public D242SpareBodyStates(BossModule module) : base(module)
    {
        var phase = SimplePhase(0, id => SimpleState(id, 10000, "Enrage"), "Spare Body or Paiyo death");
        phase.Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed || module.Enemies(OID.Boss).Any(b => b.IsDeadOrDestroyed || b.HPMP.CurHP == 0);
        phase
            .ActivateOnEnter<Cloudcover>()
            .ActivateOnEnter<CloudcoverPuddle>()
            .ActivateOnEnter<CatchSpirits>()
            .ActivateOnEnter<PaiyoReiyo>();
    }
}

[ModuleInfo(Contributors = "Nonu", PrimaryActorOID = (uint)OID.PaiyoReiyo, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 24, NameID = 2855)]
public class D242SpareBody(ModuleInit init) : BossModule(init, new(88f, -41.8f), new ArenaBoundsCircle(20))
{
    protected override bool CheckPull() => Enemies(OID.Boss).Any(b => b.InCombat);

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actors(Enemies(OID.Boss), ArenaColor.Enemy);
        Arena.Actor(PrimaryActor, ArenaColor.Object, true);
    }
}
