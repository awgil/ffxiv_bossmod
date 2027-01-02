namespace BossMod.Shadowbringers.Ultimate.TEA;

// chaser plays action timeline 1E43 and appears behind target ~1.05s before casting Alpha Sword
class LimitCut(BossModule module, float alphaDelay, bool forbidDirection) : Components.GenericBaitAway(module)
{
    public enum State { Teleport, Alpha, Blasty }

    public int[] PlayerOrder = new int[PartyState.MaxPartySize];
    private readonly float _alphaDelay = alphaDelay;
    public State NextState { get; private set; }
    private Actor? _chaser;
    private WPos _prevPos;
    public DateTime NextTeleport { get; private set; }
    public DateTime NextHit { get; private set; }

    private static readonly AOEShapeCone _shapeAlpha = new(30, 45.Degrees());
    private static readonly AOEShapeRect _shapeBlasty = new(55, 5);

    public override void Update()
    {
        if (NextState == State.Teleport && _chaser != null && _chaser.Position != _prevPos)
        {
            NextState = State.Alpha;
            _prevPos = _chaser.Position;
            SetNextBaiter(NumCasts + 1, _shapeAlpha);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (PlayerOrder[slot] > 0)
            hints.Add($"Order: {PlayerOrder[slot]}", false);
        base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (PlayerOrder[slot] > NumCasts)
        {
            var hitIn = Math.Max(0, (float)(NextHit - WorldState.CurrentTime).TotalSeconds);
            var hitIndex = NumCasts + 1;
            while (PlayerOrder[slot] > hitIndex)
            {
                hitIn += (hitIndex & 1) != 0 ? 1.5f : 3.2f;
                ++hitIndex;
            }
            if (hitIn < 5)
            {
                var action = actor.Class.GetClassCategory() is ClassCategory.Healer or ClassCategory.Caster ? ActionID.MakeSpell(ClassShared.AID.Surecast) : ActionID.MakeSpell(ClassShared.AID.ArmsLength);
                hints.ActionsToExecute.Push(action, actor, ActionQueue.Priority.High, hitIn);
            }

            if (PlayerOrder[slot] == NumCasts + 1 && NextState == State.Teleport && forbidDirection)
                hints.ForbiddenDirections.Add(((Module.Center - actor.Position).ToAngle(), 170.Degrees(), NextHit.AddSeconds(-1.1f)));
        }

        foreach (var b in ActiveBaitsNotOn(actor))
            hints.AddForbiddenZone(b.Shape, BaitOrigin(b), b.Rotation, b.Activation);
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if ((OID)actor.OID == OID.CruiseChaser && id == 0x1E43)
            NextTeleport = WorldState.FutureTime(4.6f);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID is >= 79 and <= 86)
        {
            if (Raid.TryFindSlot(actor, out var slot))
                PlayerOrder[slot] = (int)iconID - 78;

            if (_chaser == null)
            {
                // initialize baits on first icon; note that icons appear over ~300ms
                _chaser = ((TEA)Module).CruiseChaser();
                _prevPos = _chaser?.Position ?? default;
                NextTeleport = WorldState.FutureTime(8);
                NextHit = WorldState.FutureTime(9.5f);
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.AlphaSwordP2:
                ++NumCasts;
                NextState = State.Blasty;
                SetNextBaiter(NumCasts + 1, _shapeBlasty);
                NextHit = WorldState.FutureTime(1.5f);
                break;
            case AID.SuperBlasstyChargeP2:
            case AID.SuperBlasstyChargeP3:
                ++NumCasts;
                NextState = State.Teleport;
                CurrentBaits.Clear();
                NextHit = WorldState.FutureTime(_alphaDelay);
                break;

        }
    }

    private void SetNextBaiter(int order, AOEShape shape)
    {
        CurrentBaits.Clear();
        var target = Raid[Array.IndexOf(PlayerOrder, order)];
        if (_chaser != null && target != null)
            CurrentBaits.Add(new(_chaser, target, shape));
    }
}
