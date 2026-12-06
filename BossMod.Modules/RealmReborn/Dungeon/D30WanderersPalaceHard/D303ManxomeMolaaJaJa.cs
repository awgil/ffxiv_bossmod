namespace BossMod.RealmReborn.Dungeon.D30WanderersPalaceHard.D303ManxomeMolaaJaJa;

public enum OID : uint
{
    Boss = 0xDCE, // R2.160, x1
    Helper = 0xE78, // R0.500, x4, the Rot Gas puffs from players with Rotting Lungs
    SacredStandard = 0xDCF, // R1.400, dropped under the boss by Rot Gas; buffs Mamool Ja near it
    SacredIdol = 0xDD0, // R1.000, dropped once instead of a standard, tethered to the boss
    SilverscalesZenist = 0xDD1, // R1.000, x2, adds
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    RushingSlash = 3226, // Boss->player, no cast, single-target, at the tank
    VorpalWheel = 3227, // Boss->player, no cast, single-target, Rotting Lungs (622)
    RotGas = 3228, // Boss->self, 2.5s cast, range 6+R circle
    TyrannicBlare = 3229, // Boss->self, 3.5s cast, range 40+R 120-degree cone
    SoulDouse = 3230, // Boss->self, 3.0s cast, gaze, Doom
    RotGasLungs = 3440, // Helper->self, no cast, range 6 circle, around each player with Rotting Lungs
    Groundburst = 3233, // SilverscalesZenist->location, no cast, range 3 circle
}

public enum SID : uint
{
    RottingLungs = 622,
    Doom = 210,
    Poison = 559,
    Disease = 623,
}

class RotGas(BossModule module) : Components.StandardAOEs(module, AID.RotGas, 8.16f);
class TyrannicBlare(BossModule module) : Components.StandardAOEs(module, AID.TyrannicBlare, new AOEShapeCone(42.16f, 60.Degrees()));
class SoulDouse(BossModule module) : Components.CastHint(module, AID.SoulDouse, "Doom on a random player next");

class Doom(BossModule module) : Components.DoomHint(module, (uint)SID.Doom, hint: "Doom: heal them to full!")
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (actor.FindStatus(SID.Doom) != null && actor.HPMP.CurHP < actor.HPMP.MaxHP)
            hints.Add("Doom on you: get healed to full (Second Wind, potion)!");
    }
}

class RottingLungs(BossModule module) : Components.GenericStackSpread(module)
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.RotGas)
            foreach (var p in Raid.WithoutSlot().Where(p => p.FindStatus(SID.RottingLungs) != null))
                Spreads.Add(new(p, 6, Module.CastFinishAt(spell, 1.1f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.RotGasLungs)
            Spreads.RemoveAll(s => s.Target.Position.InCircle(caster.Position, 1));
    }

    public override void Update()
    {
        Spreads.RemoveAll(s => s.Activation.AddSeconds(1) < WorldState.CurrentTime);
    }
}

class SacredStandards(BossModule module) : BossComponent(module)
{
    private const float DrawRadius = 12;
    private const float Radius = 15;
    private const float TankRadius = Radius + 4;

    private IEnumerable<Actor> Live => Module.Enemies(OID.SacredStandard).Where(s => !s.IsDead);
    private bool BossInside(Actor s) => s.Position.InCircle(Module.PrimaryActor.Position, Radius);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Role == Role.Tank && Live.Any(BossInside))
            hints.Add("Pull the boss out of the Sacred Standard, or kill it");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets.Where(e => e.Actor.OID == (uint)OID.SacredStandard))
            e.Priority = AIHints.Enemy.PriorityPointless;
        if (actor.Role != Role.Tank || Module.PrimaryActor.TargetID != actor.InstanceID)
            return;
        var newest = Live.LastOrDefault();
        foreach (var s in Live.Where(s => s == newest || BossInside(s)))
            hints.AddForbiddenZone(ShapeDistance.Circle(s.Position, TankRadius));
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var s in Live)
            Arena.AddCircle(s.Position, DrawRadius, ArenaColor.Object);
    }
}

class SacredIdol(BossModule module) : Components.Adds(module, (uint)OID.SacredIdol, 3)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveActors.Any())
            hints.Add("Kill the Sacred Idol!");
    }
}

class Zenists(BossModule module) : Components.Adds(module, (uint)OID.SilverscalesZenist, 1);

class D303ManxomeMolaaJaJaStates : StateMachineBuilder
{
    public D303ManxomeMolaaJaJaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SacredIdol>()
            .ActivateOnEnter<Zenists>()
            .ActivateOnEnter<SacredStandards>()
            .ActivateOnEnter<RotGas>()
            .ActivateOnEnter<TyrannicBlare>()
            .ActivateOnEnter<SoulDouse>()
            .ActivateOnEnter<Doom>()
            .ActivateOnEnter<RottingLungs>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 30, NameID = 3095)]
public class D303ManxomeMolaaJaJa(ModuleInit init) : BossModule(init, new(72, -435), new ArenaBoundsCircle(28));
