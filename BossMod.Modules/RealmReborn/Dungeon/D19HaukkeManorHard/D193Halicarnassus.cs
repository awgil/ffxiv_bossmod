namespace BossMod.RealmReborn.Dungeon.D19HaukkeManorHard.D193Halicarnassus;

public enum OID : uint
{
    Boss = 0x973, // R2.000, x1
    ManorSentry = 0x976, // R1.350, x1, first add
    ManorMaidservant = 0x975, // R1.000, x2, second wave
    LadyAmandine = 0x974, // R1.800, x1, third wave
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/ManorMaidservant->player, no cast, single-target
    VoidFireII = 1714, // Boss->location, 2.5s cast, range 5 circle
    VoidThunderIII = 1715, // Boss->player, 2.5s cast, single-target
    DarkMist = 1716, // Boss->self, 3.0s cast, range 8+R circle
    VoidFireIV = 1717, // Boss->location, 3.5s cast, range 10 circle
    VoidThunderIV = 1718, // Boss->player, 3.5s cast, single-target
    BeguilingMist = 1719, // Boss->self, 3.2s cast, range 50+R circle, charm, at ~15%
    BloodRain = 1720, // Boss->location, 2.5s cast, range 100 circle, hurts more the more HP the absorbed add had
    FatalAllure = 1762, // Boss->add, 2.0s cast, single-target, starts the absorb
    BloodSword = 1610, // Boss->add, no cast, single-target, the absorb itself
    Stone = 970, // ManorSentry->player, 1.0s cast, single-target
    Stoneskin = 1008, // ManorSentry->Boss, 2.5s cast, single-target
    VoidFireIII = 854, // ManorMaidservant->player, 3.0s cast, range 5 circle
    Fire = 966, // LadyAmandine->player, 1.0s cast, single-target
    DarkMistAmandine = 1724, // LadyAmandine->self, 3.0s cast, range 8+R circle
    VoidThunderIIIAmandine = 1842, // LadyAmandine->player, 4.0s cast, single-target
}

class VoidFireII(BossModule module) : Components.StandardAOEs(module, AID.VoidFireII, 5);
class VoidThunderIII(BossModule module) : Components.SingleTargetCast(module, AID.VoidThunderIII);
class DarkMist(BossModule module) : Components.StandardAOEs(module, AID.DarkMist, 10);
class VoidFireIV(BossModule module) : Components.StandardAOEs(module, AID.VoidFireIV, 10);
class VoidThunderIV(BossModule module) : Components.SingleTargetCast(module, AID.VoidThunderIV);
class BeguilingMist(BossModule module) : Components.RaidwideCast(module, AID.BeguilingMist, "Charm: kill her before the third Beguiling Mist");
class BloodRain(BossModule module) : Components.RaidwideCast(module, AID.BloodRain);
class Stoneskin(BossModule module) : Components.CastInterruptHint(module, AID.Stoneskin);
class VoidFireIII(BossModule module) : Components.SpreadFromCastTargets(module, AID.VoidFireIII, 5);
class DarkMistAmandine(BossModule module) : Components.StandardAOEs(module, AID.DarkMistAmandine, 9.8f);
class VoidThunderIIIAmandine(BossModule module) : Components.SingleTargetCast(module, AID.VoidThunderIIIAmandine);

class AbsorbAdds(BossModule module) : BossComponent(module)
{
    private static readonly uint[] _oids = [(uint)OID.ManorSentry, (uint)OID.ManorMaidservant, (uint)OID.LadyAmandine];

    private IEnumerable<Actor> Active => _oids.SelectMany(Module.Enemies).Where(a => a.IsTargetable && !a.IsDead);
    private static bool Empty(Actor a) => a.HPMP.CurHP <= 1;

    public override void AddGlobalHints(GlobalHints hints)
    {
        var adds = Active.Where(a => !Empty(a)).ToList();
        if (adds.Count > 1)
            hints.Add($"Bring one {adds[0].Name} to 0 HP first, then the other");
        else if (adds.Count == 1)
            hints.Add($"Burn {adds[0].Name} before she absorbs it!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var focus = Active.Where(a => !Empty(a)).MinBy(a => a.HPMP.CurHP);
        foreach (var a in Active)
            hints.SetPriority(a, Empty(a) ? AIHints.Enemy.PriorityPointless : a == focus ? 2 : 1);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var a in Active)
            Arena.Actor(a, Empty(a) ? ArenaColor.Object : ArenaColor.Enemy);
    }
}

class D193HalicarnassusStates : StateMachineBuilder
{
    public D193HalicarnassusStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<AbsorbAdds>()
            .ActivateOnEnter<VoidFireII>()
            .ActivateOnEnter<VoidThunderIII>()
            .ActivateOnEnter<DarkMist>()
            .ActivateOnEnter<VoidFireIV>()
            .ActivateOnEnter<VoidThunderIV>()
            .ActivateOnEnter<BeguilingMist>()
            .ActivateOnEnter<BloodRain>()
            .ActivateOnEnter<Stoneskin>()
            .ActivateOnEnter<VoidFireIII>()
            .ActivateOnEnter<DarkMistAmandine>()
            .ActivateOnEnter<VoidThunderIIIAmandine>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 19, NameID = 2346)]
public class D193Halicarnassus(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(0.5f, 0f);
    private static readonly ArenaBoundsCustom ArenaShape = new(32, new([new RelPolygonWithHoles([new(-24.25f, -14.06f), new(-17.16f, -13.3f), new(-16.18f, -19.75f), new(-13.86f, -19.75f), new(-13.61f, -18.75f), new(-11.39f, -18.75f), new(-11.14f, -19.75f), new(-8.89f, -19.75f), new(-8.64f, -19f), new(-6.55f, -19f), new(-6.29f, -16.67f), new(-3.99f, -16.25f), new(-2.96f, -16.42f), new(-2.7f, -19.07f), new(-0.32f, -18.73f), new(0.73f, -18.03f), new(0.96f, -15.27f), new(6.05f, -15.49f), new(6.24f, -15.68f), new(5.97f, -19.75f), new(10.14f, -19.75f), new(10.39f, -18.75f), new(12.61f, -18.75f), new(12.86f, -19.75f), new(15.45f, -19.75f), new(15.94f, -15.03f), new(22.5f, -15.54f), new(22.5f, -13.35f), new(23.21f, -13.12f), new(23.5f, -10.78f), new(23.5f, 0.01f), new(23.25f, 6.02f), new(23.25f, 11.79f), new(23.77f, 12.31f), new(23.52f, 14.82f), new(24.27f, 15.56f), new(23.95f, 18.75f), new(22.39f, 18.75f), new(22.14f, 19.75f), new(12.86f, 19.75f), new(12.61f, 18.78f), new(9.25f, 19.04f), new(9.25f, 16.92f), new(2f, 16.52f), new(2f, 19.65f), new(1.23f, 19.83f), new(0.69f, 18.75f), new(-1.61f, 18.75f), new(-1.86f, 19.75f), new(-5.19f, 19.75f), new(-5.7f, 15.5f), new(-10.75f, 15.56f), new(-10.75f, 18.75f), new(-13.61f, 18.75f), new(-13.86f, 19.75f), new(-23.14f, 19.75f), new(-23.42f, 18.63f), new(-24.25f, 18.36f)])]));
}
