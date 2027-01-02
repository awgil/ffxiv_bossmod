namespace BossMod.Endwalker.Criterion.C01ASS.C013Shadowcaster;

class FiresteelStrike : Components.UniformStackSpread
{
    public int NumJumps { get; private set; }
    public int NumCleaves { get; private set; }
    private readonly List<Actor> _jumpTargets = [];
    private readonly List<Actor> _interceptors = [];
    private DateTime _nextCleave;

    private static readonly AOEShapeRect _cleaveShape = new(65, 4);

    public FiresteelStrike(BossModule module) : base(module, 0, 10, alwaysShowSpreads: true)
    {
        AddSpreads(Raid.WithoutSlot(true), WorldState.FutureTime(11.4f));
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (NumJumps < 2)
        {
            base.AddHints(slot, actor, hints);
        }
        else if (NumCleaves < _jumpTargets.Count)
        {
            if (_jumpTargets[NumCleaves] == actor)
                hints.Add("Hide behind someone!", !TargetIntercepted());
            else if (_interceptors.Contains(actor))
                hints.Add("Intercept next cleave!", !TargetIntercepted());
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (NumJumps < 2 || NumCleaves >= _jumpTargets.Count)
            return;

        var origin = Module.PrimaryActor.Position;
        var target = _jumpTargets[NumCleaves];
        var toTarget = target.Position - origin;
        var dir = Angle.FromDirection(toTarget);
        if (actor == target)
            hints.AddForbiddenZone(ShapeDistance.Circle(origin, 8), _nextCleave);
        else if (actor == NextInterceptor(target))
            hints.AddForbiddenZone(ShapeDistance.InvertedRect(origin, dir, Math.Max(toTarget.Length() - 2, 1), 0, _cleaveShape.HalfWidth - 1), _nextCleave);
        else
            hints.AddForbiddenZone(ShapeDistance.Rect(origin, dir, _cleaveShape.LengthFront, 0, _cleaveShape.HalfWidth + 1), _nextCleave);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
    {
        if (NumJumps < 2)
            return base.CalcPriority(pcSlot, pc, playerSlot, player, ref customColor);
        else if (NumCleaves < _jumpTargets.Count)
            return player == _jumpTargets[NumCleaves] ? PlayerPriority.Danger : PlayerPriority.Normal;
        else
            return PlayerPriority.Irrelevant;
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (NumJumps >= 2 && NumCleaves < _jumpTargets.Count)
        {
            var target = _jumpTargets[NumCleaves];
            _cleaveShape.Draw(Arena, Module.PrimaryActor.Position, Angle.FromDirection(target.Position - Module.PrimaryActor.Position), target == pc || _interceptors.Contains(pc) ? ArenaColor.SafeFromAOE : ArenaColor.AOE);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.FiresteelStrike:
                SetSpreadActivation(Module.CastFinishAt(spell, 0.3f));
                break;
            case AID.BlessedBeacon:
                _nextCleave = Module.CastFinishAt(spell, 0.5f);
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.NFiresteelStrikeAOE1:
            case AID.NFiresteelStrikeAOE2:
            case AID.SFiresteelStrikeAOE1:
            case AID.SFiresteelStrikeAOE2:
                if ((spell.Targets.Count > 0 ? WorldState.Actors.Find(spell.Targets[0].ID) : null) is var target && target != null)
                {
                    _jumpTargets.Add(target);
                    Spreads.RemoveAll(s => s.Target == target);
                }
                SetSpreadActivation(WorldState.FutureTime(1.5f));
                if (++NumJumps == 2)
                {
                    _nextCleave = WorldState.FutureTime(8.4f);
                    // players that were not jumped on are now interceptors
                    _interceptors.AddRange(Spreads.Select(s => s.Target));
                    Spreads.Clear();
                }
                break;
            case AID.NBlessedBeaconAOE1:
            case AID.NBlessedBeaconAOE2:
            case AID.SBlessedBeaconAOE1:
            case AID.SBlessedBeaconAOE2:
                if (spell.Targets.Count > 0)
                {
                    _interceptors.RemoveAll(a => a.InstanceID == spell.Targets[0].ID);
                }
                ++NumCleaves;
                _nextCleave = WorldState.FutureTime(2.2f);
                break;
        }
    }

    private void SetSpreadActivation(DateTime activation)
    {
        foreach (ref var s in Spreads.AsSpan())
            s.Activation = activation;
    }

    private Actor? NextInterceptor(Actor target)
    {
        var alive = _interceptors.Where(a => !a.IsDead).ToList();
        if (NumCleaves > 0 || alive.Count < 2)
            return alive.FirstOrDefault();

        float cost(Actor interceptor, Actor cleaved) => (interceptor.Position - WPos.Lerp(Module.PrimaryActor.Position, cleaved.Position, 0.5f)).Length();
        return cost(alive[0], target) + cost(alive[1], _jumpTargets[1]) <= cost(alive[1], target) + cost(alive[0], _jumpTargets[1]) ? alive[0] : alive[1];
    }

    private bool TargetIntercepted()
    {
        var target = NumCleaves < _jumpTargets.Count ? _jumpTargets[NumCleaves] : null;
        if (target == null)
            return true;

        var toTarget = target.Position - Module.PrimaryActor.Position;
        var angle = Angle.FromDirection(toTarget);
        var distSq = toTarget.LengthSq();
        return _interceptors.InShape(_cleaveShape, Module.PrimaryActor.Position, angle).Any(a => (a.Position - Module.PrimaryActor.Position).LengthSq() < distSq);
    }
}
