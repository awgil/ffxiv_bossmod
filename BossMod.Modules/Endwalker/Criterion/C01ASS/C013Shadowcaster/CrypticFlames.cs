namespace BossMod.Endwalker.Criterion.C01ASS.C013Shadowcaster;

class CrypticFlames(BossModule module) : BossComponent(module)
{
    public bool ReadyToBreak { get; private set; }
    public DateTime BreakStart { get; private set; }
    public int NumBroken { get; private set; }
    private readonly int[] _playerOrder = new int[4];
    private readonly List<(Actor laser, int order)> _lasers = [];
    private bool? _firstSetNS;
    private DateTime _breakEnd;

    private const float _laserHalfWidth = 0.75f;
    private const float ArenaEdge = 50;
    private const int InactiveOrder = -1;
    private const int UnbreakableOrder = -2;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var order = _playerOrder[slot];
        if (order != 0)
            hints.Add($"Break order: {order}{(IsTurn(slot) && !SafeToBreak(slot) ? ", wait" : "")}", order == CurrentBreakOrder);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var order = slot < _playerOrder.Length ? _playerOrder[slot] : 0;
        var hasSpot = Module.FindComponent<InfernWave>()?.HasSpot(slot) == true;
        foreach (var (laser, laserOrder) in _lasers)
        {
            if (IsObstacle(slot, laser, laserOrder))
                hints.TemporaryObstacles.Add(ShapeDistance.Rect(laser.Position, LaserEnd(laser), _laserHalfWidth));

            if (laserOrder != order || laserOrder <= 0)
                continue;

            var normal = Normal(laser);
            if (CanBreak(slot, laser, laserOrder))
            {
                var side = normal.Dot(actor.Position - laser.Position) > 0 ? 1 : -1;
                hints.AddForbiddenZone(ShapeDistance.HalfPlane(laser.Position, -side * normal), NumBroken < 4 ? WorldState.FutureTime(3) : _breakEnd);
                continue;
            }

            var gaps = Gaps(laser);
            if (hasSpot || !gaps.Any(g => CanWaitIn(g, laser, order)))
                continue;
            foreach (var g in gaps.Where(g => !CanWaitIn(g, laser, order)))
            {
                var middle = normal * ((g.min + g.max) * 0.5f);
                hints.AddForbiddenZone(ShapeDistance.Rect(laser.Position + middle, LaserEnd(laser) + middle, (g.max - g.min) * 0.5f + 2 * _laserHalfWidth), ReadyToBreak ? _breakEnd : BreakStart);
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var order = _playerOrder[pcSlot];
        foreach (var l in _lasers)
        {
            var color = l.order != order ? ArenaColor.Enemy : CanBreak(pcSlot, l.laser, l.order) ? ArenaColor.Safe : ArenaColor.Danger;
            Arena.AddLine(l.laser.Position, LaserEnd(l.laser), color, 2);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID is OID.NArcaneFont or OID.SArcaneFont)
            _firstSetNS ??= IsNS(actor);
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.FirstBrand:
                SetPlayerOrder(actor, 1);
                BreakStart = status.ExpireAt;
                break;
            case SID.SecondBrand:
                SetPlayerOrder(actor, 2);
                break;
            case SID.ThirdBrand:
                SetPlayerOrder(actor, 3);
                break;
            case SID.FourthBrand:
                SetPlayerOrder(actor, 4);
                break;
            case SID.FirstFlame:
            case SID.SecondFlame:
            case SID.ThirdFlame:
            case SID.FourthFlame:
                ReadyToBreak = true;
                _breakEnd = status.ExpireAt;
                break;
            case SID.Counter:
                var order = status.Extra switch
                {
                    0x1C1 => InactiveOrder,
                    0x1F3 => UnbreakableOrder,
                    0x1C2 or 0x1C6 => 1,
                    0x1C3 or 0x1C7 => 2,
                    0x1C4 or 0x1C8 => 3,
                    0x1C5 or 0x1C9 => 4,
                    _ => 0
                };
                if (order != 0)
                    _lasers.Add((actor, order));
                break;
        }
    }

    public override void OnStatusLose(Actor actor, ActorStatus status)
    {
        if ((SID)status.ID == SID.Counter)
        {
            var broken = _lasers.Any(l => l.laser == actor && l.order > 0);
            _lasers.RemoveAll(l => l.laser == actor);
            if (!broken)
                return;
            if (NumBroken++ == 0)
                _firstSetNS = IsNS(actor);
        }
    }

