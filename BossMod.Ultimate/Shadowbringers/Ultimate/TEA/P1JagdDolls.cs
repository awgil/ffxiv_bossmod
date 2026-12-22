namespace BossMod.Shadowbringers.Ultimate.TEA;

// first exhaust: 5.1s
class P1JagdDolls(BossModule module) : BossComponent(module)
{
    public int NumExhausts { get; private set; }
    private readonly List<Actor> _dolls = [];
    private readonly HashSet<ulong> _exhaustsDone = [];

    private readonly Actor?[] _dollsByAssignment = new Actor?[8];
    private bool _assignmentsValid;
    private readonly int[] _feedOrder = Utils.MakeArray(PartyState.MaxPartySize, -1);

    private readonly bool _forbidDolls = Service.Config.Get<TEAConfig>().P1DollPullSafety;

    DateTime NextExhaust;
    public int NumFeeds { get; private set; }
    private const float _exhaustRadius = 8.8f;

    private IEnumerable<Actor> ActiveDolls => _dolls.Where(d => d.IsTargetable && !d.IsDead);
    public bool Active => ActiveDolls.Any();

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (NumExhausts < 2 && ActiveDolls.InRadius(actor.Position, _exhaustRadius).Count() > 1)
            hints.Add("GTFO from exhaust!");

        if (_assignmentsValid && _dollsByAssignment[slot] is { IsTargetable: true } doll)
        {
            var actual = doll.HPRatio * 100;
            var pending = doll.PendingHPRatio * 100;
            var hint = $"Doll HP: {actual:f0}%";
            if (pending != actual)
                hint += $" (pending: {pending:f0}%)";
            hints.Add(hint, false);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var t in _dolls)
        {
            var isMine = _assignmentsValid && _dollsByAssignment[slot] == t;

            if (hints.FindEnemy(t) is { } enemy)
            {
                enemy.ForbidDOTs = true;

                // m1 should pull to m2 spot immediately after exhaust so that the tanks can go to mid without worrying
                if (isMine && _feedOrder[slot] == 0 && NumExhausts > 0 && Module.FindComponent<P1LivingLiquidAI>() is { RelativeSouth: var s })
                    enemy.DesiredPosition = Arena.Center + (s + 40.Degrees()).ToDirection() * 9;

                if (enemy.Actor.PendingHPRatio < 0.25f)
                {
                    enemy.Priority = AIHints.Enemy.PriorityForbidden;

                    // feed
                    if (isMine && enemy.Actor.HPRatio < 0.25f && NumFeeds + 1 >= _feedOrder[slot])
                    {
                        var feedTarget = Module.PrimaryActor;
                        if (((TEA)Module).LiquidHand() is { } hand && actor.DistanceToHitbox(hand) < actor.DistanceToHitbox(feedTarget))
                            feedTarget = hand;

                        enemy.DesiredPosition = feedTarget.Position;
                    }
                    continue;
                }

                if (isMine)
                {
                    enemy.Priority = 1;
                    enemy.ShouldBeTargeted = true;
                }
                else if (_forbidDolls && _assignmentsValid)
                    enemy.Priority = AIHints.Enemy.PriorityForbidden;
            }
        }

        if (NextExhaust < WorldState.FutureTime(2) && NumExhausts < 2)
        {
            var exhausts = _dolls.Where(d => d.IsTargetable).Select(d => ShapeDistance.Circle(d.Position, _exhaustRadius)).ToList();
            if (exhausts.Count < 2)
                return;

            hints.AddForbiddenZone(Sdf.Discrete(ShapeDistance.CountMoreThan(exhausts, 1)), NextExhaust);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var doll in ActiveDolls)
        {
            var isMine = _assignmentsValid && _dollsByAssignment[pcSlot] == doll;

            Arena.Actor(doll, isMine ? ArenaColor.Enemy : ArenaColor.Object);

            if (NumExhausts < 2)
                Arena.AddCircle(doll.Position, _exhaustRadius, ArenaColor.Danger);

            var tether = WorldState.Actors.Find(doll.Tether.Target);
            if (tether != null)
                Arena.AddLine(doll.Position, tether.Position, ArenaColor.Danger);
            else if (isMine)
                Arena.AddCircle(doll.Position, 1.5f, ArenaColor.Safe);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Exhaust && NumExhausts < 2)
        {
            if (!_exhaustsDone.Contains(caster.InstanceID))
            {
                NumExhausts = 1;
                NextExhaust = WorldState.FutureTime(10.7f);
                _exhaustsDone.Add(caster.InstanceID);
            }
            else
            {
                NumExhausts = 2;
            }
        }

        if ((AID)spell.Action.ID == AID.ReducibleComplexity)
            NumFeeds++;
    }

    public override void OnTargetable(Actor actor)
    {
        if ((OID)actor.OID == OID.JagdDoll)
        {
            _dolls.Add(actor);
            if (_dolls.Count == 4)
            {
                AssignDolls();
                NextExhaust = WorldState.FutureTime(5.1f);
            }
        }
    }

    private void AssignDolls()
    {
        if (Module.FindComponent<P1LivingLiquidAI>()?.RelativeSouth is not { } relSouth)
        {
            ReportError("Dolls present but not enough puddles here, giving up");
            return;
        }

        var dolls = new Actor[4];
        foreach (var doll in _dolls)
        {
            var dollRel = (doll.Position - Arena.Center).ToAngle();
            var dollOrder = (dollRel - relSouth).Normalized().Deg switch
            {
                > 0 and < 90 => 2,
                > 90 and < 180 => 1,
                < 0 and > -90 => 3,
                _ => 0
            };
            dolls[dollOrder] = doll;
        }

        foreach (var (slot, groupd) in Service.Config.Get<TEAConfig>().P1DollAssignments.Resolve(Raid))
        {
            _assignmentsValid = true;
            _dollsByAssignment[slot] = dolls.BoundSafeAt(groupd);
        }

        foreach (var (slot, groupi) in Service.Config.Get<TEAConfig>().P1DollFeedOrder.Resolve(Raid))
            _feedOrder[slot] = groupi < 4 ? groupi : -1;
    }
}
