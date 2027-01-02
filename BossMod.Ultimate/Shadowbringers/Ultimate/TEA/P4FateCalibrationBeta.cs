namespace BossMod.Shadowbringers.Ultimate.TEA;

// TODO: consider drawing tethers & shared sentence?..
class P4FateCalibrationBetaDebuffs(BossModule module) : P4ForcedMarchDebuffs(module)
{
    private enum Color { Unknown, Light, Dark }

    private readonly P4FateProjection? _proj = module.FindComponent<P4FateProjection>();
    private readonly Color[] _colors = new Color[PartyState.MaxPartySize];
    private readonly int[] _farTethers = [-1, -1];
    private readonly int[] _nearTethers = [-1, -1];
    private int _sharedSentence = -1;

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.FateCalibrationBeta:
                var fcbSlot = _proj?.ProjectionOwner(actor.InstanceID) ?? -1;
                if (fcbSlot >= 0)
                {
                    _colors[fcbSlot] = status.Extra switch
                    {
                        0x84 => Color.Light,
                        0x85 => Color.Dark,
                        _ => Color.Unknown
                    };
                }
                break;
            case SID.ContactProhibitionOrdained:
            case SID.ContactRegulationOrdained:
            case SID.EscapeProhibitionOrdained:
            case SID.EscapeDetectionOrdained:
                Done = true;
                break;
        }
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        switch ((TetherID)tether.ID)
        {
            case TetherID.RestrainingOrder:
                if (source.OID == 0)
                {
                    _farTethers[0] = Raid.FindSlot(source.InstanceID);
                    _farTethers[1] = Raid.FindSlot(tether.Target);
                }
                else
                {
                    _farTethers[0] = _proj?.ProjectionOwner(source.InstanceID) ?? -1;
                    _farTethers[1] = _proj?.ProjectionOwner(tether.Target) ?? -1;
                }
                break;
            case TetherID.HouseArrest:
                if (source.OID == 0)
                {
                    _nearTethers[0] = Raid.FindSlot(source.InstanceID);
                    _nearTethers[1] = Raid.FindSlot(tether.Target);
                }
                else
                {
                    _nearTethers[0] = _proj?.ProjectionOwner(source.InstanceID) ?? -1;
                    _nearTethers[1] = _proj?.ProjectionOwner(tether.Target) ?? -1;
                }
                break;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);

        hints.Add($"Debuff: {Debuffs[slot]}", false);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FateCalibrationAlphaSharedSentence:
                _sharedSentence = _proj?.ProjectionOwner(spell.MainTargetID) ?? -1;
                // note: at this point, we can distinguish light beacon vs light untethered (shared sentence hits untethered), but not darks
                InitColor(Color.Light, GuessLightBeacon());
                break;
            case AID.FateCalibrationBetaKillBeaconSpread:
            case AID.FateCalibrationBetaKillBeaconStack:
                // these are always cast at two beacons
                var slot = _proj?.ProjectionOwner(spell.MainTargetID) ?? -1;
                if (slot >= 0)
                    InitColor(_colors[slot], slot);
                break;
            case AID.PlaintOfSurety:
                Array.Fill(_nearTethers, -1);
                Array.Fill(_farTethers, -1);
                break;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);

        (int, int, bool)[] pairs = [(_nearTethers[0], _nearTethers[1], true), (_nearTethers[1], _nearTethers[0], true), (_farTethers[0], _farTethers[1], false), (_farTethers[1], _farTethers[0], false)];

        if (pairs.FirstOrNull(p => p.Item1 == pcSlot) is { } pair && Raid[pair.Item2] is { } buddy)
        {
            var distance = (pc.Position - buddy.Position).Length();
            var isOk = pair.Item3 ? (distance < 5) : (distance > 30);
            Arena.AddLineWithShadow(pc.Position, buddy.Position, isOk ? ArenaColor.Safe : ArenaColor.Danger);
        }
    }

    protected override WDir SafeSpotDirection(int slot) => Debuffs[slot] switch
    {
        Debuff.LightBeacon => new(-8, -16), // between N and NW
        Debuff.LightFollow => new(12.65f, -1.1f), // slightly N from E
        Debuff.DarkBeacon => new(13.75f, 0), // E
        _ => new(12.65f, _nearTethers.Contains(slot) ? -1.1f : _farTethers.Contains(slot) ? +1.1f : 0), // around E, depending on tether
    };

    private int GuessLightBeacon()
    {
        for (var i = 0; i < PartyState.MaxPartySize; ++i)
            if (_colors[i] == Color.Light && i != _sharedSentence && !_farTethers.Contains(i) && !_nearTethers.Contains(i))
                return i;
        return -1;
    }

    private void InitColor(Color color, int beacon)
    {
        for (var i = 0; i < PartyState.MaxPartySize; ++i)
        {
            if (_colors[i] != color)
                continue;

            if (i == beacon)
            {
                Debuffs[i] = color == Color.Light ? Debuff.LightBeacon : Debuff.DarkBeacon;
                if (color == Color.Light)
                    LightBeacon = Raid[i];
                else
                    DarkBeacon = Raid[i];
            }
            else
            {
                Debuffs[i] = color == Color.Light ? Debuff.LightFollow : Debuff.DarkFollow;
            }
        }
    }

    private bool _jumpersAssigned;

    public override void Update()
    {
        base.Update();

        if (_jumpersAssigned)
            return;

        if (Module.FindComponent<P4FateCalibrationBetaJJump>() is not { } jj)
            return;

        if (Debuffs.Contains(Debuff.None) || _farTethers.Contains(-1) || _nearTethers.Contains(-1))
            return;

        var jumpBaiters = Raid.WithSlot(true).Where(p =>
        {
            var (slot, player) = p;

            // E baiter
            if (Debuffs[slot] == Debuff.DarkBeacon)
                return true;

            // one dark gets near tether (needs to stack)
            // one dark gets far tether (S bait)
            // one dark gets nothing (W bait)
            if (Debuffs[slot] == Debuff.DarkFollow)
                return !_nearTethers.Contains(slot);

            return false;
        }).Mask();

        jj.Baiters |= jumpBaiters;

        _jumpersAssigned = true;
    }
}

