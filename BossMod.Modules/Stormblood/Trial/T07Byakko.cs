namespace BossMod.Stormblood.Trial.T07Byakko;

public enum OID : uint
{
    Boss = 0x20F7, // R4.300, x1
    AratamaPuddle = 0x1E8EA9, // R0.500, x0 (spawn during fight), EventObj type
    LandingMarker = 0x1EA87E, // R0.500, x0 (spawn during fight), EventObj type
    AratamaForce = 0x20F9, // R0.700, x0 (spawn during fight)
    Hakutei = 0x20F8, // R4.750, x1
    HakuteiGuard = 0x2162, // R4.750, x0 (spawn during fight)
    ArenaFeatures = 0x1EA1A1, // R2.000, x1, EventObj type
    Helper = 0x18D6 // R0.500, x29, mixed types
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    MobAutoAttack = 870, // Hakutei->player, no cast, single-target

    DanceOfTheIncomplete = 9681, // Boss->self, no cast, single-target

    AnswerOnHigh = 10212, // Boss->self, no cast, single-target

    AratamaPuddle = 10793, // Helper->location, 2.5s cast, range 4 circle
    IntermissionOrbAratama = 10818, // Helper->location, no cast, range 2 circle
    AratamaForce = 10824, // AratamaForce->self, no cast, range 2 circle

    BombogenesisVisual = 10215, // Boss->self, no cast, single-target
    Bombogenesis = 10811, // Helper->self, no cast, range 6 circle

    Clutch = 10209, // Boss->player, no cast, single-target

    DistantClap = 10800, // Boss->self, 5.0s cast, range 4-25 donut
    FellSwoop = 10829, // Helper->self, no cast, range 100 circle

    FireAndLightning1 = 10796, // Boss->self, 4.0s cast, range 50+R width 20 rect
    FireAndLightning2 = 10801, // Hakutei->self, 4.0s cast, range 50+R width 20 rect

    HeavenlyStrike = 10797, // Boss->player, 4.0s cast, range 3 circle

    HighestStakesVisual = 10210, // Boss->location, 5.0s cast, single-target
    HighestStakes = 10806, // Helper->location, no cast, range 6 circle

    HundredfoldHavocFirst = 10808, // Helper->self, 5.0s cast, range 5 circle
    HundredfoldHavocRest = 10809, // Helper->self, no cast, range 5 circle

    ImperialGuard = 10819, // HakuteiGuard->self, 3.0s cast, range 40+R width 5 rect

    StateOfShock1 = 10070, // Boss->player, no cast, single-target
    StateOfShock2 = 10208, // Boss->player, 4.0s cast, single-target

    SteelClaw = 10802, // Hakutei->self, no cast, range 13+R 60?-degree cone
    StormPulse = 10799, // Boss->self, 4.0s cast, range 100 circle
    StormPulseRepeat = 10830, // Boss->self, no cast, range 100 circle

    SweepTheLeg = 10798, // Boss->self, 4.0s cast, range 24+R 270-degree cone
    IntermissionSweepTheLegVisual = 10821, // Boss->self, no cast, single-target
    IntermissionSweepTheLeg = 10822, // Helper->self, 5.1s cast, range 5-25 donut

    TheRoarOfThunder = 10827, // Hakutei->self, 20.0s cast, range 100 circle
    TheVoiceOfThunder = 10825, // Hakutei->self, no cast, single-target

    UnknownAbility1 = 10071, // Boss->location, no cast, single-target
    HakuteiAppear = 9679, // Hakutei->self, no cast, single-target
    UnknownAbility3 = 9822, // Hakutei->location, no cast, single-target

    UnknownCast = 10794, // Boss->self, no cast, single-target

    UnknownSpell1 = 10222, // Boss->self, no cast, single-target
    IntermissionOrbSpawn = 10817, // Helper->location, no cast, single-target, orb starts falling

