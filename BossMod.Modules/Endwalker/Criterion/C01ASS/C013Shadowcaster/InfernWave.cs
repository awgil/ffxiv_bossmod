namespace BossMod.Endwalker.Criterion.C01ASS.C013Shadowcaster;

class InfernWave(BossModule module, bool savage, bool showHints, int maxActive) : Components.CastCounter(module, savage ? AID.SInfernWaveAOE : AID.NInfernWaveAOE)
{
    private class Beacon(Actor source, DateTime activation)
    {
        public Actor Source = source;
        public DateTime Activation = activation;
        public List<(Actor target, Angle dir)> Targets = [];
    }

    private readonly record struct Candidate(WPos Pos, float Cost, float Range, float Tolerance, float Angle);

    public bool ShowHints = showHints;
    private readonly bool _savage = savage;
    private readonly int _maxActive = maxActive;
    private readonly List<Beacon> _beacons = [];
    private readonly WPos?[] _spots = new WPos?[PartyState.MaxPartySize];
    private readonly List<int> _baiters = [];
    private Beacon? _baitedBeacon;
    private DateTime _nextSolve;
    private (Actor? beacon, bool? soon, int broken, bool ready, BitMask vulnerable) _solvedState;

    private CrypticFlames? Lasers => Module.FindComponent<CrypticFlames>();

    private static readonly AOEShapeCone _shape = new(60, 45.Degrees());

    public override void Update()
    {
        // create entries for newly activated beacons
        foreach (var s in Module.Enemies(_savage ? OID.SBeacon : OID.NBeacon).Where(s => s.ModelState.AnimState1 == 1 && !_beacons.Any(b => b.Source == s)))
        {
            _beacons.Add(new(s, WorldState.FutureTime(_maxActive == 1 ? 14.1f : 17.1f)));
        }

        // update beacon targets
        if (ShowHints)
        {
            foreach (var b in ActiveBeacons())
            {
                b.Targets.Clear();
                foreach (var t in Raid.WithoutSlot().SortedByRange(b.Source.Position).Take(2))
                    b.Targets.Add((t, Angle.FromDirection(t.Position - b.Source.Position)));
            }

            if (_nextSolve == default)
                _nextSolve = WorldState.FutureTime(1.5f);
            if (_maxActive == 1)
            {
                var beacon = ActiveBeacons().FirstOrDefault();
                var vulnerable = Raid.WithSlot().Where(p => p.Item2.FindStatus(SID.MagicVulnerabilityUp) != null).Mask();
                var state = (beacon?.Source, beacon?.Activation < WorldState.FutureTime(4), Lasers?.NumBroken ?? 0, Lasers?.ReadyToBreak ?? false, vulnerable);
                if (state != _solvedState)
                {
                    _solvedState = state;
                    _nextSolve = WorldState.CurrentTime;
                }
            }
            if (WorldState.CurrentTime >= _nextSolve)
            {
                _nextSolve = WorldState.FutureTime(_maxActive == 1 ? 2 : 0.5f);
                if (_maxActive == 2)
                    AssignSpots();
                else
                    AssignSingleBeacon();
            }
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!ShowHints)
            return;

        bool clipping = false, clipped = false;
        var numBaits = 0;
        foreach (var b in ActiveBeacons())
        {
            foreach (var t in b.Targets)
            {
                if (t.target == actor)
                {
                    ++numBaits;
                    clipping |= Raid.WithoutSlot().Exclude(actor).InShape(_shape, b.Source.Position, t.dir).Any();
                }
                else
                {
                    clipped |= _shape.Check(actor.Position, b.Source.Position, t.dir);
                }
            }
        }

        if (numBaits > 1)
            hints.Add("Baiting mulitple cones!");
        if (clipping)
            hints.Add("GTFO from raid!");
        if (clipped)
            hints.Add("GTFO from other bait!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!ShowHints)
            return;

        if (_spots[slot] is { } spot && ActiveBeacons().FirstOrDefault() is { } next && Lasers?.CanBreakNow(slot) != true)
        {
            var breakStart = _maxActive == 1 && Lasers is { ReadyToBreak: false } lasers ? lasers.BreakStart : default;
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(spot, _maxActive == 1 ? 0.75f : 1), breakStart != default && breakStart < next.Activation ? breakStart : next.Activation);
            hints.GoalZones.Add(AIHints.GoalProximity(spot, 2, 100));
            return;
        }
        if (_maxActive == 2 || ActiveBeacons().FirstOrDefault()?.Activation > WorldState.FutureTime(4))
            return;

        foreach (var b in ActiveBeacons())
        {
            var baiting = b.Targets.Any(t => t.target == actor);
            foreach (var (target, dir) in b.Targets.Where(t => t.target != actor))
                hints.AddForbiddenZone(_shape.Distance(b.Source.Position, dir), b.Activation);
            if (baiting)
                foreach (var p in Raid.WithoutSlot().Exclude(actor))
                    hints.AddForbiddenZone(_shape.Distance(b.Source.Position, Angle.FromDirection(p.Position - b.Source.Position)), b.Activation);
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (!ShowHints)
            return;

        foreach (var b in ActiveBeacons())
            foreach (var t in b.Targets)
                _shape.Draw(Arena, b.Source.Position, t.dir);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var b in ActiveBeacons())
            Arena.Actor(b.Source, ArenaColor.Object, true);
        if (ShowHints && _spots[pcSlot] is { } spot)
            Arena.AddCircle(spot, 1, ArenaColor.Safe, 2);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
        {
            var beacon = _beacons.Find(b => b.Source.Position.AlmostEqual(caster.Position, 1));
            beacon?.Activation = new();
        }
    }

