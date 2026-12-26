namespace BossMod.Heavensward.Raid.A8NOnslaughter;

class DoubleRocketPunch(BossModule module) : Components.CastSharedTankbuster(module, AID.DoubleRocketPunch, 3f);
class MegaBeamBJ(BossModule module) : Components.StandardAOEs(module, AID.MegaBeamBJ, new AOEShapeRect(75.4f, 3f));
class LongNeedlePuddle(BossModule module) : Components.StandardAOEs(module, AID.LongNeedlePuddle, 6f);
class LongNeedleStack(BossModule module) : Components.StackWithIcon(module, (uint)IconID.LongNeedle, AID.LongNeedleStack, 6f, 5.8f, 2, 8);

class SuperJump(BossModule module) : Components.BaitAwayCast(module, AID.SuperJump, new AOEShapeCircle(10f), true)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var b in ActiveBaits)
            if (b.Target != actor)
                hints.AddForbiddenZone(ShapeDistance.Circle(b.Target.Position, 12f), b.Activation);
    }
}

class Flarethrower(BossModule module) : TimedTankBait(module, AID.Flarethrower, new AOEShapeCone(36.4f, 45f.Degrees()), false)
{
    private int _punches;

    protected override Actor? Source => Module.Enemies(OID.BruteJustice).FirstOrDefault();

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.DoubleRocketPunch:
                Expect(++_punches % 2 == 1 ? 5.3f : 7.1f);
                break;
            case AID.SuperJump:
                Expect(6.2f);
                break;
            case AID.JKick:
                _punches = 0;
                break;
        }
    }
}

class ApocalypticRay(BossModule module) : Components.GenericAOEs(module, AID.ApocalypticRay)
{
    private static readonly AOEShapeCone _shape = new(30.4f, 45f.Degrees());
    private AOEInstance? _aoe;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_aoe);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.ApocalypticRayVisual)
        {
            NumCasts = 0;
            _aoe = new(_shape, caster.Position, spell.Rotation, Module.CastFinishAt(spell, 0.6f));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction && ++NumCasts >= 5)
            _aoe = null;
    }
}

class ShortNeedle(BossModule module) : Components.CastCounter(module, AID.ShortNeedle)
{
    private int _commands;
    private readonly List<DateTime> _hits = [];

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.MissileCommand:
                if (++_commands == 2)
                {
                    _hits.Clear();
                    _hits.AddRange([WorldState.FutureTime(2.05f), WorldState.FutureTime(5.05f), WorldState.FutureTime(8.05f)]);
                }
                break;
            case AID.ShortNeedle:
                ++NumCasts;
                if (_hits.Count > 0)
                    _hits.RemoveAt(0);
                break;
            case AID.JKick:
                _commands = 0;
                break;
        }
    }

    public override void Update() => _hits.RemoveAll(t => t < WorldState.FutureTime(-1.5f));

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_hits.Count > 0)
            hints.Add($"Raidwide x{_hits.Count} (Short Needle)");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_hits.Count > 0)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), _hits[0]);
    }
}

class JKick(BossModule module) : Components.RaidwideInstant(module, AID.JKick, 5.3f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action.ID == (uint)AID.MegaBeamBJ)
            Activation = WorldState.FutureTime(Delay);
    }
}

class HundredMegatonzeShock(BossModule module) : Components.SimpleGenericAOE(module, AID.HundredMegatonzeShock, new AOEShapeCircle(18f))
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Drop)
            Predict(caster.Position, default, Module.CastFinishAt(spell, 1.1f));
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Predicted != null)
            hints.Add("Onslaughter lands in the middle: run to a wall");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (Predicted is { } aoe)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), aoe.Activation);
    }
}

class Transform : Components.RaidwideInstant
{
    public Transform(BossModule module) : base(module, AID.Transform, 10f, "Raidwide + knockback (Transform)")
    {
        Activation = WorldState.FutureTime(Delay);
    }
}
