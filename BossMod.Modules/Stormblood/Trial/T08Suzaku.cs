namespace BossMod.Stormblood.Trial.T08Suzaku;

public enum OID : uint
{
    Boss = 0x2459, // R2.800-6.930, x1
    Helper = 0x233C, // R0.500, x8, Helper type
    ArenaFeatures = 0x1EA1A1, // R2.000, x11, EventObj type, eight of them are the arrow pads
    RapturousEcho = 0x245C, // R1.500, x0 (spawn during fight)
    Tower = 0x1EA9FF, // R0.500, x0 (spawn during fight), EventObj type
    ScarletLady = 0x245A, // R1.120, x4
    ScarletPlume = 0x245B, // R1.500, x0 (spawn during fight)
    SongOfDurance = 0x2463, // R1.500, x0 (spawn during fight)
    SongOfFire = 0x2460, // R1.500, x0 (spawn during fight)
    SongOfOblivion = 0x2462, // R1.500, x0 (spawn during fight)
    SongOfSorrow = 0x2461, // R1.500, x0 (spawn during fight)
    SuzakuDance = 0x245F, // R2.100, x4
    OrbTarget = 0x2570, // R1.000, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 871, // Boss->player, no cast, single-target
    ScarletLadyAuto = 14065, // ScarletLady->player, no cast, single-target
    AutoAttack2 = 12863, // Boss->player, no cast, single-target

    ScreamsOfTheDamned = 12833, // Boss->self, 3.0s cast, range 40 circle
    SouthronStar = 12852, // Boss->self, 4.0s cast, range 41 circle
    AshesToAshes = 12831, // ScarletLady->self, 3.0s cast, range 40 circle
    ScarletFever = 12844, // Helper->self, 7.0s cast, range 41 circle

    RuthlessRefrain = 12848, // Boss->self, 4.0s cast, range 41 circle, knockback 8

    Cremate = 12832, // Boss->player, 3.0s cast, single-target

    PhantomFlurryVisual = 12849, // Boss->self, 4.0s cast, single-target
    PhantomFlurryTankbuster = 12850, // Helper->players, no cast, single-target
    PhantomFlurryAOE = 12851, // Helper->self, 6.0s cast, range 41 180-degree cone

    IncandescentInterlude = 12860, // Boss->self, 4.0s cast, single-target
    Rekindle = 12853, // Helper->player, no cast, range 6 circle

    EternalFlame = 12834, // Boss->self, 3.0s cast, range 80 circle, brings the ladies back
    PhoenixDown = 12836, // Boss->self, 3.0s cast, single-target

    Burn = 12861, // Helper->self, no cast, range 4 circle
    Immolate = 12862, // Helper->self, no cast, range 41 circle, nobody in the tower
    FleetingSummer = 12835, // Boss->self, 3.0s cast, range 40 90-degree cone
    Hotspot = 12856, // Helper->self, 0.9s cast, range 21 90-degree cone

    ScarletHymn1 = 12840, // RapturousEcho->player, no cast, single-target
    ScarletHymn2 = 12855, // Boss->self, no cast, single-target

    Swoop = 12859, // SuzakuDance->self, 3.0s cast, range 55 width 6 rect
    UnknownSpell = 12846, // Boss->location, no cast, single-target

    UnknownWeaponskill1 = 12838, // Boss->self, no cast, single-target
    ScarletHymnMissed = 12841, // RapturousEcho->OrbTarget, no cast, single-target, orb got through
    UnknownWeaponskill3 = 12857, // Boss->self, no cast, single-target
    UnknownWeaponskill4 = 12858, // Boss->self, no cast, single-target
    UnknownWeaponskill5 = 13445, // Boss->self, no cast, single-target
    UnknownWeaponskill6 = 13446, // Boss->self, no cast, single-target

    WellOfFlame = 12854, // Boss->self, 4.0s cast, range 41 width 20 rect
    WingAndAPrayer = 12837, // ScarletPlume->self, 15.0s cast, range 9 circle
}

public enum SID : uint
{
    PrimaryTarget = 1689, // ScarletLady->player, extra=0x0
    Burns = 530, // ScarletLady->player, extra=0x1
    HPBoost = 586, // none->ScarletLady, extra=0x1/0x2
    VulnerabilityUp = 202, // Boss/Helper->player, extra=0x1
    Suppuration = 375, // ScarletLady->player, extra=0x1
    Weakness = 43, // none->player, extra=0x0
    Transcendent = 418, // none->player, extra=0x0
    LovesTrueForm = 1630, // Boss->Boss, extra=0xC6
    DamageUp = 505, // RapturousEcho->player, extra=0x1/0x2/0x3/0x4/0x5/0x6/0x7
    Stun = 149, // Helper->player, extra=0x0
}

public enum IconID : uint
{
    Cremate = 381, // player
    Rekindle = 139 // player
}

public enum TetherID : uint
{
    Dance = 79 // SuzakuDance->Boss
}