    public bool HasSpot(int slot) => _spots[slot] != null;

    public bool PreventsBreak(int slot)
        => ActiveBeacons().FirstOrDefault() is { } next && next.Activation < WorldState.FutureTime(_baitedBeacon == next && _baiters.Contains(slot) ? 8.5f : 1.5f);

    private void AssignSingleBeacon()
    {
        var beacon = ActiveBeacons().FirstOrDefault();
        var players = Raid.WithSlot().ToList();
        if (beacon == null || players.Count < 3)
        {
            Array.Fill(_spots, null);
            _baiters.Clear();
            return;
        }

        bool vulnerable(int slot) => Raid[slot]?.FindStatus(SID.MagicVulnerabilityUp) is { } status && status.ExpireAt >= beacon.Activation;
        var source = beacon.Source.Position;
        var candidates = players.ToDictionary(p => p.Item1, p => Candidates(p.Item1, p.Item2.Position).Take(400)
            .Select(c => new Candidate(c.pos, c.distSq, (c.pos - source).Length(), 1 / (c.pos - source).Length(), Angle.FromDirection(c.pos - source).Rad)).ToArray());
        if (_baitedBeacon == beacon && beacon.Activation < WorldState.FutureTime(4) && _baiters.Count == 2 && !_baiters.Any(vulnerable) && (AssignSingleBeacon(_baiters[0], _baiters[1], candidates, false) || AssignSingleBeacon(_baiters[0], _baiters[1], candidates, true)))
            return;

        var available = candidates.Keys.Where(slot => !vulnerable(slot)).ToList();
        var breakLater = available.Where(slot => Lasers?.TurnsUntilBreak(slot) >= 2).ToList();
        if (breakLater.Count >= 2 && beacon.Activation > WorldState.FutureTime(4))
            available = breakLater;

        var pairs = from a in available
                    from b in available
                    where a < b
                    orderby (Lasers?.TurnsUntilBreak(a) ?? 0) + (Lasers?.TurnsUntilBreak(b) ?? 0) descending
                    select (a, b);
        _baiters.Clear();
        _baitedBeacon = beacon;
        foreach (var (a, b) in pairs)
        {
            if (AssignSingleBeacon(a, b, candidates, false) || AssignSingleBeacon(a, b, candidates, true))
            {
                _baiters.AddRange([a, b]);
                return;
            }
        }
    }

    private bool AssignSingleBeacon(int baiter1, int baiter2, Dictionary<int, Candidate[]> candidates, bool relaxed)
    {
        Array.Fill(_spots, null);
        var others = candidates.Keys.Where(slot => slot != baiter1 && slot != baiter2).ToList();
        var minOthers = others.Sum(slot => candidates[slot].Length > 0 ? candidates[slot][0].Cost : 0);
        var otherSpots = new WPos[others.Count];
        var budget = 20000;
        var best = float.MaxValue;
        foreach (ref readonly var c1 in candidates[baiter1].AsSpan())
        {
            if (c1.Cost + minOthers >= best || budget <= 0)
                break;
            if (c1.Range <= 3)
                continue;
            foreach (ref readonly var c2 in candidates[baiter2].AsSpan())
            {
                var cost = c1.Cost + c2.Cost;
                if (cost + minOthers >= best)
                    break;
                if (c2.Range <= 3 || !Separated(c1, c2, relaxed))
                    continue;
                if (--budget < 0)
                    break;
                var range = Math.Max(c1.Range, c2.Range) + (relaxed ? 0.5f : 2);
                for (var i = 0; i < others.Count && cost < best; ++i)
                {
                    var found = false;
                    foreach (ref readonly var c in candidates[others[i]].AsSpan())
                    {
                        if (cost + c.Cost >= best)
                            break;
                        if (c.Range > range && Separated(c, c1, relaxed) && Separated(c, c2, relaxed))
                        {
                            found = true;
                            cost += c.Cost;
                            otherSpots[i] = c.Pos;
                            break;
                        }
                    }
                    if (!found)
                        cost = float.MaxValue;
                }
                if (cost >= best)
                    continue;
                best = cost;
                _spots[baiter1] = c1.Pos;
                _spots[baiter2] = c2.Pos;
                for (var i = 0; i < others.Count; ++i)
                    _spots[others[i]] = otherSpots[i];
            }
        }
        return best < float.MaxValue;
    }

