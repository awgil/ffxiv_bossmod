namespace BossMod.Endwalker.Criterion.C01ASS.C011Silkie;

class PuffTethers(BossModule module, bool originAtBoss) : BossComponent(module)
{
    private readonly bool _originAtBoss = originAtBoss;
    private readonly PuffTracker? _tracker = module.FindComponent<PuffTracker>();
    private SlipperySoap.Color _bossColor;

    private readonly Dictionary<Actor, Angle> _pullDirs = [];
    private DateTime _pullResolve;
    private bool _recalculate;

    private const uint _hintColor = 0x40008080;
    private const float _pullDistance = 10;
    private const float _mergeDistance = 4.5f;

    public override void Update()
    {
        if (_recalculate)
        {
            _recalculate = false;
            CalculatePullDirections();
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var (puff, dir) in _pullDirs)
            if (puff.Tether.Target == actor.InstanceID)
                hints.AddForbiddenZone(ShapeDistance.InvertedCone(puff.Position, 60, dir, 10.Degrees()), _pullResolve);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (_tracker == null)
            return;
        DrawTetherHints(pc, _tracker.ChillingPuffs, false);
        DrawTetherHints(pc, _tracker.FizzlingPuffs, true);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_tracker == null)
            return;
        DrawTether(pc, _tracker.ChillingPuffs);
        DrawTether(pc, _tracker.FizzlingPuffs);
        foreach (var (puff, dir) in _pullDirs)
            if (puff.Tether.Target == pc.InstanceID)
                Arena.AddCircle(puff.Position + _pullDistance * dir.ToDirection(), 1, ArenaColor.Safe, 2);
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.PuffAndTumble)
        {
            _pullResolve = WorldState.FutureTime(6);
            _recalculate = true;
        }
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if (actor != Module.PrimaryActor)
            return;
        var color = SlipperySoap.ColorForStatus(status.ID);
        if (color != SlipperySoap.Color.None)
            _bossColor = color;
    }

    private void DrawTetherHints(Actor player, List<Actor> puffs, bool yellow)
    {
        var source = puffs.Find(p => p.Tether.Target == player.InstanceID);
        if (source == null)
            return;

        var moveDir = (player.Position - source.Position).Normalized();
        var movePos = source.Position + 10 * moveDir;
        var moveAngle = Angle.FromDirection(moveDir);
        if (yellow)
        {
            C011Silkie.ShapeYellow.Draw(Arena, movePos, moveAngle + 45.Degrees(), _hintColor);
            C011Silkie.ShapeYellow.Draw(Arena, movePos, moveAngle + 135.Degrees(), _hintColor);
            C011Silkie.ShapeYellow.Draw(Arena, movePos, moveAngle - 135.Degrees(), _hintColor);
            C011Silkie.ShapeYellow.Draw(Arena, movePos, moveAngle - 45.Degrees(), _hintColor);
        }
        else
        {
            C011Silkie.ShapeBlue.Draw(Arena, movePos, moveAngle, _hintColor);
        }

        var bossOrigin = _originAtBoss ? Module.PrimaryActor.Position : Module.Center;
        switch (_bossColor)
        {
            case SlipperySoap.Color.Green:
                C011Silkie.ShapeGreen.Draw(Arena, bossOrigin, new(), _hintColor);
                break;
            case SlipperySoap.Color.Blue:
                C011Silkie.ShapeBlue.Draw(Arena, bossOrigin, new(), _hintColor);
                break;
        }
    }

    private void CalculatePullDirections()
    {
        _pullDirs.Clear();
        if (_tracker == null)
            return;

        var puffs = _tracker.ChillingPuffs.Concat(_tracker.FizzlingPuffs).Where(p => p.Tether.ID == (uint)TetherID.PuffAndTumble).OrderBy(p => p.InstanceID).ToList();
        if (puffs.Count == 0)
            return;

        var washed = _tracker.WashedPuffs;
        var safe = _bossColor switch
        {
            SlipperySoap.Color.Green => SafeSpots(C011Silkie.ShapeGreen, _originAtBoss ? Module.PrimaryActor.Position : Module.Center),
            SlipperySoap.Color.Blue => SafeSpots(C011Silkie.ShapeBlue, _originAtBoss ? Module.PrimaryActor.Position : Module.Center),
            _ => UInt128.MaxValue
        };
        foreach (var p in washed.Where(p => WillBeRecolored(p.Position)))
            safe &= _bossColor == SlipperySoap.Color.Blue ? SafeSpots(C011Silkie.ShapeBlue, p.Position) : SafeSpots(C011Silkie.ShapeGreen, p.Position);

        List<(WPos pos, Angle dir, UInt128 safe)>[] options = [.. puffs.Select(p => PullOptions(p, washed))];
        var current = new (WPos pos, Angle dir)[puffs.Count];
        var best = new Angle[puffs.Count];
        var bestScore = 0;
        Search(0, safe);
        if (bestScore > 0)
            for (var i = 0; i < best.Length; ++i)
                _pullDirs[puffs[i]] = best[i];

        void Search(int index, UInt128 remaining)
        {
            var score = (int)UInt128.PopCount(remaining);
            if (score <= bestScore)
                return;
            if (index == puffs.Count)
            {
                bestScore = score;
                for (var i = 0; i < best.Length; ++i)
                    best[i] = current[i].dir;
                return;
            }
            foreach (var o in options[index])
            {
                if (current.Take(index).Any(c => c.pos.InCircle(o.pos, _mergeDistance)))
                    continue;
                current[index] = (o.pos, o.dir);
                Search(index + 1, remaining & o.safe);
            }
        }
    }

    private List<(WPos pos, Angle dir, UInt128 safe)> PullOptions(Actor puff, List<Actor> washed)
    {
        List<(WPos, Angle, UInt128)> res = [];
        var yellow = _tracker!.FizzlingPuffs.Contains(puff);
        for (var i = 0; i < 8; ++i)
        {
            var dir = (45 * i).Degrees();
            var pos = puff.Position + _pullDistance * dir.ToDirection();
            var offset = (pos - Module.Center).Abs();
            if (Math.Max(offset.X, offset.Z) > Module.Bounds.Radius + 0.1f || WillBeRecolored(pos) || washed.Any(w => w.Position.InCircle(pos, _mergeDistance)))
                continue;
            var safe = yellow
                ? SafeSpots(C011Silkie.ShapeYellow, pos, dir + 45.Degrees()) & SafeSpots(C011Silkie.ShapeYellow, pos, dir + 135.Degrees()) & SafeSpots(C011Silkie.ShapeYellow, pos, dir - 135.Degrees()) & SafeSpots(C011Silkie.ShapeYellow, pos, dir - 45.Degrees())
                : SafeSpots(C011Silkie.ShapeBlue, pos, dir);
            res.Add((pos, dir, safe));
        }
        return res;
    }

    private UInt128 SafeSpots(AOEShape shape, WPos origin, Angle rotation = default)
    {
        UInt128 res = 0;
        for (var i = 0; i < 100; ++i)
            if (!shape.Check(Module.Center + new WDir(-18 + 4 * (i % 10), -18 + 4 * (i / 10)), origin, rotation))
                res |= UInt128.One << i;
        return res;
    }

    private bool WillBeRecolored(WPos pos)
        => Module.Components.OfType<SqueakyCleanE>().Any(c => c.Check(0, Module.PrimaryActor, pos)) || Module.Components.OfType<SqueakyCleanW>().Any(c => c.Check(0, Module.PrimaryActor, pos));

    private void DrawTether(Actor player, List<Actor> puffs)
    {
        var source = puffs.Find(p => p.Tether.Target == player.InstanceID);
        if (source != null)
        {
            Arena.AddLine(source.Position, player.Position, ArenaColor.Danger);
        }
    }
}
class PuffTethers1(BossModule module) : PuffTethers(module, false);
class PuffTethers2(BossModule module) : PuffTethers(module, true);
