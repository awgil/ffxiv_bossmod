namespace BossMod.Shadowbringers.Ultimate.TEA;

// baited flarethrowers
class P3Inception2 : Components.GenericBaitAway
{
    private int _numAetheroplasmsDone;
    private BitMask _taken;
    private DateTime _nextBait;
    private readonly int[] _takeOrder = Utils.MakeArray(PartyState.MaxPartySize, -1);

    private static readonly AOEShapeCone _shape = new(100, 45.Degrees()); // TODO: verify angle

    public P3Inception2(BossModule module) : base(module)
    {
        // assume first two are baited by tanks
        ForbiddenPlayers = Raid.WithSlot(true).WhereActor(a => a.Role != Role.Tank).Mask();
        _nextBait = WorldState.FutureTime(28.5f);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        hints.Add($"Take order: {string.Join(", ", _takeOrder)}");
    }

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_numAetheroplasmsDone >= 4) // do not show anything until all aetheroplasms (part 1 of the mechanic) are done
        {
            var source = ((TEA)Module).BruteJustice();
            var target = source != null ? Raid.WithoutSlot().Closest(source.Position) : null;
            if (source != null && target != null)
                CurrentBaits.Add(new(source, target, _shape));
        }
    }

    // AI impl ignores the visual hints, we just have the closest 3 tethered players bait; flarethrower isn't a stack so it's fine
    // the standard MT -> OT -> party strat is for ease of human consumption, but if the tank gets the worst possible tether spot, it's a bit silly
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (((TEA)Module).BruteJustice() is not { } bj || ((TEA)Module).AlexPrime() is not { } alex)
            return;

        var order = _takeOrder[slot];
        if (order >= 0)
            hints.GoalZones.Add(AIHints.GoalProximity(bj.Position, 15, 2));

        if (_numAetheroplasmsDone < 4)
            return;

        var baiterAngle = bj.DirectionTo(alex).MirrorZ().ToAngle();
        if (order == NumCasts)
        {
            var dest = bj.Position + baiterAngle.ToDirection() * 5;
            hints.AddDestinationForced(dest, actor.Position, _nextBait);
        }
        else
        {
            hints.AddForbiddenZone(ShapeDistance.Cone(bj.Position, 100, baiterAngle, 45.Degrees()), _nextBait);
            hints.AddForbiddenZone(ShapeDistance.Circle(bj.Position, 6), _nextBait);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Aetheroplasm:
                ++_numAetheroplasmsDone;
                break;
            case AID.FlarethrowerP3:
                ++NumCasts;
                _nextBait = WorldState.FutureTime(2.2f);
                foreach (var t in spell.Targets)
                {
                    var slot = Raid.FindSlot(t.ID);
                    _taken.Set(slot);
                    ForbiddenPlayers.Set(slot);
                }
                if (ForbiddenPlayers.Raw == 0xff)
                {
                    // assume after both tanks have taken, rest is taken by raid
                    ForbiddenPlayers = _taken;
                }
                break;
        }
    }

    // crystals have spot=default so we skip
    internal void AssignBaiters(WPos[] baitSpots)
    {
        if (((TEA)Module).BruteJustice() is not { } bj)
        {
            ReportError("BJ is missing, good luck!");
            return;
        }

        var indexed = baitSpots.Index().Where(p => p.Item != default).ToList();

        indexed.SortBy(i => (bj.Position - i.Item).LengthSq());

        var i = 0;
        foreach (var (slot, _) in indexed.Take(3))
            _takeOrder[slot] = i++;
    }
}
