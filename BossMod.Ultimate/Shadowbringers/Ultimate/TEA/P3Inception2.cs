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

        var assignments = Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(Raid);

        for (var i = 0; i < _takeOrder.Length; i++)
            _takeOrder[i] = assignments[i] switch
            {
                PartyRolesConfig.Assignment.MT => 0,
                PartyRolesConfig.Assignment.OT => 1,
                _ => 2
            };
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

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_numAetheroplasmsDone < 4)
            return;

        if (((TEA)Module).BruteJustice() is not { } bj || ((TEA)Module).AlexPrime() is not { } alex)
            return;

        Angle[] baitAngles = [
            bj.DirectionTo(alex).MirrorZ().ToAngle(),
            (Arena.Center - bj.Position).ToAngle(),
            bj.AngleTo(alex)
        ];

        var order = _takeOrder[slot];
        var baiterAngle = baitAngles.BoundSafeAt(NumCasts);
        if (order == NumCasts)
        {
            var dest = bj.Position + baiterAngle.ToDirection() * 5;
            hints.AddDestinationForced(dest, actor.Position, _nextBait);
            hints.GoalZones.Add(AIHints.GoalProximity(dest, 15, 1)); // move close to bait spot while it's covered by tetrashatters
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
}