class P4FateCalibrationBetaJJump(BossModule module) : Components.GenericBaitAway(module, centerAtTarget: true)
{
    private bool _enabled;
    private readonly List<Actor> _jumpers = [];

    private static readonly AOEShapeCircle _shape = new(10);

    public BitMask Baiters;

    public void Show() => _enabled = true;

    public override void Update()
    {
        CurrentBaits.Clear();
        if (!_enabled)
            return;

        foreach (var source in _jumpers)
        {
            var target = Raid.WithoutSlot().Farthest(source.Position);
            if (target != null)
                CurrentBaits.Add(new(source, target, _shape));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FateCalibrationBetaJump:
                _jumpers.Add(caster);
                break;
            case AID.FateCalibrationBetaJJump:
                ++NumCasts;
                _jumpers.Remove(caster);
                break;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (CurrentBaits.Count > 0)
            hints.AddForbiddenZone(ShapeDistance.Cross(Arena.Center, 45.Degrees(), 100, 12));
    }
}

class P4FateCalibrationBetaSharedSentence(BossModule module) : Components.UniformStackSpread(module, 4, 0, 3)
{
    private readonly P4FateProjection? _proj = module.FindComponent<P4FateProjection>();
    int _target;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FateCalibrationAlphaSharedSentence:
                _target = _proj?.ProjectionOwner(spell.MainTargetID) ?? -1;
                break;
            case AID.PlaintOfSolidarity:
                Stacks.Clear();
                break;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints) { }

    // TODO: using status gain since we don't have an op that detects the application of forcedmove yet
    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if ((SID)status.ID == SID.HouseArrest && Stacks.Count == 0 && Raid[_target] is { } target)
            AddStack(target, WorldState.FutureTime(7.1f), Module.FindComponent<P4FateCalibrationBetaJJump>()?.Baiters ?? default);
    }
}

class P4FateCalibrationBetaOpticalSight(BossModule module) : Components.StrictUniformStackSpread(module, 6, 6, 4)
{
    private enum Mechanic { Unknown, Stack, Spread }

    public bool Done { get; private set; }
    private Mechanic _mechanic;
    private readonly List<Actor> _stackTargets = [];

    public override (WPos, float)? GetSpreadDestination(int order, Actor target)
    {
        if (AssignmentForActor(target) == PartyRolesConfig.Assignment.H1)
            return (Module.Center, 0);

        return ((45 * order).Degrees().ToDirection() * 10 + Module.Center, 0);
    }

    public void Show()
    {
        switch (_mechanic)
        {
            case Mechanic.Stack:
                AddStacks(_stackTargets.OrderBy(s => s.InstanceID), WorldState.FutureTime(6.1f));
                break;
            case Mechanic.Spread:
                AddSpreads(Raid.WithoutSlot(true).OrderBy(s => s.InstanceID), WorldState.FutureTime(6.1f));
                break;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_mechanic != Mechanic.Unknown)
            hints.Add($"{_mechanic} after jumps");
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FateCalibrationBetaKillBeaconSpread:
                _mechanic = Mechanic.Spread;
                break;
            case AID.FateCalibrationBetaKillBeaconStack:
                _mechanic = Mechanic.Stack;
                var target = Raid[Module.FindComponent<P4FateProjection>()?.ProjectionOwner(spell.MainTargetID) ?? -1];
                if (target != null)
                    _stackTargets.Add(target);
                break;
            case AID.IndividualReprobation:
                Spreads.RemoveAll(s => s.Target.InstanceID == spell.MainTargetID);
                Done = true;
                break;
            case AID.CollectiveReprobation:
                Stacks.RemoveAll(s => s.Target.InstanceID == spell.MainTargetID);
                Done = true;
                break;
        }
    }
}

class P4FateCalibrationBetaRadiantSacrament(BossModule module) : Components.GenericAOEs(module)
{
    private Actor? _caster;
    private bool _enabled;

    private static readonly AOEShapeDonut _shape = new(8, 60);

    public void Show() => _enabled = true;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_enabled && _caster != null)
            yield return new(_shape, _caster.Position);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FateCalibrationBetaDonut:
                _caster = caster;
                break;
            case AID.FateCalibrationBetaRadiantSacrament:
                ++NumCasts;
                _caster = null;
                break;
        }
    }
}