    private void SetPlayerOrder(Actor player, int order)
    {
        if (Raid.TryFindSlot(player, out var slot) && slot < _playerOrder.Length)
            _playerOrder[slot] = order;
    }

    public int TurnsUntilBreak(int slot)
    {
        var turn = _playerOrder[slot] - 1;
        return turn < 0 || NumBroken > turn + 4 ? 100 : NumBroken > turn ? turn + 4 - NumBroken : turn - NumBroken;
    }

    public bool CanBreakNow(int slot) => _lasers.Any(l => CanBreak(slot, l.laser, l.order));

    public Func<WPos, float> WaitCost(int slot, WPos from)
    {
        var order = _playerOrder[slot];
        var approach = TurnsUntilBreak(slot) < 2;
        var checks = _lasers.Where(l => l.order != InactiveOrder).Select(l =>
        {
            var own = l.order > 0 && l.order == order;
            var firstSet = IsNS(l.laser) == (_firstSetNS ?? true);
            var gaps = own ? Gaps(l.laser).Where(g => CanWaitIn(g, l.laser, order)).ToList() : [];
            var normal = Normal(l.laser);
            return (l.laser, normal, own, gaps, blocks: IsObstacle(slot, l.laser, l.order), start: normal.Dot(from - l.laser.Position),
                approach: own && approach && firstSet == NumBroken <= order - 1, row: own && !firstSet && NumBroken < 4);
        }).ToList();
        return pos =>
        {
            var cost = 0f;
            foreach (var c in checks)
            {
                var offset = c.normal.Dot(pos - c.laser.Position);
                if (Math.Abs(offset) < 2 * _laserHalfWidth || c.blocks && c.start * offset <= 0)
                    return float.MaxValue;
                if (!c.own)
                    continue;
                var index = c.gaps.FindIndex(g => g.min < offset && offset < g.max);
                if (index < 0)
                    return float.MaxValue;
                if (c.approach)
                    cost += 4 * offset * offset;
                if (c.row && c.gaps[index] is var gap && (gap.min > -ArenaEdge && gap.max < ArenaEdge) != order <= 2)
                    cost += 1000;
            }
            return cost;
        };
    }

    private List<(float min, float max)> Gaps(Actor laser)
    {
        List<float> edges = [-ArenaEdge, ArenaEdge];
        edges.AddRange(_lasers.Where(l => l.order > 0 && IsNS(l.laser) == IsNS(laser)).Select(l => Normal(laser).Dot(l.laser.Position - laser.Position)));
        edges.Sort();
        return [.. edges.Zip(edges.Skip(1))];
    }

    private bool CanWaitIn((float min, float max) gap, Actor laser, int order) => gap.max - gap.min >= 4 && !_lasers.Any(l =>
    {
        var offset = Normal(laser).Dot(l.laser.Position - laser.Position);
        return l.order > order && IsNS(l.laser) == IsNS(laser) && (gap.min >= 0 ? offset > 0 && offset <= gap.min : offset < 0 && offset >= gap.max);
    });

    private bool IsObstacle(int slot, Actor laser, int order) => order == UnbreakableOrder || order > 0 && ReadyToBreak && !CanBreak(slot, laser, order);

    private bool SafeToBreak(int slot) => Raid[slot]?.FindStatus(SID.MagicVulnerabilityUp) == null && Module.FindComponent<InfernWave>()?.PreventsBreak(slot) != true;

    private bool IsTurn(int slot) => ReadyToBreak && _playerOrder[slot] == CurrentBreakOrder;

    private static WDir Normal(Actor laser) => IsNS(laser) ? new(1, 0) : new(0, 1);

    private static bool IsNS(Actor actor) => Math.Abs(actor.Rotation.ToDirection().Z) > 0.5f;

    private WPos LaserEnd(Actor laser)
    {
        var dir = laser.Rotation.ToDirection();
        return laser.Position + 2 * dir * dir.Dot(Module.Center - laser.Position);
    }

    private bool CanBreak(int slot, Actor laser, int laserOrder)
        => slot < _playerOrder.Length && laserOrder == _playerOrder[slot] && IsTurn(slot) && IsNS(laser) == (_firstSetNS ?? true) == NumBroken < 4 && SafeToBreak(slot);

    private int CurrentBreakOrder => NumBroken switch
    {
        < 4 => NumBroken + 1,
        < 8 => NumBroken - 4 + 1,
        _ => 0
    };
}
