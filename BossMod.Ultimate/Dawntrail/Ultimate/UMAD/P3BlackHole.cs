namespace BossMod.Dawntrail.Ultimate.UMAD;

class P3EarthquakeRaidwide(BossModule module) : Components.RaidwideCast(module, AID.EarthquakeRaidwide);
class P3EarthHints(BossModule module) : BossComponent(module)
{
    readonly List<Actor> _accretions = [];
    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.Accretion)
        {
            if (actor.FindStatus(SID.FirstInLine) != null)
                _accretions.Insert(0, actor);
            else
                _accretions.Add(actor);
        }

        if ((SID)status.ID == SID.FirstInLine && _accretions.Contains(actor))
        {
            _accretions.Remove(actor);
            _accretions.Insert(0, actor);
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_accretions.Count > 0)
            hints.Add($"Accretions: {string.Join(", ", _accretions.Select(a => a.Name))}");
    }
}

class P3KefkaIndicator(BossModule module) : BossComponent(module)
{
    Actor? _bigKefka;
    bool offset;

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.P3Max)
        {
            _bigKefka = actor;
            offset = true;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.StandOnArena)
            offset = false;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_bigKefka is { } k)
            Arena.Actor(offset ? k.Position - k.Rotation.ToDirection() * 20 : k.Position, k.Rotation, ArenaColor.Object);
    }
}

class P3SlapHappy(BossModule module) : Components.GenericAOEs(module)
{
    public bool Risky = true;
    readonly List<AOEInstance> _predicted = [];

    const float Displacement = 10;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted.Select(p => p with { Risky = Risky });

    // only draw the next two slams, so that you can more clearly see
    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        var otherFirst = Module.FindComponent<P3DamningEdict>() != null || Module.FindComponent<P3LatLongShockwave>() != null;
        // later one first, so the next slam is drawn on top
        for (var i = Math.Min(2, _predicted.Count) - 1; i >= 0; --i)
            _predicted[i].Shape.Draw(Arena, _predicted[i].Origin, default, i == 0 && !otherFirst ? ArenaColor.Danger : ArenaColor.AOE);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        WDir br;
        DateTime activation;
        switch ((AID)spell.Action.ID)
        {
            case AID.SlapHappyLeftHand:
                br = spell.Rotation.ToDirection().OrthoL() * Displacement;
                activation = Module.CastFinishAt(spell);
                _predicted.Add(new(new AOEShapeCircle(13), Arena.Center + br + br.OrthoL(), default, activation.AddSeconds(0.8f)));
                _predicted.Add(new(new AOEShapeCircle(13), Arena.Center + br, default, activation.AddSeconds(1.3f)));
                _predicted.Add(new(new AOEShapeCircle(13), Arena.Center + br + br.OrthoR(), default, activation.AddSeconds(2.1f)));
                _predicted.Add(new(new AOEShapeCircle(6), Arena.Center, default, activation.AddSeconds(3.3f)));
                break;
            case AID.SlapHappyRightHand:
                br = spell.Rotation.ToDirection().OrthoR() * Displacement;
                activation = Module.CastFinishAt(spell);
                _predicted.Add(new(new AOEShapeCircle(13), Arena.Center + br + br.OrthoR(), default, activation.AddSeconds(0.8f)));
                _predicted.Add(new(new AOEShapeCircle(13), Arena.Center + br, default, activation.AddSeconds(1.3f)));
                _predicted.Add(new(new AOEShapeCircle(13), Arena.Center + br + br.OrthoL(), default, activation.AddSeconds(2.1f)));
                _predicted.Add(new(new AOEShapeCircle(6), Arena.Center, default, activation.AddSeconds(3.3f)));
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.SlapHappyBig or AID.SlapHappySmall)
        {
            NumCasts++;
            if (_predicted.Count > 0)
                _predicted.RemoveAt(0);
        }
    }
}

class P3SlapHappyShockwave(BossModule module) : Components.UntelegraphedBait(module)
{
    int _numExpected;
    public bool Resolved { get; private set; }

    readonly UMADConfig _config = Service.Config.Get<UMADConfig>();

