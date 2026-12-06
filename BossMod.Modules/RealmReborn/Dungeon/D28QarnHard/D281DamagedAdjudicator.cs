namespace BossMod.RealmReborn.Dungeon.D28QarnHard.D281DamagedAdjudicator;

public enum OID : uint
{
    Boss = 0xCD4, // R1.350, x1
    HeadOfTheAdjudicator = 0xD16, // R1.350, Part type, x1 per phase
    ArmOfTheAdjudicator = 0xD17, // R1.350, Part type, x1 per phase
    TailOfTheAdjudicator = 0xD18, // R1.350, Part type, x1 per phase
    RuinsCrawler = 0xCFD, // R1.300, 3-4 after each break
    SandSphere = 0xCFC, // R1.000, dropped by Dust to Dust
    Whirlpool = 0x1E9679, // R0.500, EventObj type, sand whirlpool
}

public enum AID : uint
{
    AutoAttack = 870, // RuinsCrawler->player, no cast, single-target
    AutoAttack1 = 872, // Boss->player, no cast, single-target
    Sandblast = 2897, // Boss->self, no cast, range 8+R cone, at the tank
    DesertStorm = 2898, // Boss->self, 2.0s cast, range 40+R width 4 rect
    DustToDust = 2899, // Boss->player, no cast, single-target, ~2.5s after the icon; a Sand Sphere appears there
    Subduction = 3032, // SandSphere->self, no cast, range 8+R circle, every ~3.1s for ~30s
}

public enum SID : uint
{
    SixFulmsUnder = 567, // sinking in a whirlpool, stacks, KO at the bottom
}

public enum IconID : uint
{
    DustToDust = 22, // player
}

class DesertStorm(BossModule module) : Components.StandardAOEs(module, AID.DesertStorm, new AOEShapeRect(41.35f, 2));
class SandSphere(BossModule module) : Components.Voidzone(module, 9, (uint)OID.SandSphere);
class Whirlpool(BossModule module) : Components.Voidzone(module, 12.5f, (uint)OID.Whirlpool);
class DustToDust(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.DustToDust, AID.DustToDust, 9, 2.5f)
{
    public override void Update()
    {
        Spreads.RemoveAll(s => s.Activation.AddSeconds(1.5f) < WorldState.CurrentTime);
    }
}

class Sandblast(BossModule module) : Components.Cleave(module, AID.Sandblast, new AOEShapeCone(10, 45.Degrees()));
class RuinsCrawler(BossModule module) : Components.Adds(module, (uint)OID.RuinsCrawler, 1);

class Core(BossModule module) : BossComponent(module)
{
    private uint _coreOID;

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if (actor == Module.PrimaryActor)
            _coreOID = id switch
            {
                0x0E64 => (uint)OID.ArmOfTheAdjudicator,
                0x0E65 => (uint)OID.HeadOfTheAdjudicator,
                0x0E66 => (uint)OID.TailOfTheAdjudicator,
                _ => _coreOID
            };
    }

    public override void OnIsDeadChanged(Actor actor)
    {
        if (actor == Module.PrimaryActor && actor.IsDead)
            _coreOID = 0;
    }

    private Actor? CorePart => _coreOID == 0 ? null : Module.Enemies(_coreOID).FirstOrDefault(a => a.IsTargetable && !a.IsDead);

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (CorePart is { } core)
            hints.Add($"Core: attack the {core.Name}");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (CorePart is not { } core)
            return;
        foreach (var e in hints.PotentialTargets)
            if (e.Actor.OID is (uint)OID.Boss or (uint)OID.HeadOfTheAdjudicator or (uint)OID.ArmOfTheAdjudicator or (uint)OID.TailOfTheAdjudicator)
                e.Priority = e.Actor == core ? 1 : AIHints.Enemy.PriorityPointless;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (CorePart is { } core)
            Arena.AddCircle(core.Position, 1.5f, ArenaColor.Danger);
    }
}

class D281DamagedAdjudicatorStates : StateMachineBuilder
{
    public D281DamagedAdjudicatorStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Core>()
            .ActivateOnEnter<RuinsCrawler>()
            .ActivateOnEnter<DesertStorm>()
            .ActivateOnEnter<SandSphere>()
            .ActivateOnEnter<Whirlpool>()
            .ActivateOnEnter<DustToDust>()
            .ActivateOnEnter<Sandblast>()
            .Raw.Update = () => module.PrimaryActor.IsDestroyed;
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 26, NameID = 3065)]
public class D281DamagedAdjudicator(ModuleInit init) : BossModule(init, new(-44.6f, -0.5f), new ArenaBoundsCircle(19.8f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.HeadOfTheAdjudicator), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.ArmOfTheAdjudicator), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.TailOfTheAdjudicator), ArenaColor.Enemy);
    }
}
