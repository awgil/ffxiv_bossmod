namespace BossMod.Heavensward.Dungeon.D09SaintMociannesArboretum.D091RoseGarden;

public enum OID : uint
{
    Boss = 0x142F, // R5.775
    RoseBud = 0x1430, // R0.9
    RoseHip = 0x1431, // R1.5
    ResinVoidzone = 0x1E9E38, // R0.5
    Helper2 = 0x14C6,
    Helper1 = 0x14C5
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target

    VineProbe = 5228, // Boss->self, no cast, range 6+R width 7 rect
    EarthyBreathVisual = 5231, // RoseBud->self, 5.0s cast, single-target
    EarthyBreathFirst = 5316, // Helper2->self, 5.0s cast, range 7+R 30-degree cone
    EarthyBreathRest = 5232, // Helper2->self, no cast, range 7+R width 3 rect
    ExtremelyBadBreathVisual = 5224, // Boss->self, 5.0s cast, single-target
    ExtremelyBadBreath = 5333, // Boss->self, 5.0s cast, range 19+R 90-degree cone
    ExtremelyBadBreathFirst = 5230, // Helper1->self, 5.0s cast, range 24+R 90-degree cone
    ExtremelyBadBreathRepeat = 5225, // Helper1->self, no cast, range 20+R 90-degree cone
    Schizocarps = 5226, // Boss->self, no cast, single-target, spwn Rose Hips
    BurrFester = 5229, // Boss->self, no cast, range 40 circle, raidwide
    ExplosiveDehiscence = 5234 // RoseHip->self, no cast, range 40 circle, rose hips if not killed fast enough
}

class VineProbe(BossModule module) : Components.Cleave(module, AID.VineProbe, new AOEShapeRect(11.775f, 3.5f))
{
    private DateTime _from;
    private DateTime _to;
    private int _sinceHips = -1;

    private bool Active => WorldState.CurrentTime >= _from && WorldState.CurrentTime < _to;

    private void Expect(float delay)
    {
        _from = WorldState.FutureTime(delay - 2.5f);
        _to = WorldState.FutureTime(delay + 0.7f);
        NextExpected = WorldState.FutureTime(delay);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.Schizocarps:
                _sinceHips = 0;
                Expect(6.1f);
                break;
            case AID.VineProbe:
                _to = default;
                if (_sinceHips < 0 && NumCasts == 1)
                    Expect(7.1f);
                else if (_sinceHips == 0)
                    Expect(14.2f);
                if (_sinceHips >= 0)
                    ++_sinceHips;
                break;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class ExtremelyBadBreath(BossModule module) : Components.StandardAOEs(module, AID.ExtremelyBadBreath, new AOEShapeCone(24.775f, 45f.Degrees()));

class ExtremelyBadBreathRotation(BossModule module) : Components.GenericRotatingAOE(module)
{
    private int _numBreaths;
    private Angle _start;
    private DateTime _firstTurn;
    private static readonly AOEShapeCone _shape = new(24.775f, 45.Degrees());

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var s in Sequences)
        {
            if (s.Increment == default)
            {
                yield return new(_shape, s.Origin, _start + 45.Degrees(), _firstTurn);
                yield return new(_shape, s.Origin, _start - 45.Degrees(), _firstTurn);
            }
        }
        foreach (var aoe in base.ActiveAOEs(slot, actor))
            yield return aoe;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID != AID.ExtremelyBadBreathFirst)
            return;
        _start = spell.Rotation;
        _firstTurn = Module.CastFinishAt(spell, 3.3f);
        Sequences.Add(new(_shape, caster.Position, spell.Rotation, default, Module.CastFinishAt(spell), 1.1f, _numBreaths++ == 0 ? 15 : 27, 8));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is not (AID.ExtremelyBadBreathFirst or AID.ExtremelyBadBreathRepeat) || Sequences.Count == 0)
            return;
        ref var s = ref Sequences.AsSpan()[0];
        var turned = (spell.Rotation - _start).Normalized();
        if (s.Increment == default && Math.Abs(turned.Deg) > 0.05f)
            s.Increment = (turned.Rad > 0 ? 11.6f : -11.6f).Degrees();
        s.Rotation = spell.Rotation;
        AdvanceSequence(0, WorldState.CurrentTime);
    }

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if (actor == Module.PrimaryActor && modelState == 0)
            Sequences.Clear();
    }
}

class EarthyBreath(BossModule module) : Components.GenericAOEs(module, AID.EarthyBreathRest)
{
    private readonly List<(Actor source, AOEInstance aoe)> _buds = [];
    private static readonly AOEShapeCone _shape = new(7.5f, 15.Degrees());

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _buds.Select(b => b.aoe);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EarthyBreathFirst)
            _buds.Add((caster, new(_shape, caster.Position, spell.Rotation, Module.CastFinishAt(spell))));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action != WatchedAction)
            return;
        ++NumCasts;
        var index = _buds.FindIndex(b => b.source == caster);
        if (index >= 0)
            _buds[index] = (caster, new(_shape, caster.Position, spell.Rotation, WorldState.FutureTime(0.6f)));
    }

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if (actor == Module.PrimaryActor && modelState == 0)
            _buds.Clear();
    }

    public override void OnActorDestroyed(Actor actor) => _buds.RemoveAll(b => b.source == actor);
}

class ResinVoidzone(BossModule module) : Components.Voidzone(module, 5, OID.ResinVoidzone, a => a.EventState == 7);
class RoseHip(BossModule module) : Components.Adds(module, (uint)OID.RoseHip, 1);

class BurrFester(BossModule module) : Components.RaidwideInstant(module, AID.BurrFester, 12.2f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.Schizocarps)
            Activation = WorldState.FutureTime(Delay);
    }
}

class D091RoseGardenStates : StateMachineBuilder
{
    public D091RoseGardenStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BurrFester>()
            .ActivateOnEnter<VineProbe>()
            .ActivateOnEnter<ExtremelyBadBreathRotation>()
            .ActivateOnEnter<EarthyBreath>()
            .ActivateOnEnter<ExtremelyBadBreath>()
            .ActivateOnEnter<ResinVoidzone>()
            .ActivateOnEnter<RoseHip>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 41, NameID = 4653)]
public class D091RoseGarden(ModuleInit init) : BossModule(init, new(0, -82.15f), new ArenaBoundsCircle(19.5f));
