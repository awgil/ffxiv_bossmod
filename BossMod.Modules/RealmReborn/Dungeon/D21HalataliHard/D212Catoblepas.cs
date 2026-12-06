namespace BossMod.RealmReborn.Dungeon.D21HalataliHard.D212Catoblepas;

public enum OID : uint
{
    Boss = 0xAC9, // R4.600, x1
    Helper = 0x1B2, // R0.500, x31, Helper type
    TaintedEye = 0xACF, // R4.600, x1, Part type
    ShadowyOrb1 = 0x1E92BA, // R0.500, EventObj type, the four orbs around the room
    ShadowyOrb2 = 0x1E92BB, // R0.500, EventObj type
    ShadowyOrb3 = 0x1E92BC, // R0.500, EventObj type
    ShadowyOrb4 = 0x1E92BD, // R0.500, EventObj type
}

public enum SID : uint
{
    Gloam = 476, // touched a Shadowy Orb: lower accuracy, immune to Demon Eye, 50s
    DemonEye = 435, // petrified, 8s
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    DemonEye = 2099, // Boss->self, 8.0s cast, gaze: petrifies (status 435) unless the player has Gloam
    BullCharge = 2101, // Boss->self, no cast, range 4+R width 3 rect
    ColdStare = 2102, // Boss->self, 2.5s cast, range 40+R 90-degree cone
    Jettatura = 2103, // Boss->self, 2.0s cast, single-target
    Jettatura1 = 2104, // Helper->location, 4.0s cast, range 8 circle
    BestialRoar = 2105, // Boss->self, no cast, range 50+R circle
}

class DemonEye(BossModule module) : Components.CastHint(module, AID.DemonEye, "Demon Eye: touch a Shadowy Orb, looking away won't help");

class ShadowyOrb(BossModule module) : BossComponent(module)
{
    private static readonly OID[] _orbs = [OID.ShadowyOrb1, OID.ShadowyOrb2, OID.ShadowyOrb3, OID.ShadowyOrb4];

    private bool ShouldTouch(Actor actor) => Module.PrimaryActor.CastInfo?.IsSpell(AID.DemonEye) == true && actor.FindStatus(SID.Gloam) == null && !actor.IsDead;
    private Actor? Closest(Actor actor) => _orbs.SelectMany(o => Module.Enemies(o)).Where(o => o.IsTargetable).MinBy(o => (o.Position - actor.Position).LengthSq());

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (ShouldTouch(actor) && Closest(actor) != null)
            hints.Add("Touch a Shadowy Orb to block Demon Eye!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (ShouldTouch(actor) && Closest(actor) is var orb && orb != null)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(orb.Position, 2, 5));
            hints.InteractWithTarget = orb;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!ShouldTouch(pc))
            return;
        var closest = Closest(pc);
        foreach (var orb in _orbs.SelectMany(o => Module.Enemies(o)).Where(o => o.IsTargetable))
            Arena.AddCircle(orb.Position, 1, orb == closest ? ArenaColor.Safe : ArenaColor.Object);
    }
}

class ColdStare(BossModule module) : Components.StandardAOEs(module, AID.ColdStare, new AOEShapeCone(44.6f, 45.Degrees()));
class Jettatura1(BossModule module) : Components.StandardAOEs(module, AID.Jettatura1, 8);

class D212CatoblepasStates : StateMachineBuilder
{
    public D212CatoblepasStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DemonEye>()
            .ActivateOnEnter<ShadowyOrb>()
            .ActivateOnEnter<ColdStare>()
            .ActivateOnEnter<Jettatura1>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 21, NameID = 2598)]
public class D212Catoblepas(ModuleInit init) : BossModule(init, new(149, 225), new ArenaBoundsCircle(21.7f));
