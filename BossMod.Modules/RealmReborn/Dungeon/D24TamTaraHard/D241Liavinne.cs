namespace BossMod.RealmReborn.Dungeon.D24TamTaraHard.D241Liavinne;

public enum OID : uint
{
    Boss = 0xBEA, // R0.500, x1
    BestMan = 0xBE8, // R0.500, x20
    BestMan1 = 0xBE9, // R0.500, x3
}

public enum AID : uint
{
    AutoAttack = 872, // BestMan->player, no cast, single-target
    AutoAttack1 = 873, // Boss->player, no cast, single-target
    QuickNock = 2389, // Boss->player, no cast, range 8+R ?-degree cone
    Inhumanity = 2390, // Boss->player, no cast, single-target
    RottingArrow = 2391, // Boss->player, no cast, range 10 circle
    Tantrum = 2393, // Boss->self, 2.5s cast, range 60+R circle
    SpontaneousCombustion = 2394, // BestMan->self, no cast, range 60+R circle
}

public enum IconID : uint
{
    RottingArrow = 189, // player
}

class Tantrum(BossModule module) : Components.RaidwideCast(module, AID.Tantrum);

class BestMen(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in Module.Enemies(OID.BestMan).Concat(Module.Enemies(OID.BestMan1)))
            hints.SetPriority(e, AIHints.Enemy.PriorityForbidden);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        Arena.Actors(Module.Enemies(OID.BestMan), ArenaColor.Object);
        Arena.Actors(Module.Enemies(OID.BestMan1), ArenaColor.Object);
    }
}

class RottingArrow(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.RottingArrow, AID.RottingArrow, 10, 4.4f)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (!IsSpreadTarget(actor))
            return;
        var horde = Module.Enemies(OID.BestMan).Concat(Module.Enemies(OID.BestMan1)).Where(e => !e.IsDead).ToList();
        if (horde.Count == 0)
            return;
        var center = new WPos(horde.Average(e => e.Position.X), horde.Average(e => e.Position.Z));
        hints.GoalZones.Add(AIHints.GoalSingleTarget(center, 4, 2));
    }
}

class D241LiavinneStates : StateMachineBuilder
{
    public D241LiavinneStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BestMen>()
            .ActivateOnEnter<RottingArrow>()
            .ActivateOnEnter<Tantrum>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 24, NameID = 2852)]
public class D241Liavinne(ModuleInit init) : BossModule(init, new(33.4f, 90.7f), new ArenaBoundsRect(19.7f, 19.7f, 38.7f.Degrees(), 27.9f));
