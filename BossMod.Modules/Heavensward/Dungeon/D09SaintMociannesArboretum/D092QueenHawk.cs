namespace BossMod.Heavensward.Dungeon.D09SaintMociannesArboretum.D092QueenHawk;

public enum OID : uint
{
    Boss = 0x1432, // R2.4
    KnightHawk = 0x1433, // R1.08
    PoisonVoidzone = 0x1E8FCA, // R0.5
    Helper = 0x1B2
}

public enum AID : uint
{
    AutoAttack = 871, // Boss->player, no cast, single-target

    StingerCell = 5236, // Boss->self, no cast, range 6+R width 5 rect
    SpawnKnights = 5378, // Boss->self, no cast, single-target
    SharpSpindle = 5241, // KnightHawk->player, no cast, single-target
    PheromoneLeak = 5235, // Boss->self, no cast, range 40 circle, raidwides while knights are alive
    Assail = 5238, // Boss->self, 3.0s cast, single-target
    StraightSpindle = 5240, // KnightHawk->self, 2.5s cast, range 50+R width 3 rect
    Apitoxin = 5237, // Boss->location, 3.0s cast, range 6 circle
    Avail = 5233, // Boss->self, 3.0s cast, single-target
    Ally = 5239, // Boss->self, 3.0s cast, single-target
    CrossfireVisual = 5242, // KnightHawk->self, 3.3s cast, single-target
    Crossfire = 5243 // Helper->self, 4.0s cast, range 50+R width 14 rect
}

public enum SID : uint
{
    StoneskinPhysical = 152 // none->Boss, extra=0x0
}

class StingerCell(BossModule module) : Components.Cleave(module, AID.StingerCell, new AOEShapeRect(8.4f, 2.5f), activeWhileCasting: false)
{
    private bool stoneskin;

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.StoneskinPhysical)
        {
            stoneskin = true;
        }
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.StoneskinPhysical)
        {
            stoneskin = false;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (stoneskin)
        {
            base.AddHints(slot, actor, hints);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (stoneskin)
        {
            base.AddAIHints(slot, actor, assignment, hints);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (stoneskin)
        {
            base.DrawArenaForeground(pcSlot, pc);
        }
    }
}

class Apitoxin(BossModule module) : Components.VoidzoneAtCastTarget(module, 6, AID.Apitoxin, OID.PoisonVoidzone, 0.7f, a => a.EventState == 7);
class KnightHawk(BossModule module) : Components.Adds(module, (uint)OID.KnightHawk, 1);

class StraightSpindle(BossModule module) : Components.StandardAOEs(module, AID.StraightSpindle, new AOEShapeRect(51.08f, 1.5f));
class Crossfire(BossModule module) : Components.StandardAOEs(module, AID.Crossfire, new AOEShapeRect(50.5f, 7f));
class StoneskinPhysical(BossModule module) : Components.InvincibleStatus(module, (uint)SID.StoneskinPhysical);

class D092QueenHawkStates : StateMachineBuilder
{
    public D092QueenHawkStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<StingerCell>()
            .ActivateOnEnter<StraightSpindle>()
            .ActivateOnEnter<StoneskinPhysical>()
            .ActivateOnEnter<Crossfire>()
            .ActivateOnEnter<Apitoxin>()
            .ActivateOnEnter<KnightHawk>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 41, NameID = 4656)]
public class D092QueenHawk(ModuleInit init) : BossModule(init, new(-268f, -134f), new ArenaBoundsCircle(19.5f))
{
    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        if (PrimaryActor.FindStatus((uint)SID.StoneskinPhysical) == null)
        {
            Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        }
        Arena.Actors(Enemies((uint)OID.KnightHawk), ArenaColor.Enemy);
    }
}
