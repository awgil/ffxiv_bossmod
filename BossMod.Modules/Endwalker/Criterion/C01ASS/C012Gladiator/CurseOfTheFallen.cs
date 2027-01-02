namespace BossMod.Endwalker.Criterion.C01ASS.C012Gladiator;

class CurseOfTheFallen(BossModule module) : Components.UniformStackSpread(module, 5, 6, 3, 3, true)
{
    private readonly List<Actor> _fallen = [];
    private Actor? _thunderous;
    private BitMask _lingering;
    private DateTime _spreadResolve;
    private DateTime _stackResolve;
    private bool _dirty;

    public override void Update()
    {
        if (_dirty)
        {
            _dirty = false;

            Spreads.Clear();
            Stacks.Clear();

            if (_fallen.Count > 0 && (_thunderous == null || _spreadResolve < _stackResolve))
            {
                AddSpreads(_fallen, _spreadResolve);
            }
            else if (_thunderous != null && (_fallen.Count == 0 || _stackResolve < _spreadResolve))
            {
                AddStack(_thunderous, _stackResolve, _lingering);
            }
        }
        base.Update();
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.EchoOfTheFallen:
                _fallen.Add(actor);
                _spreadResolve = status.ExpireAt;
                _dirty = true;
                break;
            case SID.ThunderousEcho:
                _thunderous = actor;
                _stackResolve = status.ExpireAt;
                _dirty = true;
                break;
            case SID.LingeringEchoes:
                _lingering.Set(Raid.FindSlot(actor.InstanceID));
                _dirty = true;
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.NEchoOfTheFallen:
            case AID.SEchoOfTheFallen:
                _fallen.RemoveAll(a => a.InstanceID == spell.MainTargetID);
                _dirty = true;
                break;
            case AID.NThunderousEcho:
            case AID.SThunderousEcho:
                _thunderous = null;
                _dirty = true;
                break;
            case AID.NLingeringEcho:
            case AID.SLingeringEcho:
                _lingering.Reset();
                _dirty = true;
                break;
        }
    }
}

class LingeringEcho(BossModule module) : Components.GenericAOEs(module)
{
    private Actor? _target;
    private DateTime _expire;
    private WPos _origin;
    private int _hitsLeft;

    private static readonly AOEShapeCircle _shape = new(5);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_hitsLeft > 0)
            yield return new(_shape, _origin, default, _expire);
        else if (_target != null && _target != actor && _expire < WorldState.FutureTime(5))
            yield return new(_shape, _target.Position, default, _expire);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (_target == actor)
            hints.Add("Bait puddle, then move!", false);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_target == pc)
            Arena.AddCircle(pc.Position, _shape.Radius, ArenaColor.Danger);
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if ((SID)status.ID == SID.LingeringEchoes)
        {
            _target = actor;
            _expire = status.ExpireAt;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.NLingeringEcho or AID.SLingeringEcho)
        {
            if (NumCasts++ == 0)
            {
                _target = null;
                _origin = caster.Position;
                _hitsLeft = 5;
            }
            --_hitsLeft;
            _expire = WorldState.FutureTime(1.1f);
        }
    }
}

class RingOfMightOut(BossModule module, AID aid, float radius) : Components.StandardAOEs(module, aid, new AOEShapeCircle(radius))
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var c in Casters)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(c.Position, radius + 5), Module.CastFinishAt(c.CastInfo));
    }
}

class RingOfMight1Out(BossModule module, AID aid) : RingOfMightOut(module, aid, 8);
class NRingOfMight1Out(BossModule module) : RingOfMight1Out(module, AID.NRingOfMight1Out);
class SRingOfMight1Out(BossModule module) : RingOfMight1Out(module, AID.SRingOfMight1Out);

class RingOfMight2Out(BossModule module, AID aid) : RingOfMightOut(module, aid, 13);
class NRingOfMight2Out(BossModule module) : RingOfMight2Out(module, AID.NRingOfMight2Out);
class SRingOfMight2Out(BossModule module) : RingOfMight2Out(module, AID.SRingOfMight2Out);

class RingOfMight3Out(BossModule module, AID aid) : RingOfMightOut(module, aid, 18);
class NRingOfMight3Out(BossModule module) : RingOfMight3Out(module, AID.NRingOfMight3Out);
class SRingOfMight3Out(BossModule module) : RingOfMight3Out(module, AID.SRingOfMight3Out);

class RingOfMight1In(BossModule module, AID aid) : Components.StandardAOEs(module, aid, new AOEShapeDonut(8, 30));
class NRingOfMight1In(BossModule module) : RingOfMight1In(module, AID.NRingOfMight1In);
class SRingOfMight1In(BossModule module) : RingOfMight1In(module, AID.SRingOfMight1In);

class RingOfMight2In(BossModule module, AID aid) : Components.StandardAOEs(module, aid, new AOEShapeDonut(13, 30));
class NRingOfMight2In(BossModule module) : RingOfMight2In(module, AID.NRingOfMight2In);
class SRingOfMight2In(BossModule module) : RingOfMight2In(module, AID.SRingOfMight2In);

class RingOfMight3In(BossModule module, AID aid) : Components.StandardAOEs(module, aid, new AOEShapeDonut(18, 30));
class NRingOfMight3In(BossModule module) : RingOfMight3In(module, AID.NRingOfMight3In);
class SRingOfMight3In(BossModule module) : RingOfMight3In(module, AID.SRingOfMight3In);
