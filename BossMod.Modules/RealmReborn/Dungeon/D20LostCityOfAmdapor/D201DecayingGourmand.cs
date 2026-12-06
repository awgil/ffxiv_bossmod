namespace BossMod.RealmReborn.Dungeon.D20LostCityOfAmdapor.D201DecayingGourmand;

public enum OID : uint
{
    Boss = 0xA80, // R2.850, x1
    VoraciousMaw = 0xA81, // R2.850, x1, Part type, appears when someone is devoured
    Hecteyes = 0xA93, // R1.800, x3
    PollenPuddle = 0x1E8FC7, // R0.500, EventObj type, left by Moldy Phlegm, stays until the boss dies
    Exit = 0x1E850B, // R0.500, x2, EventObj type
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    AutoAttack1 = 872, // Hecteyes->player, no cast, single-target
    MoldyPhlegm = 941, // Boss->location, 2.2s cast, range 6 circle, leaves a Pollen puddle
    Attractant = 1845, // Boss->player, no cast, single-target, marks the next meal (Prey)
    Devour = 1846, // Boss->player, no cast, single-target, eats whoever holds Prey ~10s later
    DirtySneeze = 1847, // Boss->player, no cast, single-target
    Beatdown = 1848, // Boss->self, 1.7s cast, range 3+R width 3 rect
    SporeCloud = 1849, // Boss->self, no cast, range 40+R circle, Poison
    Spit = 1850, // Boss->self, no cast, frees the devoured player (alive if the Maw died, KO'd if not)
    Inhale = 1854, // Boss->player, no cast, single-target, 2s before Devour
    DeathRay = 1913, // Hecteyes->player, no cast, single-target
    HexEye = 1914, // Hecteyes->self, 2.5s cast, range 3+R circle
}

public enum SID : uint
{
    Pollen = 19, // puddle DoT
    Prey = 420, // passes to any party member who comes within ~2y
    Devoured = 421,
    ReducedImmunity = 323, // hit by Moldy Phlegm
    SlipperyPrey = 475, // can't take Prey back
}

public enum TetherID : uint
{
    Prey = 17, // Boss->player holding Prey
}

class Beatdown(BossModule module) : Components.StandardAOEs(module, AID.Beatdown, new AOEShapeRect(5.85f, 1.5f));
class HexEye(BossModule module) : Components.StandardAOEs(module, AID.HexEye, 4.8f);
class MoldyPhlegm(BossModule module) : Components.StandardAOEs(module, AID.MoldyPhlegm, 6);
class PollenPuddle(BossModule module) : Components.Voidzone(module, 6, (uint)OID.PollenPuddle);

class Prey(BossModule module) : BossComponent(module)
{
    private BitMask _prey;

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Prey && Raid.TryFindSlot(actor, out var slot))
            _prey.Set(slot);
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.Prey && Raid.TryFindSlot(actor, out var slot))
            _prey.Clear(slot);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_prey[slot])
            hints.Add("Prey: stay away from the party, you'll be devoured");
        else if (_prey.Any())
            hints.Add("Keep away from the Prey!", Raid.WithSlot().IncludedInMask(_prey).Any(p => p.Item2.Position.InCircle(actor.Position, 3)));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_prey[slot])
            foreach (var (_, p) in Raid.WithSlot().ExcludedFromMask(_prey).Exclude(actor))
                hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, 3));
        else
            foreach (var (_, p) in Raid.WithSlot().IncludedInMask(_prey))
                hints.AddForbiddenZone(ShapeDistance.Circle(p.Position, 3));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (_, p) in Raid.WithSlot().IncludedInMask(_prey))
            Arena.AddCircle(p.Position, 2, ArenaColor.Danger);
    }
}

class VoraciousMaw(BossModule module) : Components.Adds(module, (uint)OID.VoraciousMaw, 2)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveActors.Any())
            hints.Add("Kill the Voracious Maw to free the devoured player!");
    }
}

class HecteyesAdds(BossModule module) : Components.Adds(module, (uint)OID.Hecteyes);

class D201DecayingGourmandStates : StateMachineBuilder
{
    public D201DecayingGourmandStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<HecteyesAdds>()
            .ActivateOnEnter<VoraciousMaw>()
            .ActivateOnEnter<Prey>()
            .ActivateOnEnter<MoldyPhlegm>()
            .ActivateOnEnter<PollenPuddle>()
            .ActivateOnEnter<Beatdown>()
            .ActivateOnEnter<HexEye>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 22, NameID = 2556)]
public class D201DecayingGourmand(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(98.5f, -27.1f);
    private static readonly ArenaBoundsCustom ArenaShape = new(34, new([new RelPolygonWithHoles([new(-9.75f, -24.98f), new(-8.64f, -24.54f), new(-7.94f, -23.15f), new(-6.82f, -23.15f), new(-5.56f, -23.56f), new(-4.73f, -24.68f), new(0.41f, -24.16f), new(2.49f, -25.08f), new(4.28f, -26.36f), new(7.34f, -27.19f), new(13.29f, -23.06f), new(15.05f, -22.06f), new(18.72f, -18.65f), new(19.25f, -15.45f), new(19.5f, -6.22f), new(20.5f, 1.1f), new(20.23f, 3f), new(19.25f, 4.96f), new(19.25f, 6.72f), new(20.23f, 8.44f), new(20.75f, 12.32f), new(20.75f, 25.6f), new(4.7f, 25.6f), new(4.5f, 27.16f), new(-5f, 27.16f), new(-5.2f, 25.6f), new(-20.75f, 25.6f), new(-20.75f, 17.87f), new(-19f, 16.36f), new(-19f, 14f), new(-20f, 12.5f), new(-20f, 11.05f), new(-20.75f, 10.31f), new(-20.75f, -16.32f), new(-18.96f, -18.61f), new(-18.2f, -21.9f), new(-17.16f, -22.93f), new(-16.36f, -24.54f)])]));
}
