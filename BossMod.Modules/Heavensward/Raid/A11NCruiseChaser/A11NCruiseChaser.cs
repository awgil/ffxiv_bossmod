namespace BossMod.Heavensward.Raid.A11NCruiseChaser;

public enum OID : uint
{
    Boss = 0x17A5, // R4.998, x1
    Helper = 0x19A, // R0.500, x12 (spawn during fight), mixed types
    OpenDuct = 0x1EA1AA, // R0.500, x4, EventObj type; 10y N/E/S/W of the centre, clickable for 5s after Blastoff, boards you on his back
    Actor1ea1a1 = 0x1EA1A1, // R2.000, x17, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x1, EventObj type
    Shortcut = 0x1E873C, // R0.500, x1, EventObj type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x1, EventObj type
    Actor1e8536 = 0x1E8536, // R2.000, x2, EventObj type
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    EDD = 0x17A7, // R2.500, x0 (spawn during fight)
    ElectromagneticCoil = 0x17AA, // R4.000, x0 (spawn during fight)
    CruiseChaserTransformed = 0x17A6, // R0.850, x0 (spawn during fight)
    PlasmaShield = 0x17D5, // R2.550, x0 (spawn during fight), Part type
    Claster = 0x17A8, // R0.600, x0 (spawn during fight)
    LapisLazuli = 0x17A9, // x0 (spawn during fight), four orbs after the first Limit Cut, Eternal Darkness starts once they're dead
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    OpticalSightSpread = 6738, // Boss->self, 2.0s cast, single-target
    SuperHawkBlaster = 6740, // Helper->players, no cast, range 10 circle
    AutoAttackAdd = 871, // EDD->player, no cast, single-target
    SpinCrusher = 6752, // Boss->self, 2.5s cast, range 5+R 120.000-degree cone
    OpticalSightCenter = 6737, // Boss->self, 2.0s cast, single-target
    HawkBlasterCenter = 6741, // Helper->location, 4.0s cast, range 18 circle
    Plummet = 6727, // ElectromagneticCoil->self, 3.0s cast, range 5 circle
    GA100 = 6745, // Boss->players, 8.0s cast, range 50 circle
    SelfDetonate = 6829, // ElectromagneticCoil->self, 3.0s cast, range 40 circle
    EDDSelfDetonate = 6726, // EDD->self, 2.7s cast, raidwide 5.2k, starts ~22s after it spawns if it's still alive
    Blastoff = 6728, // Boss->self, no cast, range 15 circle
    Transform1 = 6729, // CruiseChaserTransformed->self, no cast, single-target
    Ability1 = 6730, // CruiseChaserTransformed->self, no cast, single-target
    BlasstyBlaster = 6733, // CruiseChaserTransformed->location, no cast, range 30 circle
    Transform = 6734, // CruiseChaserTransformed->self, 3.0s cast, range 0 ???
    PerfectLanding = 6735, // Helper->self, 9.0s cast, range 15 circle
    EternalDarkness = 6681, // Boss->location, 8.0s cast, range 30 circle
    LeftLaserSword = 6750, // Boss->self, 2.5s cast, range 5+R 210.000-degree cone
    LimitCut = 6784, // Boss->self, 2.0s cast, single-target
    BlasstyCharge = 6751, // Boss->self/players, 3.0s cast, range 50+R width 10 rect
    Ability2 = 6746, // Boss->self, no cast, single-target
    Ability3 = 6747, // Claster->location, no cast, ???
    AssaultCannon = 6748, // Claster->self, 2.5s cast, range 45+R width 2 rect
    OpticalSightLine = 6736,
    HawkBlaster = 6739,
    PropellerWind = 6744,
    RightLaserSword = 6749,
}
public enum SID : uint
{
    Passenger = 1118, // CruiseChaserTransformed->player, extra=0xE/0xC/0x12/0x18/0x14/0xD/0x13
    Electrocution = 288, // none->player, extra=0x0
    Burns = 284, // none->player, extra=0x0
    VulnerabilityUp = 202, // Boss/Claster->player, extra=0x1/0x2
    DamageUp = 443, // Boss->Helper/Boss, extra=0x1
    Invincibility = 775, // none->Helper/Boss, extra=0x0
    DirectionalInvincibility = 1125, // none->PlasmaShield, extra=0x0
    MagicDamageUp = 1019, // none->Helper/Boss, extra=0x1/0x2/0x3/0x4
    Bleeding = 643, // Boss->player, extra=0x1
    Prey = 1051, // none->player, extra=0x0
}