class ScreamsOfTheDamned(BossModule module) : Components.RaidwideCast(module, AID.ScreamsOfTheDamned);
class SouthronStar(BossModule module) : Components.RaidwideCast(module, AID.SouthronStar);
class AshesToAshes(BossModule module) : Components.RaidwideCast(module, AID.AshesToAshes, "Kill the ladies! Raidwide each");
class Cremate(BossModule module) : Components.SingleTargetCast(module, AID.Cremate);
class FleetingSummer(BossModule module) : Components.StandardAOEs(module, AID.FleetingSummer, new AOEShapeCone(40, 45.Degrees()));

class WingAndAPrayer(BossModule module) : Components.StandardAOEs(module, AID.WingAndAPrayer, 9)
{
    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
        => base.ActiveAOEs(slot, actor).Select(a => a.Origin.AlmostEqual(Module.Center, 1) && a.Activation > WorldState.FutureTime(4) ? a with { Color = ArenaColor.SafeFromAOE, Risky = false } : a);
}

class ScarletLady(BossModule module) : Components.Adds(module, (uint)OID.ScarletLady, 1);

class ScarletPlume(BossModule module) : Components.Adds(module, (uint)OID.ScarletPlume, 1)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var plume in ActiveActors)
            hints.SetPriority(plume, plume.Position.InCircle(Module.Center, 2) ? 2 : 0);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveActors.Any(p => p.Position.InCircle(Module.Center, 2)))
            hints.Add("Kill the middle plume!");
    }
}

class ScarletFever(BossModule module) : Components.RaidwideCast(module, AID.ScarletFever)
{
    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        base.OnCastFinished(caster, spell);
        if (spell.Action == WatchedAction)
            Arena.Bounds = T08Suzaku.Phase2Bounds;
    }
}

class ScarletMelody(BossModule module) : Components.GenericTowers(module, AID.ScarletHymn1)
{
    private readonly Dictionary<ulong, (WPos Pad, Angle Facing, DateTime TurnAt)> _arrows = [];
    private bool _done;

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (!_done && (OID)actor.OID == OID.Boss && id == 0x0C9A && Towers.Count == 0)
            for (var i = 0; i < 8; ++i)
                Towers.Add(new(Module.Center + 8 * (45 * i).Degrees().ToDirection(), 1, activation: WorldState.FutureTime(31.8f)));
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (_done || (OID)actor.OID != OID.ArenaFeatures)
            return;

        Angle? facing = state switch
        {
            0x00080004 => 180.Degrees(),
            0x02000100 => 90.Degrees(),
            0x00400020 => default(Angle),
            0x10000800 => -90.Degrees(),
            _ => null
        };
        if (facing is { } f)
        {
            var reaction = 0.4f + 0.1f * (WorldState.Frame.Index % 6);
            _arrows[actor.InstanceID] = (actor.Position, f, WorldState.FutureTime(reaction));
            if (!Towers.Any(t => t.Position.AlmostEqual(actor.Position, 1)))
                Towers.Add(new(actor.Position, 1, activation: WorldState.FutureTime(11.5f)));
        }
        else if (state == 0x00010002)
        {
            _arrows.Remove(actor.InstanceID);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.ScarletFever)
        {
            Towers.Clear();
            _arrows.Clear();
            _done = true;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (OwnArrow(actor) is var (facing, _))
            hints.Add("Face along the arrow!", !actor.Rotation.AlmostEqual(facing, 1.5f));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (OwnArrow(actor) is var (facing, turnAt) && WorldState.CurrentTime >= turnAt)
            hints.ForbiddenDirections.Add((facing + 180.Degrees(), 135.Degrees(), WorldState.CurrentTime));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);
        foreach (var (pad, facing, _) in _arrows.Values)
            Arena.Actor(pad, facing, ArenaColor.Object);
    }

    private (Angle Facing, DateTime TurnAt)? OwnArrow(Actor actor)
    {
        foreach (var (pad, facing, turnAt) in _arrows.Values)
            if (actor.Position.InCircle(pad, 1))
                return (facing, turnAt);
        return null;
    }
}

class RapturousEcho(BossModule module) : BossComponent(module)
{
    private readonly HashSet<ulong> _gone = [];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var orb in Module.Enemies(OID.RapturousEcho).Where(o => !o.IsDeadOrDestroyed && !_gone.Contains(o.InstanceID)))
            Arena.AddCircle(orb.Position, 1, ArenaColor.Object);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.ScarletHymn1 or AID.ScarletHymnMissed)
            _gone.Add(caster.InstanceID);
    }
}