    UnrelentingAnguish = 10221, // Boss->self, 3.0s cast, single-target
    WhiteHerald = 10828, // Hakutei->self, no cast, range 50 circle with falloff
}

public enum SID : uint
{
    Stun1 = 201, // Boss->player, extra=0x0
    Fetters = 1477, // Boss->player, extra=0xC
    UnrelentingAnguish = 1480, // Boss->Helper/Boss, extra=0x0
    VulnerabilityUp = 202, // AratamaForce->player, extra=0x1/0x2
    DownForTheCount = 783, // Hakutei->player, extra=0xEC7
    Falling = 1479, // none->player, extra=0x0
    Stun2 = 1513, // none->player, extra=0x1802
    Paralysis = 482, // Helper->player, extra=0x0
}

public enum IconID : uint
{
    HighestStakes = 62, // Helper
    WhiteHerald = 87, // player
    Bombogenesis = 101 // player
}

class StormPulse(BossModule module) : Components.RaidwideCast(module, AID.StormPulse);
class TheRoarOfThunder(BossModule module) : Components.RaidwideCast(module, AID.TheRoarOfThunder, "Burn the tiger! Raidwide by its remaining hp");
class HeavenlyStrike(BossModule module) : Components.BaitAwayCast(module, AID.HeavenlyStrike, new AOEShapeCircle(3), true);
class SweepTheLeg(BossModule module) : Components.StandardAOEs(module, AID.SweepTheLeg, new AOEShapeCone(28.3f, 135.Degrees()));
class DistantClap(BossModule module) : Components.StandardAOEs(module, AID.DistantClap, new AOEShapeDonut(4, 25));
class FireAndLightningBoss(BossModule module) : Components.StandardAOEs(module, AID.FireAndLightning1, new AOEShapeRect(54.3f, 10));
class FireAndLightningAdd(BossModule module) : Components.StandardAOEs(module, AID.FireAndLightning2, new AOEShapeRect(54.75f, 10));

class SteelClaw(BossModule module) : Components.Cleave(module, AID.SteelClaw, new AOEShapeCone(17.75f, 30.Degrees()), (uint)OID.Hakutei)
{
    private bool Soon => NextExpected != default && WorldState.CurrentTime > NextExpected.AddSeconds(-4) && WorldState.CurrentTime < NextExpected.AddSeconds(1);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Soon)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Soon)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Soon)
            base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.HakuteiAppear:
                NumCasts = 0;
                NextExpected = WorldState.FutureTime(14.1f);
                break;
            case AID.SteelClaw:
                ++NumCasts;
                NextExpected = NumCasts == 1 ? WorldState.FutureTime(6.1f) : default;
                break;
        }
    }
}

class WhiteHerald(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.WhiteHerald, AID.WhiteHerald, 20, 5.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == SpreadAction)
        {
            Spreads.Clear();
            ++NumFinishedSpreads;
        }
    }
}

class Bombogenesis(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Bombogenesis, AID.Bombogenesis, 6, 8.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == SpreadAction)
        {
            Spreads.Clear();
            ++NumFinishedSpreads;
        }
    }
}

class AratamaPuddle(BossModule module) : Components.VoidzoneAtCastTarget(module, 4, AID.AratamaPuddle, OID.AratamaPuddle, 0.9f);
class AratamaForce(BossModule module) : Components.Voidzone(module, 2, OID.AratamaForce, z => z.IsDead, moveHintLength: 3);
class Hakutei(BossModule module) : Components.Adds(module, (uint)OID.Hakutei, 1);

class HighestStakes(BossModule module) : Components.GenericAOEs(module, AID.HighestStakes, invertedText: "Stack on the marker!")
{
    private AOEInstance? _stack;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_stack);

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.HighestStakes)
            _stack = new(new AOEShapeCircle(6), actor.Position, default, WorldState.FutureTime(5.9f), ArenaColor.SafeFromAOE, Inverted: true);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _stack = null;
        }
    }
}

