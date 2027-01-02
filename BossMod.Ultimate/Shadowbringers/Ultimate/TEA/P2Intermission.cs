namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2IntermissionLimitCut(BossModule module) : LimitCut(module, 3.2f, false);

class P2IntermissionHawkBlaster(BossModule module) : Components.GenericAOEs(module, AID.HawkBlasterIntermission)
{
    public Angle BlasterStartingDirection { get; private set; }

    private const float _blasterOffset = 14;
    private static readonly AOEShapeCircle _blasterShape = new(10);

    public DateTime NextExpected;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var c in FutureBlasterCenters())
            yield return new(_blasterShape, c, Activation: NextExpected.AddSeconds(2.2f), Risky: false);
        foreach (var c in ImminentBlasterCenters())
            yield return new(_blasterShape, c, Activation: NextExpected, Color: ArenaColor.Danger);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var aoe in ActiveAOEs(slot, actor))
            hints.AddForbiddenZone(aoe.DistV, aoe.Activation); // add normal hints for non-risky blasters

        if (NumCasts == 0)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Arena.Center, 4), NextExpected);
    }

    // TODO: reconsider
    public override void AddMovementHints(int slot, Actor actor, MovementHints movementHints)
    {
        if (SafeSpotHint(slot) is var safespot && safespot != null)
            movementHints.Add(actor.Position, safespot.Value, ArenaColor.Safe);
    }

    // TODO: reconsider
    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (SafeSpotHint(pcSlot) is var safespot && safespot != null)
            Arena.AddCircle(safespot.Value, 1, ArenaColor.Safe);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            if (NumCasts == 0)
            {
                var offset = spell.TargetXZ - Module.Center;
                // a bit of a hack: most strats (lpdu etc) select a half between W and NE inclusive to the 'first' group; ensure 'starting' direction is one of these
                var invert = Math.Abs(offset.Z) < 2 ? offset.X > 0 : offset.Z > 0;
                if (invert)
                    offset = -offset;
                BlasterStartingDirection = Angle.FromDirection(offset);
            }
            ++NumCasts;
            NextExpected = WorldState.FutureTime(2.2f);
        }
    }

    // 0,1,2,3 - offset aoes, 4 - center aoe
    public int NextBlasterIndex => NumCasts switch
    {
        0 or 1 => 0,
        2 or 3 => 1,
        4 or 5 => 2,
        6 or 7 => 3,
        8 => 4,
        9 or 10 => 5,
        11 or 12 => 6,
        13 or 14 => 7,
        15 or 16 => 8,
        17 => 9,
        _ => 10
    };

    public IEnumerable<WPos> BlasterCenters(int index)
    {
        switch (index)
        {
            case 0:
            case 1:
            case 2:
            case 3:
                {
                    var dir = (BlasterStartingDirection - index * 45.Degrees()).ToDirection();
                    yield return Module.Center + _blasterOffset * dir;
                    yield return Module.Center - _blasterOffset * dir;
                }
                break;
            case 5:
            case 6:
            case 7:
            case 8:
                {
                    var dir = (BlasterStartingDirection - (index - 1) * 45.Degrees()).ToDirection();
                    yield return Module.Center + _blasterOffset * dir;
                    yield return Module.Center - _blasterOffset * dir;
                }
                break;
            case 4:
            case 9:
                yield return Module.Center;
                break;
        }
    }

    public IEnumerable<WPos> ImminentBlasterCenters() => NumCasts > 0 ? BlasterCenters(NextBlasterIndex) : [];
    public IEnumerable<WPos> FutureBlasterCenters() => NumCasts > 0 ? BlasterCenters(NextBlasterIndex + 1) : [];

    // TODO: reconsider
    private WPos? SafeSpotHint(int slot)
    {
        //var safespots = NextBlasterIndex switch
        //{
        //    1 or 2 or 3 or 4 => BlasterCenters(module, NextBlasterIndex - 1),
        //    5 => BlasterCenters(module, 3),
        //    6 or 7 or 8 => BlasterCenters(module, NextBlasterIndex - 1),
        //    _ => Enumerable.Empty<WPos>()
        //};
        if (NextBlasterIndex != 1)
            return null;

        var strategy = Service.Config.Get<TEAConfig>().P2IntermissionHints;
        if (strategy == TEAConfig.P2Intermission.None)
            return null;

        var invert = strategy == TEAConfig.P2Intermission.FirstForOddPairs && (Module.FindComponent<LimitCut>()?.PlayerOrder[slot] is 3 or 4 or 7 or 8);
        var offset = _blasterOffset * BlasterStartingDirection.ToDirection();
        return Module.Center + (invert ? -offset : offset);
    }
}