public enum IconID : uint
{
    SuperHawkBlaster = 90, // player->self
    GA100 = 87, // player->self
    BlasstyCharge = 41, // player->self
    IconM0017trgA0c = 30, // player->self
}

class EternalDarkness(BossModule module) : Components.RaidwideCast(module, AID.EternalDarkness);
class Plummet(BossModule module) : Components.StandardAOEs(module, AID.Plummet, 5f);
class PerfectLanding(BossModule module) : Components.StandardAOEs(module, AID.PerfectLanding, 15f);
class HawkBlaster(BossModule module) : Components.StandardAOEs(module, AID.HawkBlaster, 10f);
class HawkBlasterCenter(BossModule module) : Components.SimpleGenericAOE(module, AID.HawkBlasterCenter, new AOEShapeCircle(18f))
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.OpticalSightCenter)
            Predict(Arena.Center, default, WorldState.FutureTime(7.1f));
        else if (spell.Action == WatchedAction)
            Predict(spell.LocXZ, default, Module.CastFinishAt(spell));
    }
}
class SuperHawkBlaster(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.SuperHawkBlaster, AID.SuperHawkBlaster, 10f, 5.2f);

class SuperHawkBlasterChase(BossModule module) : Components.GenericBaitAway(module, AID.SuperHawkBlaster, centerAtTarget: true)
{
    private static readonly AOEShapeCircle _shape = new(10f);
    private int _hits;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.IconM0017trgA0c)
        {
            CurrentBaits.Clear();
            CurrentBaits.Add(new(Module.PrimaryActor, actor, _shape, WorldState.FutureTime(5.1f)));
            _hits = 0;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction && CurrentBaits.Count > 0)
        {
            ++NumCasts;
            if (++_hits >= 3)
                CurrentBaits.Clear();
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (CurrentBaits.Any(b => b.Target == actor))
            hints.Add("Chased x3: run away from the party!");
        else
            base.AddHints(slot, actor, hints);
    }
}
class GA100(BossModule module) : Components.BaitAwayCast(module, AID.GA100, new AOEShapeCircle(20f), true);
class AssaultCannon(BossModule module) : Components.StandardAOEs(module, AID.AssaultCannon, new AOEShapeRect(45.6f, 1f));
class LaserSword(BossModule module) : Components.GroupedAOEs(module, [AID.RightLaserSword, AID.LeftLaserSword], new AOEShapeCone(10f, 105f.Degrees()));
class SpinCrusher(BossModule module) : Components.StandardAOEs(module, AID.SpinCrusher, new AOEShapeCone(10f, 60f.Degrees()));
class BlasstyCharge(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeRect(55f, 5f), (uint)IconID.BlasstyCharge, AID.BlasstyCharge, 4.5f);
class SelfDetonate(BossModule module) : Components.RaidwideCast(module, AID.SelfDetonate);
class EDDSelfDetonate(BossModule module) : Components.RaidwideCast(module, AID.EDDSelfDetonate, "E.D.D. exploding, raidwide!");
class CruiseChaserAdds(BossModule module) : Components.AddsMulti(module, [(uint)OID.EDD, (uint)OID.PlasmaShield, (uint)OID.LapisLazuli], 1);

