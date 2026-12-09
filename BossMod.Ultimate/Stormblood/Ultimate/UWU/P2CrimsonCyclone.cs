namespace BossMod.Stormblood.Ultimate.UWU;

// crimson cyclone has multiple variations:
// p2 first cast is a single charge along cardinal
// p2 second cast is two charges along both cardinals
// p2 third cast is four staggered charges, with different patterns depending on whether awakening happened (TODO: we can predict that very early)
// p4 predation is a single awakened charge along intercardinal
class CrimsonCyclone(BossModule module, float predictionDelay) : Components.GenericAOEs(module, AID.CrimsonCyclone)
{
    public bool Risky = true;
    private readonly float _predictionDelay = predictionDelay;
    private readonly List<(AOEShape shape, WPos pos, Angle rot, DateTime activation)> _predicted = []; // note: there could be 1/2/4 predicted normal charges and 0 or 2 'cross' charges
    private readonly List<Actor> _casters = [];

    private static readonly AOEShapeRect _shapeMain = new(49, 9, 5);
    private static readonly AOEShapeRect _shapeCross = new(44.5f, 5, 0.5f);

    public bool CastsPredicted => _predicted.Count > 0;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var p in _predicted.Take(2))
            yield return new(p.shape, p.pos, p.rot, p.activation, Risky: Risky);
        foreach (var c in _casters)
            yield return new(_shapeMain, c.Position, c.CastInfo!.Rotation, Module.CastFinishAt(c.CastInfo), Risky: Risky);
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (NumCasts == 0 && (OID)actor.OID == OID.Ifrit && id == 0x1E43)
            _predicted.Add((_shapeMain, actor.Position, actor.Rotation, WorldState.FutureTime(_predictionDelay)));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            if (NumCasts == 0)
                _predicted.Clear();
            _casters.Add(caster);
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            _casters.Remove(caster);
            if (caster == ((UWU)Module).Ifrit() && caster.FindStatus(SID.Woken) != null)
            {
                _predicted.Add((_shapeCross, Module.Center - 19.5f * (spell.Rotation + 45.Degrees()).ToDirection(), spell.Rotation + 45.Degrees(), WorldState.FutureTime(2.2f)));
                _predicted.Add((_shapeCross, Module.Center - 19.5f * (spell.Rotation - 45.Degrees()).ToDirection(), spell.Rotation - 45.Degrees(), WorldState.FutureTime(2.2f)));
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.CrimsonCycloneCross)
        {
            _predicted.Clear();
        }
    }
}

class P2CrimsonCyclone(BossModule module) : CrimsonCyclone(module, 5.2f);
class P4CrimsonCyclone(BossModule module) : CrimsonCyclone(module, 8.1f);

abstract class CC2(BossModule module, float predictionDelay, bool highlight = false) : Components.GenericAOEs(module, AID.CrimsonCyclone)
{
    public bool Risky = true;
    public readonly float PredictionDelay = predictionDelay;
    protected readonly List<(AOEShape shape, WPos pos, Angle rot, DateTime activation)> Predicted = [];

    public static readonly AOEShapeRect ShapeMain = new(49, 9);
    public static readonly AOEShapeRect ShapeCross = new(25, 5, 25);

    public bool CastsPredicted => Predicted.Count > 0;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        DateTime next = default;
        foreach (var (i, p) in Predicted.Where(p => p.shape == ShapeMain).Index().Take(3).Reverse())
        {
            next = p.activation;
            yield return new(p.shape, p.pos, p.rot, p.activation, i == 0 && highlight ? ArenaColor.Danger : ArenaColor.AOE, Risky);
        }

        foreach (var p in Predicted.Where(p => p.shape == ShapeCross))
            if (next == default || p.activation < next.AddSeconds(1))
                yield return new(p.shape, p.pos, p.rot, p.activation, highlight ? ArenaColor.Danger : ArenaColor.AOE, Risky);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            var ix = Predicted.FindIndex(p => p.pos.AlmostEqual(spell.LocXZ, 1) && p.rot.AlmostEqual(spell.Rotation, 0.1f));
            if (ix >= 0)
                Predicted[ix] = (ShapeMain, spell.LocXZ, spell.Rotation, Module.CastFinishAt(spell));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            var ix = Predicted.FindIndex(p => p.shape == ShapeMain);
            if (ix >= 0)
                Predicted.RemoveAt(ix);
        }

        if ((AID)spell.Action.ID == AID.CrimsonCycloneCross)
            Predicted.RemoveAll(p => p.shape == ShapeCross);
    }

    protected void Predict(WPos source, Angle rotation, DateTime? activation = null, AOEShape? shape = null)
    {
        Predicted.Add((shape ?? ShapeMain, source, rotation, activation ?? WorldState.FutureTime(PredictionDelay)));
        Predicted.SortBy(p => p.activation);
    }

    protected void Predict(Actor source, DateTime? activation = null, AOEShape? shape = null) => Predict(source.Position, source.Rotation, activation, shape);
}