    Angle _bossFacing;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        DateTime activation;
        switch ((AID)spell.Action.ID)
        {
            case AID.SlapHappyLeftHand:
                _bossFacing = spell.Rotation;
                _numExpected = 3;
                activation = Module.CastFinishAt(spell, 3.4f);
                CurrentBaits.Add(new(Arena.Center, Raid.WithSlot().WhereActor(a => a.Class.IsDD()).Mask(), new AOEShapeCone(100, 30.Degrees()), activation, count: 1));
                CurrentBaits.Add(new(Arena.Center, Raid.WithSlot().WhereActor(a => a.Class.GetClassCategory() == ClassCategory.Healer).Mask(), new AOEShapeCone(100, 30.Degrees()), activation, count: 1));
                CurrentBaits.Add(new(Arena.Center, Raid.WithSlot().WhereActor(a => a.Class.GetClassCategory() == ClassCategory.Tank).Mask(), new AOEShapeCone(100, 30.Degrees()), activation, count: 1));
                break;
            case AID.SlapHappyRightHand:
                _bossFacing = spell.Rotation;
                _numExpected = 1;
                activation = Module.CastFinishAt(spell, 3.4f);
                CurrentBaits.Add(new(Arena.Center, Raid.WithSlot().WhereActor(a => a.Role != Role.Tank).Mask(), new AOEShapeCone(100, 30.Degrees()), activation, count: 1, stackSize: 8));
                break;
        }
    }

    public override void AddMovementHints(int slot, Actor actor, MovementHints movementHints)
    {
        if (!_config.P3SlapHappyHints)
            return;

        if (CurrentBaits.Count == 1)
            movementHints.Add((actor.Position, Arena.Center + _bossFacing.ToDirection().OrthoL() * 8.485f, EnableHints ? ArenaColor.Safe : ArenaColor.Danger));

        if (CurrentBaits.Count == 3)
        {
            if (actor.Class.IsDD())
                movementHints.Add((actor.Position, Arena.Center + (_bossFacing - 45.Degrees()).ToDirection() * 8.485f, EnableHints ? ArenaColor.Safe : ArenaColor.Danger));
            if (actor.Role == Role.Healer)
                movementHints.Add((actor.Position, Arena.Center + (_bossFacing - 90.Degrees()).ToDirection() * 8.485f, EnableHints ? ArenaColor.Safe : ArenaColor.Danger));
            if (actor.Role == Role.Tank)
                movementHints.Add((actor.Position, Arena.Center + (_bossFacing - 135.Degrees()).ToDirection() * 8.485f, EnableHints ? ArenaColor.Safe : ArenaColor.Danger));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.SlapHappyShockingImpact or AID.SlapHappyShockwave)
        {
            NumCasts++;
            if (NumCasts >= _numExpected)
            {
                CurrentBaits.Clear();
                Resolved = true;
            }
        }
    }
}

class P3Blackhole(BossModule module) : Components.Voidzone(module, 2, OID.BlackHoleP3);

class P3Nothingness : Components.BaitAwayTethers
{
    readonly UMADConfig _config = Service.Config.Get<UMADConfig>();

    record struct TargetOrder(char Role, int Order);
    readonly TargetOrder[] _order = new TargetOrder[8];

    class Blackhole
    {
        public required Actor Hole;
        public bool Predicted; // true if this blackhole hasn't spawned a tether yet, but is going to
        public int CastsLeft;
        public TargetOrder DesiredTarget;
        public TargetOrder DesiredNextTarget;
        public bool SwapImminent => DesiredTarget != DesiredNextTarget && CastsLeft > 1;
    }

    readonly List<Blackhole> _holes = [];