class RuthlessRefrain(BossModule module) : Components.KnockbackFromCastTarget(module, AID.RuthlessRefrain, 8);
class PhantomFlurryTankbuster(BossModule module) : Components.SingleTargetCastDelay(module, AID.PhantomFlurryVisual, AID.PhantomFlurryTankbuster, 0.1f);
class PhantomFlurryAOE(BossModule module) : Components.StandardAOEs(module, AID.PhantomFlurryAOE, new AOEShapeCone(41, 90.Degrees()));
class WellOfFlame(BossModule module) : Components.StandardAOEs(module, AID.WellOfFlame, new AOEShapeRect(41, 10));
class Swoop(BossModule module) : Components.StandardAOEs(module, AID.Swoop, new AOEShapeRect(55, 3));

class Hotspot(BossModule module) : Components.GenericAOEs(module, AID.Hotspot)
{
    private readonly List<(Angle Rotation, DateTime Activation)> _quarters = [];
    private Actor? _dancer;
    private Angle _start;
    private DateTime _tethered;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        for (var i = Math.Min(_quarters.Count, 2) - 1; i >= 0; --i)
            yield return new(new AOEShapeCone(21, 45.Degrees()), Module.Center, _quarters[i].Rotation, _quarters[i].Activation, i == 0 ? ArenaColor.Danger : ArenaColor.AOE, i == 0);
    }

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if ((OID)source.OID == OID.SuzakuDance && tether.ID == (uint)TetherID.Dance)
        {
            _dancer = source;
            _start = Angle.FromDirection(source.Position - Module.Center);
            _tethered = WorldState.CurrentTime;
            _quarters.Clear();
        }
    }

    public override void Update()
    {
        if (_dancer == null)
            return;

        var moved = (Angle.FromDirection(_dancer.Position - Module.Center) - _start).Normalized().Deg;
        if (Math.Abs(moved) < 1)
            return;

        _dancer = null;
        foreach (var song in Module.Enemies(OID.SongOfDurance).Concat(Module.Enemies(OID.SongOfFire)).Concat(Module.Enemies(OID.SongOfSorrow)).Concat(Module.Enemies(OID.SongOfOblivion)).Where(s => !s.IsDeadOrDestroyed))
        {
            var delta = Math.Sign(moved) * (Angle.FromDirection(song.Position - Module.Center) - _start).Normalized().Deg;
            if (delta < 0)
                delta += 360;
            var rotation = (OID)song.OID switch
            {
                OID.SongOfDurance => -135.Degrees(),
                OID.SongOfFire => 135.Degrees(),
                OID.SongOfSorrow => 45.Degrees(),
                _ => -45.Degrees()
            };
            _quarters.Add((rotation, _tethered.AddSeconds(5.6f + delta / 5.66f)));
        }
        _quarters.SortBy(q => q.Activation);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
        {
            Remove(spell.Rotation);
            _quarters.Insert(0, (spell.Rotation, Module.CastFinishAt(spell)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            Remove(spell.Rotation);
        }
    }

    private void Remove(Angle rotation)
    {
        var index = _quarters.FindIndex(q => q.Rotation.AlmostEqual(rotation, 0.1f));
        if (index >= 0)
            _quarters.RemoveAt(index);
    }
}

class Rekindle(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Rekindle, AID.Rekindle, 6, 5.1f);

class IncandescentInterlude(BossModule module) : Components.GenericTowers(module, AID.Burn)
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Tower)
            Towers.Add(new(actor.Position, 4, 1, 2, activation: WorldState.FutureTime(10)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.Burn or AID.Immolate)
        {
            ++NumCasts;
            Towers.Clear();
        }
    }
}

class T08SuzakuStates : StateMachineBuilder
{
    public T08SuzakuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<ScreamsOfTheDamned>()
            .ActivateOnEnter<SouthronStar>()
            .ActivateOnEnter<AshesToAshes>()
            .ActivateOnEnter<Cremate>()
            .ActivateOnEnter<FleetingSummer>()
            .ActivateOnEnter<WingAndAPrayer>()
            .ActivateOnEnter<ScarletLady>()
            .ActivateOnEnter<ScarletPlume>()
            .ActivateOnEnter<ScarletFever>()
            .ActivateOnEnter<ScarletMelody>()
            .ActivateOnEnter<RapturousEcho>()
            .ActivateOnEnter<RuthlessRefrain>()
            .ActivateOnEnter<PhantomFlurryTankbuster>()
            .ActivateOnEnter<PhantomFlurryAOE>()
            .ActivateOnEnter<WellOfFlame>()
            .ActivateOnEnter<Swoop>()
            .ActivateOnEnter<Hotspot>()
            .ActivateOnEnter<Rekindle>()
            .ActivateOnEnter<IncandescentInterlude>();
    }
}

[ModuleInfo(Contributors = "Censored, The Combat Reborn Team (LTS, Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 596, NameID = 7702)]
public class T08Suzaku(ModuleInit init) : BossModule(init, new(100, 100), new ArenaBoundsCircle(20))
{
    public static readonly ArenaBoundsCustom Phase2Bounds = new(20, new(CurveApprox.Donut(3.5f, 20, 0.05f)));
}
