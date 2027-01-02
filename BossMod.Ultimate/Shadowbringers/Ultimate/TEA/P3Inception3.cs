namespace BossMod.Shadowbringers.Ultimate.TEA;

// note: boss moves to position around the component activation time
class P3Inception3Sacrament(BossModule module) : Components.GenericAOEs(module, AID.SacramentInception)
{
    public bool Active => _source != null;

    private readonly Actor? _source = ((TEA)module).AlexPrime();
    private readonly DateTime _activation = module.WorldState.FutureTime(4.1f);
    private static readonly AOEShapeCross _shape = new(100, 8);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_source != null)
            yield return new(_shape, _source.Position, _source.Rotation, _activation);
    }
}

class P3Inception3Debuffs(BossModule module) : Components.GenericStackSpread(module)
{
    private Actor? _sharedSentence;
    private BitMask _avoid;
    private BitMask _tethered;
    private bool _inited; // we init stuff on first update, since component is activated when statuses are already applied

    public override void Update()
    {
        if (!_inited)
        {
            _inited = true;
            if (_sharedSentence != null)
                Stacks.Add(new(_sharedSentence, 4, 3, int.MaxValue, WorldState.FutureTime(4), _avoid));
        }
        base.Update();
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_tethered[slot] && FindPartner(slot) is var partner && partner != null && (partner.Position - actor.Position).LengthSq() < 30 * 30)
            hints.Add("Stay farther from partner!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);

        if (_tethered[pcSlot] && FindPartner(pcSlot) is var partner && partner != null)
            Arena.AddLine(pc.Position, partner.Position, (partner.Position - pc.Position).LengthSq() < 30 * 30 ? ArenaColor.Danger : ArenaColor.Safe);
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.AggravatedAssault:
                _avoid.Set(Raid.FindSlot(actor.InstanceID));
                break;
            case SID.SharedSentence:
                _sharedSentence = actor;
                break;
            case SID.RestrainingOrder:
                _tethered.Set(Raid.FindSlot(actor.InstanceID));
                break;
        }
    }

    private Actor? FindPartner(int slot)
    {
        var remaining = _tethered;
        remaining.Clear(slot);
        return remaining.Any() ? Raid[remaining.LowestSetBit()] : null;
    }
}

class P3Inception3EarlyHints(BossModule module) : BossComponent(module)
{
    private WPos[]? _safespots;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_safespots != null)
            Arena.AddCircle(_safespots[pcSlot], 1, ArenaColor.Safe);
    }

    public override void AddMovementHints(int slot, Actor actor, MovementHints movementHints)
    {
        if (_safespots != null)
            movementHints.Add((actor.Position, _safespots[slot], ArenaColor.Safe));
    }

    public override void Update()
    {
        if (_safespots != null)
            return;

        var h = Module.Enemies(OID.TrueHeart).FirstOrDefault();
        if (h != null && h.LastFrameMovement != default)
        {
            var dir = h.LastFrameMovement.Normalized();
            var edgeDist = Intersect.RayCircle(h.Position, dir, Arena.Center, 21.5f);
            if (edgeDist is > 0 and < float.MaxValue)
            {
                Init(h.Position + dir * edgeDist);
            }
        }
    }

    private void Init(WPos heartPosition)
    {
        _safespots = new WPos[8];

        var relNorth = (heartPosition - Arena.Center).ToAngle();

        foreach (var (slot, actor) in Raid.WithSlot())
        {
            var safeSide = actor.Role is Role.Tank || actor.FindStatus(SID.SharedSentence) != null ? 90.Degrees() : -90.Degrees();
            _safespots[slot] = Arena.Center + (relNorth + safeSide).ToDirection() * 18;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_safespots != null && _safespots[slot] != default)
            hints.AddDestinationForced(_safespots[slot], actor.Position, DateTime.MaxValue);
    }
}