class P2IntermissionAI(BossModule module) : BossComponent(module)
{
    readonly P2IntermissionLimitCut LimitCut = module.FindComponent<P2IntermissionLimitCut>()!;
    readonly P2IntermissionHawkBlaster Blaster = module.FindComponent<P2IntermissionHawkBlaster>()!;

    // "mario kart" strat where the whole party picks one side
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var rotationStart = Blaster.BlasterStartingDirection;
        var order = LimitCut.PlayerOrder[slot];
        var counter = LimitCut.NumCasts;

        var nextBlasterIndex = Blaster.NextBlasterIndex;
        if (nextBlasterIndex == 4)
            nextBlasterIndex++;

        var nextOuter = Blaster.NumCasts is 0 or > 14
            ? null
            : Blaster.BlasterCenters(nextBlasterIndex).FirstOrNull();

        if (Blaster.NumCasts == 2)
            hints.AddForbiddenZone(ShapeDistance.DonutSector(Arena.Center, 10, 100, rotationStart, 80.Degrees()).Inverted(), Blaster.NextExpected.AddSeconds(2.2f));
        else if (Blaster.NumCasts is >= 2 and < 18)
            hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 10));

        void BaitSwordAt(Angle angle, int predictionLength = 0)
        {
            var baitPos = Arena.Center + angle.ToDirection() * 19;
            hints.AddDestinationForced(baitPos, actor.Position, LimitCut.NextTeleport);
            hints.ForbiddenDirections.Add(((angle + 180.Degrees()).Normalized(), 175.Degrees(), LimitCut.NextTeleport.AddSeconds(predictionLength * 4.6f)));
        }

        void BaitChargeAt(Angle angle, int predictionLength = 0)
        {
            var baitPos = Arena.Center + angle.ToDirection() * 19;
            hints.AddDestinationForced(baitPos, actor.Position, LimitCut.NextHit.AddSeconds(predictionLength * 4.6f).AddSeconds(1));
        }

        var (currentBaitAngle, nextBaitAngle) = LimitCut.NumCasts switch
        {
            < 2 => (rotationStart - 45.Degrees(), rotationStart - 135.Degrees()),
            < 4 => (rotationStart - 135.Degrees(), rotationStart - 180.Degrees()),
            < 6 => (rotationStart - 180.Degrees(), rotationStart - 225.Degrees()),
            _ => (rotationStart - 225.Degrees(), rotationStart - 270.Degrees())
        };

        if (nextOuter != null)
            hints.GoalZones.AddSimple(ShapeDistance.Circle(nextOuter.Value, 12).Discretize(), 1);

        if (((TEA)Module).CruiseChaser() is not { } cc)
            return;

        var ortho = (cc.Position - Arena.Center).Normalized().OrthoL() * 3;

        var orderRelative = order - counter;
        switch (LimitCut.NextState)
        {
            case Ultimate.TEA.LimitCut.State.Teleport:
                if (orderRelative == 1)
                    BaitSwordAt(currentBaitAngle - 10.Degrees());
                if (orderRelative == 2)
                    BaitChargeAt(currentBaitAngle);
                break;
            case Ultimate.TEA.LimitCut.State.Alpha:
                if (orderRelative == 1)
                    BaitSwordAt(currentBaitAngle - 10.Degrees());
                else if (orderRelative == 2)
                    BaitChargeAt(currentBaitAngle);
                else
                    hints.AddForbiddenZone(ShapeDistance.Rect(cc.Position, ortho.ToAngle(), 100, 0, 5), LimitCut.NextHit);
                break;
            case Ultimate.TEA.LimitCut.State.Blasty:
                switch (orderRelative)
                {
                    case 1:
                        hints.AddDestinationForced(cc.Position + ortho, actor.Position, LimitCut.NextHit);
                        break;
                    case 2:
                        BaitSwordAt(nextBaitAngle - 10.Degrees(), 1);
                        break;
                    case 3:
                        BaitChargeAt(nextBaitAngle, 1);
                        break;
                    default:
                        hints.AddForbiddenZone(ShapeDistance.Rect(cc.Position, ortho.ToAngle(), 100, 0, 5), LimitCut.NextHit);
                        break;
                }
                break;
        }
    }
}