class HundredfoldHavoc(BossModule module) : Components.Exaflare(module, 5)
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.HundredfoldHavocFirst)
            Lines.Add(new() { Next = caster.Position, Advance = 5 * spell.Rotation.ToDirection(), NextExplosion = Module.CastFinishAt(spell), TimeToMove = 1.1f, ExplosionsLeft = 4, MaxShownExplosions = 2 });
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.HundredfoldHavocFirst or AID.HundredfoldHavocRest)
        {
            ++NumCasts;
            var index = Lines.FindIndex(item => item.Next.AlmostEqual(caster.Position, 1));
            if (index == -1)
            {
                ReportError($"Failed to find entry for {caster.InstanceID:X}");
                return;
            }

            AdvanceLine(Lines[index], caster.Position);
            if (Lines[index].ExplosionsLeft == 0)
                Lines.RemoveAt(index);
        }
    }
}

class Intermission(BossModule module) : BossComponent(module)
{
    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.ArenaFeatures && state is 0x00040008 or 0x00100020)
            Arena.Bounds = state == 0x00040008 ? T07Byakko.IntermissionBounds : T07Byakko.NormalBounds;
    }
}

class IntermissionOrbAratama(BossModule module) : Components.GenericAOEs(module, AID.IntermissionOrbAratama)
{
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.IntermissionOrbSpawn:
                _aoes.Add(new(new AOEShapeCircle(2), spell.TargetXZ, default, WorldState.FutureTime(6)));
                break;
            case AID.IntermissionOrbAratama:
                ++NumCasts;
                var index = _aoes.FindIndex(a => a.Origin.AlmostEqual(spell.TargetXZ, 1));
                if (index >= 0)
                    _aoes.RemoveAt(index);
                break;
        }
    }
}

class IntermissionSweepTheLeg(BossModule module) : Components.StandardAOEs(module, AID.IntermissionSweepTheLeg, new AOEShapeDonut(5, 25));
class ImperialGuard(BossModule module) : Components.StandardAOEs(module, AID.ImperialGuard, new AOEShapeRect(44.75f, 2.5f));
class FellSwoop(BossModule module) : Components.RaidwideInstant(module, AID.FellSwoop, 15.5f)
{
    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.LandingMarker && state == 0x00020000 && NumCasts == 0)
            Activation = WorldState.FutureTime(Delay);
    }
}

class T07ByakkoStates : StateMachineBuilder
{
    public T07ByakkoStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<StormPulse>()
            .ActivateOnEnter<TheRoarOfThunder>()
            .ActivateOnEnter<HeavenlyStrike>()
            .ActivateOnEnter<SweepTheLeg>()
            .ActivateOnEnter<DistantClap>()
            .ActivateOnEnter<FireAndLightningBoss>()
            .ActivateOnEnter<FireAndLightningAdd>()
            .ActivateOnEnter<SteelClaw>()
            .ActivateOnEnter<WhiteHerald>()
            .ActivateOnEnter<Bombogenesis>()
            .ActivateOnEnter<AratamaPuddle>()
            .ActivateOnEnter<AratamaForce>()
            .ActivateOnEnter<Hakutei>()
            .ActivateOnEnter<HighestStakes>()
            .ActivateOnEnter<HundredfoldHavoc>()
            .ActivateOnEnter<Intermission>()
            .ActivateOnEnter<IntermissionOrbAratama>()
            .ActivateOnEnter<IntermissionSweepTheLeg>()
            .ActivateOnEnter<ImperialGuard>()
            .ActivateOnEnter<FellSwoop>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS, Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 290, NameID = 7092)]
public class T07Byakko(ModuleInit init) : BossModule(init, default, NormalBounds)
{
    public static readonly ArenaBoundsCircle NormalBounds = new(20);
    public static readonly ArenaBoundsCircle IntermissionBounds = new(15);
}