    public P3Nothingness(BossModule module) : base(module, new AOEShapeRect(125, 3), (uint)TetherID.BlackHole, AID.Nothingness)
    {
        DrawTethers = false;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var hints_ = 0;

        var order = _order[slot];
        if (order != default)
        {
            var os = order.Role == 'D' ? "DPS" : order.Role == 'S' ? "Support" : order.Role == 'A' ? "Accretion" : "";
            hints.Add($"Order: {os} {order.Order}", false);
        }

        if (_holes.Any(h => h.Predicted && h.DesiredTarget == _order[slot] || h.DesiredNextTarget == _order[slot] && h.SwapImminent))
            hints.Add("Prepare to take tether!", false);

        foreach (var b in CurrentBaits)
        {
            if (_holes.FirstOrDefault(h => h.Hole == b.Source) is { } hole && hole.DesiredTarget != default)
            {
                if (b.Target == actor && hole.DesiredTarget != _order[slot])
                {
                    hints_++;
                    hints.Add("Pass tether!");
                }
                else if (b.Target != actor && hole.DesiredTarget == _order[slot])
                {
                    hints_++;
                    hints.Add("Take tether!");
                }
            }
        }

        if (hints_ == 0)
            base.AddHints(slot, actor, hints);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        base.OnTethered(source, tether);

        if ((TetherID)tether.ID == TetherID.BlackHole)
        {
            _holes.RemoveAll(h => h.Hole == source && h.Predicted);
            if (!_holes.Any(h => h.Hole == source))
            {
                _holes.Add(new() { Hole = source, CastsLeft = NumCasts is < 3 or >= 21 ? 1 : 3 });
                AssignHoles();
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            foreach (var h in _holes)
                if (h.Hole == caster)
                    h.CastsLeft--;
            _holes.RemoveAll(h => h.CastsLeft <= 0);
            AssignHoles();
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);

        foreach (var bh in _holes)
        {
            if (CurrentBaits.FirstOrNull(b => b.Source == bh.Hole) is { } bait)
            {
                var isMine = bh.DesiredTarget == _order[pcSlot] || bh.DesiredTarget == default && bait.Target == pc;
                var color = isMine ? ArenaColor.Safe : ArenaColor.Danger;
                var width = (bait.Target == pc) == isMine ? 1 : 2;

                if (bh.DesiredNextTarget == _order[pcSlot] && bh.SwapImminent)
                    width = 2;

                Arena.AddLineWithShadow(bait.Source.Position, bait.Target.Position, color, width);
            }
            else if (bh.Predicted && bh.DesiredTarget == _order[pcSlot])
                Arena.AddCircle(bh.Hole.Position, 1, ArenaColor.Danger, 2);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.BlackHoleP3)
            AssignHoles();
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        var order = (SID)status.ID switch
        {
            SID.FirstInLine => 1,
            SID.SecondInLine => 2,
            SID.ThirdInLine => 3,
            _ => 0
        };

        if (order > 0 && Raid.TryFindSlot(actor, out var slot))
        {
            _order[slot].Order = order;
            if (_order[slot].Role == default)
                _order[slot].Role = actor.Class.IsDD() ? 'D' : 'S';
        }

        if ((SID)status.ID == SID.Accretion && Raid.TryFindSlot(actor, out slot))
            _order[slot] = _order[slot] with { Role = 'A' };
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
    {
        if (ActiveBaitsOn(pc).Any(b => _holes.Any(h => h.DesiredTarget == _order[playerSlot])))
            return PlayerPriority.Interesting;

        return base.CalcPriority(pcSlot, pc, playerSlot, player, ref customColor);
    }

    void AssignHoles()
    {
        _holes.RemoveAll(h => h.Predicted);
        foreach (var h in _holes)
        {
            h.DesiredTarget = default;
            h.DesiredNextTarget = default;
        }

        var iteration = (NumCasts, _holes.Count(h => !h.Predicted)) switch
        {
            (0, 1) => 0,
            (1, 2) => 1,
            (3, 3) => 2,
            (6, 3) => 3,
            (9, 3) => 4,
            (12, 3) => 5,
            (15, 3) => 6,
            (18, 3) => 7,
            (21, 2) => 8,
            (23, 1) => 9,
            _ => -1
        };

        if (iteration < 0)
            return;

        var bhOrder = _config.P3BlackholeStrategy switch
        {
            UMADConfig.P3BlackholeStrategyType.DSA => BlackholeOrder.DSA,
            UMADConfig.P3BlackholeStrategyType.SDA => BlackholeOrder.SDA,
            UMADConfig.P3BlackholeStrategyType.DoubleTether => BlackholeOrder.DoubleTether,
            _ => []
        };

        if (bhOrder.Length == 0)
            return;

        if (((UMAD)Module).KefkaP3() is not { } k3)
        {
            ReportError("unable to assign tethers - can't find kefka???");
            return;
        }

        // set 2 spawns CCW of set 1
        if (iteration == 0)
        {
            var dirFirst = _holes[0].Hole.Position - Arena.Center;
            var allHoles = WorldState.Actors.Where(a => (OID)a.OID == OID.BlackHoleP3);
            _holes.Add(new()
            {
                Hole = allHoles.Closest(Arena.Center + dirFirst.OrthoL())!,
                Predicted = true,
            });
            _holes.Add(new()
            {
                Hole = allHoles.Closest(Arena.Center - dirFirst)!,
                Predicted = true,
            });
        }

        // last tether spawns CW of set 9
        if (iteration == 8)
        {
            var dirFirst = (_holes[0].Hole.Position - Arena.Center + (_holes[1].Hole.Position - Arena.Center)) * 0.5f;
            var allHoles = WorldState.Actors.Where(a => (OID)a.OID == OID.BlackHoleP3);
            _holes.Add(new()
            {
                Hole = allHoles.Closest(Arena.Center + dirFirst.Rotate(-135.Degrees()))!,
                Predicted = true
            });
        }

        // the closest hole to kefka's right is at least 45 degrees away, whereas the one directly under him may be <1 degree counterclockwise, but should still be treated as the basis for prioritization
        var holesOrdered = _holes.ClockOrderWith(bh => bh.Hole, k3, k3.Position + (k3.Rotation + 5.Degrees()).ToDirection());

        int i = 0, j = 0;
        foreach (var blackhole in holesOrdered)
        {
            var assignment = blackhole.Predicted ? bhOrder[iteration + 1][j++] : bhOrder[iteration][i++];
            blackhole.DesiredTarget = new(assignment.Role, assignment.Order);

            if (iteration is >= 2 and < 7)
            {
                var nextAssignment = bhOrder[iteration + 1][i - 1];
                blackhole.DesiredNextTarget = new(nextAssignment.Role, nextAssignment.Order);
            }
        }
    }
}

class P3DamningEdict(BossModule module) : Components.StandardAOEs(module, AID.DamningEdict, new AOEShapeRect(60, 40));
class P3HotTail(BossModule module) : Components.StandardAOEs(module, AID.LookUponMeAndDespair, new AOEShapeRect(100, 8));
