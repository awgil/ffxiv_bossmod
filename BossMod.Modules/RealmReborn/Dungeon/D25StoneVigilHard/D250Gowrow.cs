namespace BossMod.RealmReborn.Dungeon.D25StoneVigilHard.D250Gowrow;

public enum OID : uint
{
    Boss = 0xBA9, // R7.000, Gowrow, untargetable, outside the hallway wall in one of three spots; a new actor each rise
    Cannon = 0xBAA, // R3.700, x3, the three cannons along the wall (no actions)
    DragonflyHunter = 0xBA1, // R0.800, 5 per knockdown
    WatchWyvern = 0xBA8, // R3.600, with the third wave
    BerthaNorth = 0x1E9254, // EventObj at (31.9, -151.6), for his north spot (z -157.8)
    BerthaMiddle = 0x1E9255, // EventObj at (34.3, -143.9), for his middle spot (z -145.3)
    BerthaSouth = 0x1E9256, // EventObj at (31.7, -136.3), for his south spot (z -131.4)
}

public enum AID : uint
{
    Iceball = 2223, // Boss->player, no cast, single-target, about every 5s while he's up
}

class Bertha(BossModule module) : BossComponent(module)
{
    private readonly HashSet<ulong> _rises = [];
    private bool _lit;
    private bool _fired;

    public int Rises => _rises.Count;
    private Actor? Up => Module.Enemies(OID.Boss).FirstOrDefault(g => !g.IsDestroyed);
    private IEnumerable<Actor> All => Module.Enemies(OID.BerthaNorth).Concat(Module.Enemies(OID.BerthaMiddle)).Concat(Module.Enemies(OID.BerthaSouth));
    private Actor? Correct => Up is { } g && !_fired ? All.MinBy(b => MathF.Abs(b.Position.Z - g.Position.Z)) : null;
    private Actor? Ready => Correct is { IsTargetable: true } b ? b : null;

    public override void Update()
    {
        if (Up is { } g && _rises.Add(g.InstanceID))
            _fired = _lit = false;
        var ready = Ready != null;
        _fired |= _lit && !ready;
        _lit = ready;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Correct != null)
            hints.Add(Ready != null ? "Fire the Bertha level with Gowrow (interact)" : "Gowrow is up: the Bertha level with him lights up soon");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Ready is not { } b || actor.IsDead || !Arena.InBounds(actor.Position))
            return;
        var busy = WorldState.Actors.Any(e => e.Type == ActorType.Enemy && e.IsTargetable && !e.IsDead && e.InCombat && e.Position.InCircle(actor.Position, 20));
        if (!busy || actor.Position.InCircle(b.Position, 6))
            hints.InteractWithTarget = b;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var correct = Correct;
        foreach (var b in All)
            Arena.Actor(b, b == correct ? ArenaColor.Safe : ArenaColor.Object, true);
    }
}

class D250GowrowStates : StateMachineBuilder
{
    public D250GowrowStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Bertha>()
            .Raw.Update = () => Module.FindComponent<Bertha>()?.Rises >= 3 && !Module.Enemies(OID.Boss).Any(g => !g.IsDestroyed)
                && Module.Enemies(OID.DragonflyHunter).Concat(Module.Enemies(OID.WatchWyvern)).All(a => a.IsDeadOrDestroyed);
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 25, NameID = 2780)]
public class D250Gowrow(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(22.9f, -143.7f);
    private static readonly ArenaBoundsCustom ArenaShape = new(34, new([new RelPolygonWithHoles([new(-3.92f, 31.72f), new(-4.4f, 30.55f), new(-4.4f, 16.64f), new(-3.9f, 16.39f), new(-4.45f, 12.42f), new(-3.9f, 12.14f), new(-3.9f, 10.59f), new(-3.15f, 10.34f), new(-3.46f, 9.2f), new(-4.11f, 9.2f), new(-5.05f, 10.76f), new(-8.86f, 6.95f), new(-9.32f, 4.86f), new(-10.4f, 4.59f), new(-10.4f, 3.4f), new(-12.65f, 3.15f), new(-12.65f, -3.66f), new(-10f, -3.14f), new(-9.72f, -4.11f), new(-11.34f, -5.32f), new(-9.4f, -5.71f), new(-9.4f, -6.76f), new(-5.35f, -10.81f), new(-4.4f, -9.55f), new(-3.67f, -9.55f), new(-3.08f, -10.43f), new(-3.9f, -11.05f), new(-3.9f, -12.74f), new(-4.4f, -12.99f), new(-4.4f, -15.2f), new(-3.9f, -15.95f), new(-3.9f, -16.99f), new(-4.4f, -17.24f), new(-4.4f, -31.41f), new(-3.65f, -31.65f), new(6.06f, -31.56f), new(5.85f, -21.54f), new(6.09f, -11.18f), new(6.86f, -9.83f), new(8.53f, -10.08f), new(11.3f, -7.31f), new(11.77f, -5.63f), new(12.6f, -5.07f), new(12.6f, 4.22f), new(11.81f, 4.74f), new(11.57f, 6.68f), new(7.96f, 10.29f), new(7.26f, 8.9f), new(6.09f, 8.73f), new(5.46f, 9.68f), new(6.08f, 10.5f), new(6.35f, 12.43f), new(6.1f, 31.63f)])]));

    protected override bool CheckPull() => !PrimaryActor.IsDestroyed;

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actors(Enemies(OID.Boss).Where(g => !g.IsDestroyed), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.DragonflyHunter).Concat(Enemies(OID.WatchWyvern)), ArenaColor.Enemy);
    }
}
