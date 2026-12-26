namespace BossMod.Heavensward.Raid.A1NOppressor;

public enum OID : uint
{
    Boss = 0x1162, // R4.500, x1
    Helper = 0x1165, // R0.500, x8 (spawn during fight), mixed types
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x2, EventObj type
    Actor1e9c4d = 0x1E9C4D, // R2.000, x1, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x1, EventObj type
    Actor1e9999 = 0x1E9999, // R2.000, x1, EventObj type
    Actor1e999a = 0x1E999A, // R2.000, x1, EventObj type
    Exit = 0x1E9941, // R2.000, x1, EventObj type
    Exit1 = 0x1E850B, // R0.500, x1, EventObj type
    Alarum = 0x1164, // R0.975-1.950, x0 (spawn during fight)
    OppressorZeroFive = 0x1163, // R4.500, x0 (spawn during fight)
    Actor1e9836 = 0x1E9836, // R0.500, x0 (spawn during fight), EventObj type
}

public enum AID : uint
{
    AutoAttack = 4373, // Boss/OppressorZeroFive->player, no cast, single-target
    RoyalFount = 4374, // Boss->self, no cast, range 17+R ?-degree cone
    GunneryPod = 4375, // Boss/OppressorZeroFive->self, no cast, range 80+R circle
    PhotonSpaser = 4376, // Boss/OppressorZeroFive->self, 3.0s cast, range 60+R width 10 rect
    HydrothermalMissileVisual = 4377, // Boss->self, 3.0s cast, single-target
    HydrothermalMissile = 4378, // Helper->player, no cast, single-target
    ResinBombVisual = 4380, // Boss/OppressorZeroFive->self, 4.0s cast, single-target
    ResinBomb = 4381, // Helper->location, 3.0s cast, range 5 circle
    EmergencyDeployment = 4379, // Boss/OppressorZeroFive->self, 3.0s cast, single-target
    DistressSignal = 4382, // Boss->self, no cast, single-target
    ThreeThousandTonzeMissile = 4384, // OppressorZeroFive/Boss->self, 3.0s cast, single-target
    SelfDetonate = 4383, // Boss->self, 16.0s cast, range 80+R circle
    ParticleCollision = 4391, // Alarum->self, 3.0s cast, range 3 circle
}

public enum SID : uint
{
    Burns = 267, // Boss/OppressorZeroFive->player, extra=0x0
    Prey = 562, // none->player, extra=0x0
    Minimum = 438, // none->Alarum, extra=0xF
    Nanoparticles = 673, // none->Alarum, extra=0x8
    DamageUp = 505, // none->Helper/OppressorZeroFive/Boss, extra=0x1/0x2/0x3/0x4/0x5/0x6
    Bleeding = 273, // Helper->player, extra=0x0
}

public enum IconID : uint
{
    Prey = 30, // player->self
}

public enum TetherID : uint
{
    TetherChnNomal01f = 12, // Alarum->player
    DamageUp = 6, // Boss->OppressorZeroFive
}

class RoyalFount(BossModule module) : Components.Cleave(module, AID.RoyalFount, new AOEShapeCone(21.5f, 45f.Degrees()))
{
    private int _due = 1;
    private int _spasers;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (caster != Module.PrimaryActor)
            return;
        if ((AID)spell.Action.ID == AID.HydrothermalMissileVisual && NumCasts == 1)
            _due = 2;
        else if ((AID)spell.Action.ID == AID.PhotonSpaser && ++_spasers == 2 && NumCasts == 3)
            _due = 1;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction && _due > 0)
            --_due;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_due > 0)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_due > 0)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_due > 0)
            base.DrawArenaForeground(pcSlot, pc);
    }
}
class PhotonSpaser(BossModule module) : Components.StandardAOEs(module, AID.PhotonSpaser, new AOEShapeRect(64.5f, 5f));
class ResinBomb(BossModule module) : Components.StandardAOEs(module, AID.ResinBomb, 5f);
class ParticleCollision(BossModule module) : Components.StandardAOEs(module, AID.ParticleCollision, 3f);
class Alarum(BossModule module) : Components.Adds(module, (uint)OID.Alarum, 1);
class SelfDetonate(BossModule module) : Components.CastHint(module, AID.SelfDetonate, "Kill the remaining boss!", true);

class Prey(BossModule module) : BossComponent(module)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus((uint)SID.Prey) != null)
            hints.Add("Targeted by missiles!", false);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
        => player.FindStatus((uint)SID.Prey) != null ? PlayerPriority.Interesting : PlayerPriority.Irrelevant;
}

class DamageUp(BossModule module) : BossComponent(module)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Module.PrimaryActor.FindStatus((uint)SID.DamageUp) != null && !Module.PrimaryActor.IsDead)
            hints.Add("Move the bosses apart!");
    }
}

class HpRace(BossModule module) : BossComponent(module)
{
    private const float Hysteresis = 0.03f;
    private Actor? _focus;

    private Actor? Half => Module.Enemies((uint)OID.OppressorZeroFive).FirstOrDefault(a => !a.IsDeadOrDestroyed);

    private static float Pct(Actor a) => a.HPMP.MaxHP > 0 ? (float)a.HPMP.CurHP / a.HPMP.MaxHP : 0;

    public override void Update()
    {
        var main = Module.PrimaryActor;
        if (Half is not { } half || main.IsDeadOrDestroyed)
        {
            _focus = null;
            return;
        }
        var other = _focus == half ? main : half;
        if (_focus == null || Pct(other) - Pct(_focus) >= Hysteresis)
            _focus = Pct(half) >= Pct(main) ? half : main;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_focus == null || Half is not { } half)
            return;
        hints.Add($"Oppressor HP: {Pct(Module.PrimaryActor) * 100:f0}%{(_focus == half ? "" : " (hit this)")}");
        hints.Add($"Oppressor 0.5 HP: {Pct(half) * 100:f0}%{(_focus == half ? " (hit this)" : "")}");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_focus == null || Half is not { } half || actor.Role == Role.Tank)
            return;
        hints.SetPriority(_focus, 2);
        hints.SetPriority(_focus == half ? Module.PrimaryActor : half, 1);
    }
}

class A1NOppressorStates : StateMachineBuilder
{
    public A1NOppressorStates(BossModule module) : base(module)
    {
        SimplePhase(default, id => SimpleState(id, 10000f, "Enrage")
            .ActivateOnEnter<RoyalFount>()
            .ActivateOnEnter<PhotonSpaser>()
            .ActivateOnEnter<ResinBomb>()
            .ActivateOnEnter<ParticleCollision>()
            .ActivateOnEnter<Alarum>()
            .ActivateOnEnter<SelfDetonate>()
            .ActivateOnEnter<HpRace>()
            .ActivateOnEnter<Prey>()
            .ActivateOnEnter<DamageUp>(), "Single phase")
            .Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed && module.Enemies(OID.OppressorZeroFive).All(a => a.IsDeadOrDestroyed);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 112, NameID = 3747)]
public class A1NOppressor(ModuleInit init) : BossModule(init, new(0f, -160.75f), new ArenaBoundsRect(19f, 22.5f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.OppressorZeroFive), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.Alarum), ArenaColor.Enemy);
    }
}