class P2CrimsonCyclone1(BossModule module) : CC2(module, 5.2f)
{
    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if ((OID)actor.OID == OID.Ifrit && id == 0x1E43)
            Predict(actor);
    }
}

class P2CrimsonCyclone2 : CC2
{
    readonly List<Actor> Sources = [];

    Angle SafeStart;

    int _solo;

    public P2CrimsonCyclone2(BossModule module) : base(module, 5.2f, true)
    {
        module.FindComponent<PartyPositioning>()?.Reset();
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if ((OID)actor.OID == OID.Ifrit && id == 0x1E43)
        {
            Sources.Add(actor);
            if (Sources.Count == 4 && Module.FindComponent<P2Nails>() is { KilledOrder: var ko })
            {
                Sources.SortBy(s => ko.FindIndex(k => k.InRect(s.Position, s.Rotation, 500, 0, 3)));
                _solo = Raid.WithSlot().WhereActor(a => a.FindStatus(SID.SearingWind) != null).Select(a => a.Item1).FirstOrDefault(-1);
                if (Module.FindComponent<P2Nails>() is { RelativeNorth: var n })
                {
                    SafeStart = Sources[^1].Rotation;
                    if (SafeStart.DistanceToAngle(n).Abs().Deg > 90)
                        SafeStart += 180.Degrees();
                    SafeStart = SafeStart.Normalized();
                }
                var next = WorldState.FutureTime(PredictionDelay);
                foreach (var src in Sources)
                {
                    Predict(src, next);
                    if (src.FindStatus(SID.Woken) != null)
                    {
                        var rotation = src.Rotation + 45.Degrees();
                        Predict(Arena.Center, rotation, next.AddSeconds(2.2f), ShapeCross);
                        Predict(Arena.Center, rotation + 90.Degrees(), next.AddSeconds(2.2f), ShapeCross);
                    }

                    next = next.AddSeconds(1.4f);
                }
            }
        }
    }

    //public override void DrawArenaForeground(int pcSlot, Actor pc)
    //{
    //    if (Module.FindComponent<P2Nails>() is { RelativeNorth: var n })
    //        Arena.Actor(Arena.Center + n.ToDirection() * 5, n, ArenaColor.Object);

    //    Arena.Actor(Arena.Center + SafeStart.ToDirection() * 5, SafeStart, ArenaColor.Enemy);
    //    Arena.Actor(Arena.Center + SafeEnd.ToDirection() * 5, SafeEnd, ArenaColor.Vulnerable);

    //    var safeMid = SafeStart + SafeStart.DistanceToAngle(SafeEnd) * 0.5f;
    //    Arena.Actor(Arena.Center + safeMid.ToDirection() * 5, safeMid, ArenaColor.HighlightN);
    //}

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (NumCasts >= 3 || Predicted.Count == 0)
            return;

        var isSolo = _solo == slot;

        var safeMid = SafeStart + 67.5f.Degrees();
        if (isSolo)
            safeMid += 180.Degrees();

        hints.AddForbiddenZone(ShapeDistance.InvertedCone(Arena.Center, 30, safeMid, 80.Degrees()), DateTime.MaxValue);

        foreach (var p in Predicted.Where(p => p.shape == ShapeMain).Take(1))
        {
            var start = p.pos;
            var end = p.pos + p.rot.ToDirection() * 39;

            hints.GoalZones.Add(AIHints.GoalProximity(start, 13, 5));
            hints.GoalZones.Add(AIHints.GoalProximity(end, 13, 5));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);

        if (spell.Action == WatchedAction && NumCasts == 4)
        {
            if (Module.FindComponent<PartyPositioning>() is { } p)
                p.Boss = ((UWU)Module).Ifrit();
            if (Module.FindComponent<BossPositioning>() is { } b)
            {
                b.DesiredRotation = 180.Degrees();
                b.DesiredPosition = Arena.Center + b.DesiredRotation.Value.ToDirection() * 10;
            }
        }
    }
}
