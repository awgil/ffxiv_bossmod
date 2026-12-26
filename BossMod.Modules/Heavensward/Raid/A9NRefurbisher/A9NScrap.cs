namespace BossMod.Heavensward.Raid.A9NRefurbisher;

class ScrapBurst(BossModule module) : Components.GenericLineOfSightAOE(module, AID.ScrapBurst, 50, false, 1)
{
    private const float PileRadius = 1.5f;
    private const float MaxDrop = 16;
    private readonly Lava? _lava = module.FindComponent<Lava>();
    private BitMask _marked;
    private DateTime _drop;
    private DateTime _burst;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID != (uint)IconID.Scrap)
            return;
        _marked.Set(Raid.FindSlot(actor.InstanceID));
        _drop = WorldState.FutureTime(5.2f);
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.Scrap && _burst == default)
        {
            _marked.Reset();
            _burst = WorldState.FutureTime(4.9f);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            _burst = Module.CastFinishAt(spell);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _marked.Reset();
            _burst = default;
            Modify(null, []);
        }
    }

    public override void Update()
    {
        if (_burst == default)
            return;
        List<Actor> piles = [.. Module.Enemies(OID.Scrap).Where(p => !p.IsDestroyed)];
        List<Actor> usable = [.. piles.Where(p => _lava?.HotAt(Lava.At(p.Position), _burst) != true)];
        if (piles.Count > 0)
            Modify(Module.PrimaryActor.Position, (usable.Count > 0 ? usable : piles).Select(p => (p.Position, PileRadius)), _burst);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_marked[slot])
            hints.Add("Scrap drops on you: leave room behind it to hide", !actor.Position.InCircle(Module.PrimaryActor.Position, MaxDrop) || _lava?.HotAt(Lava.At(actor.Position), _drop.AddSeconds(4.9f)) == true);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (!_marked[slot])
            return;
        hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Module.PrimaryActor.Position, MaxDrop), _drop);
        for (var c = Corner.NW; c <= Corner.SE; ++c)
            if (_lava?.HotAt(c, _drop.AddSeconds(4.9f)) == true)
                hints.AddForbiddenZone(ShapeDistance.Rect(Lava.Center(c), new WDir(0, 1), 10, 10, 10), _drop);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (_, p) in Raid.WithSlot().IncludedInMask(_marked))
            Arena.AddCircle(p.Position, 1.8f, ArenaColor.Object);
        if (Origin != null)
            foreach (var p in Module.Enemies(OID.Scrap).Where(p => !p.IsDestroyed))
                Arena.AddCircle(p.Position, 1.8f, ArenaColor.Object);
    }
}

abstract class TimedCleave(BossModule module, Enum aid, AOEShape shape) : Components.GenericBaitAway(module, aid, damageType: AIHints.PredictedDamageType.Tankbuster)
{
    private const float ShowFor = 4f;
    private readonly AOEShape _shape = shape;
    private readonly List<DateTime> _due = [];

    protected abstract Actor? Source { get; }

    protected void Expect(params ReadOnlySpan<float> delays)
    {
        _due.Clear();
        foreach (var d in delays)
            _due.Add(WorldState.FutureTime(d));
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        _due.RemoveAll(t => t < WorldState.FutureTime(-1.5f));
        if (_due.Count > 0 && _due[0] < WorldState.FutureTime(ShowFor) && Source is { } src && WorldState.Actors.Find(src.TargetID) is { IsDead: false } tank)
            CurrentBaits.Add(new(src, tank, _shape, _due[0]));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            if (_due.Count > 0)
                _due.RemoveAt(0);
        }
    }
}

class Scrap(BossModule module) : TimedCleave(module, AID.Scrap, new AOEShapeRect(38.4f, 4f))
{
    private int _stockpiles;

    protected override Actor? Source => Module.PrimaryActor;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID != (uint)AID.Stockpile)
            return;
        switch (++_stockpiles)
        {
            case 1:
                Expect(18.5f, 30.5f, 42.7f);
                break;
            case 2:
                Expect(28.6f, 56.9f);
                break;
            case 4:
                Expect(25.3f, 37.4f, 51.6f);
                break;
        }
    }
}

class Kaltstrahl(BossModule module) : TimedCleave(module, AID.Kaltstrahl, new AOEShapeCone(8.5f, 45f.Degrees()))
{
    protected override Actor? Source => Module.Enemies(OID.FullMetalFaust).FirstOrDefault(Robots.IsAlive);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID == (uint)AID.PanzerVor)
            Expect(23.2f, 30.3f);
    }
}

class Panzerschreck(BossModule module) : BossComponent(module)
{
    private DateTime _next;

    private bool Active => _next > WorldState.CurrentTime && _next < WorldState.FutureTime(6) && Module.Enemies(OID.FullMetalFaust).Any(Robots.IsAlive);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.PanzerVor)
            _next = WorldState.FutureTime(37.5f);
        else if (spell.Action.ID == (uint)AID.Panzerschreck)
            _next = default;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Active)
            hints.Add("Raidwide (Panzerschreck)");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), _next);
    }
}