    private static bool Separated(in Candidate a, in Candidate b, bool relaxed)
    {
        var diff = Math.Abs(a.Angle - b.Angle);
        return Math.Min(diff, 2 * MathF.PI - diff) > 45 * Angle.DegToRad + (relaxed ? 5 * Angle.DegToRad : a.Tolerance + b.Tolerance);
    }

    private void AssignSpots()
    {
        Array.Fill(_spots, null);
        var beacons = ActiveBeacons().Select(b => b.Source.Position).ToList();
        var players = Raid.WithSlot().ToList();
        if (beacons.Count != 2 || players.Count != 4)
            return;

        players.SortBy(p => (p.Item2.Position - beacons[0]).Length() - (p.Item2.Position - beacons[1]).Length());
        var candidates = players.Select(p => Candidates(p.Item1, p.Item2.Position)).ToList();
        var current = new WPos[4];
        var best = float.MaxValue;
        Search(0, 0);

        void Search(int index, float cost)
        {
            if (index == players.Count)
            {
                best = cost;
                for (var i = 0; i < current.Length; ++i)
                    _spots[players[i].Item1] = current[i];
                return;
            }
            foreach (var (pos, distSq) in candidates[index])
            {
                if (cost + distSq >= best)
                    break;
                var valid = true;
                for (var i = 0; i < index && valid; ++i)
                    valid = Compatible(beacons[i / 2], current[i], beacons[index / 2], pos);
                if (!valid)
                    continue;
                current[index] = pos;
                Search(index + 1, cost + distSq);
            }
        }
    }

    private List<(WPos pos, float distSq)> Candidates(int slot, WPos from)
    {
        List<(WPos pos, float distSq)> res = [];
        var waitCost = Lasers?.WaitCost(slot, from);
        var (startX, stepX, startZ, stepZ) = _maxActive == 1 ? (-14.5f, 1, -19.5f, 1) : (-14, 4, -19, 2);
        for (var x = startX; x <= 14.5f; x += stepX)
        {
            for (var z = startZ; z <= 19.5f; z += stepZ)
            {
                var pos = Module.Center + new WDir(x, z);
                var cost = waitCost?.Invoke(pos) ?? 0;
                if (cost < float.MaxValue)
                    res.Add((pos, (pos - from).LengthSq() + cost));
            }
        }
        res.SortBy(c => c.distSq);
        return res;
    }

    private static bool Compatible(WPos beacon1, WPos pos1, WPos beacon2, WPos pos2)
    {
        var bait1 = Angle.FromDirection(pos1 - beacon1);
        var bait2 = Angle.FromDirection(pos2 - beacon2);
        return (pos1 - beacon1).Length() > 3 && (pos2 - beacon2).Length() > 3
            && !pos2.InCone(beacon1, bait1, 50.Degrees()) && !pos1.InCone(beacon2, bait2, 50.Degrees())
            && (beacon1 == beacon2 || (pos1 - beacon1).Length() + 1 < (pos2 - beacon1).Length() && (pos2 - beacon2).Length() + 1 < (pos1 - beacon2).Length());
    }

    private IEnumerable<Beacon> ActiveBeacons() => _beacons.Where(b => b.Activation != default).Take(_maxActive);
}

class NInfernWave1(BossModule module) : InfernWave(module, false, false, 2);
class SInfernWave1(BossModule module) : InfernWave(module, true, false, 2);
class NInfernWave2(BossModule module) : InfernWave(module, false, true, 1);
class SInfernWave2(BossModule module) : InfernWave(module, true, true, 1);