class Ducts(BossModule module) : BossComponent(module)
{
    private IEnumerable<Actor> Open => Module.Enemies(OID.OpenDuct).Where(d => d.IsTargetable);
    private static bool Aboard(Actor actor) => actor.FindStatus(SID.Passenger) != null;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (!Aboard(actor) && Open.Any())
            hints.Add("Click a duct to get on his back!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Aboard(actor) || Open.MinBy(d => (d.Position - actor.Position).LengthSq()) is not Actor duct)
            return;
        hints.InteractWithTarget = duct;
        hints.GoalZones.Add(AIHints.GoalSingleTarget(duct.Position, 2f, 10));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!Aboard(pc))
            foreach (var d in Open)
                Arena.AddCircle(d.Position, 1f, ArenaColor.Safe, 2);
    }
}

class CoilObstacles(BossModule module) : BossComponent(module)
{
    private const float Radius = 4.5f;
    private IEnumerable<Actor> Coils => Module.Enemies(OID.ElectromagneticCoil).Where(c => !c.IsDead);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var c in Coils)
            hints.TemporaryObstacles.Add(ShapeDistance.Circle(c.Position, Radius));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var c in Coils)
            Arena.AddCircleFilled(c.Position, Radius, 0x4000FFFF);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var c in Coils)
            Arena.AddCircle(c.Position, Radius, ArenaColor.Danger, 2);
    }
}

class PlasmaShield(BossModule module) : BossComponent(module)
{
    private static readonly Angle _window = 40f.Degrees();
    private Actor? Shield => Module.Enemies(OID.PlasmaShield).FirstOrDefault(s => s.IsTargetable && !s.IsDead);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Shield is Actor s && !actor.Position.InCircleCone(s.Position, 60f, s.Rotation, _window))
            hints.Add("Stand right in front of the shield!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Shield is Actor s)
            hints.AddForbiddenZone(ShapeDistance.InvertedCone(s.Position, 60f, s.Rotation, _window));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (Shield is Actor s)
            Arena.ZoneCone(s.Position, 0f, 60f, s.Rotation, _window, ArenaColor.SafeFromAOE);
    }
}

class PropellerWind(BossModule module) : Components.CastLineOfSightAOE(module, AID.PropellerWind, 50f, false, blockerRadius: 1.5f)
{
    public override IEnumerable<Actor> BlockerActors() => Module.Enemies((uint)OID.ElectromagneticCoil);
}

class A11NCruiseChaserStates : StateMachineBuilder
{
    public A11NCruiseChaserStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<EternalDarkness>()
            .ActivateOnEnter<Plummet>()
            .ActivateOnEnter<PerfectLanding>()
            .ActivateOnEnter<HawkBlaster>()
            .ActivateOnEnter<HawkBlasterCenter>()
            .ActivateOnEnter<SuperHawkBlaster>()
            .ActivateOnEnter<SuperHawkBlasterChase>()
            .ActivateOnEnter<GA100>()
            .ActivateOnEnter<AssaultCannon>()
            .ActivateOnEnter<LaserSword>()
            .ActivateOnEnter<SpinCrusher>()
            .ActivateOnEnter<BlasstyCharge>()
            .ActivateOnEnter<SelfDetonate>()
            .ActivateOnEnter<EDDSelfDetonate>()
            .ActivateOnEnter<CruiseChaserAdds>()
            .ActivateOnEnter<Ducts>()
            .ActivateOnEnter<PlasmaShield>()
            .ActivateOnEnter<CoilObstacles>()
            .ActivateOnEnter<PropellerWind>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 188, NameID = 5186)]
public class A11NCruiseChaser(ModuleInit init) : BossModule(init, new(0f, 52f), new ArenaBoundsCircle(20.5f))
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = e.Actor.OID switch
            {
                (uint)OID.LapisLazuli => 3,
                (uint)OID.PlasmaShield or (uint)OID.EDD => 2,
                _ => e.Priority
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.EDD), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.LapisLazuli), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.PlasmaShield), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.ElectromagneticCoil), ArenaColor.Object, true);
        Arena.Actors(Enemies((uint)OID.Claster), ArenaColor.Object, true);
    }
}
