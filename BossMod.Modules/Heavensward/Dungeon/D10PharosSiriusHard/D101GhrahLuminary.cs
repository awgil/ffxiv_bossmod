namespace BossMod.Heavensward.Dungeon.D10PharosSiriusHard.D101GhrahLuminary;

public enum OID : uint
{
    Boss = 0x143C,
    CorruptionTargeting = 0x143A,
    CorruptionTransformed = 0x143B,
    CorruptionSpider = 0x143D,
    CorruptionRaptor = 0x143E,
    SiriusScreamer = 0x1440,
    Spider = 0x143F,
    Helper = 0xD25,
    PoisonPuddle = 0x1E9E17
}

public enum AID : uint
{
    AutoAttack = 870,

    VorpalBlade = 5307,
    VorpalBladeAdd = 5312,
    LuminousLancetVisual = 5308,
    LuminousLancet = 5309,
    DamnationDive = 5310,
    Targeting = 5305,
    AethericMimicry = 5306,
    LuminousLaceration = 5311
}

public enum SID : uint
{
    Prey = 958,
    VulnerabilityUp = 714
}

public enum TetherID : uint
{
    Corruption = 16,
    Targeting = 45
}

class VorpalBlade(BossModule module) : Components.Cleave(module, AID.VorpalBlade, new AOEShapeCone(8.3f, 60f.Degrees()));
class VorpalBladeAdd(BossModule module) : Components.StandardAOEs(module, AID.VorpalBladeAdd, new AOEShapeCone(7f, 60f.Degrees()));
class LuminousLancet(BossModule module) : Components.StandardAOEs(module, AID.LuminousLancet, 6f);
class DamnationDive(BossModule module) : Components.StandardAOEs(module, AID.DamnationDive, new AOEShapeRect(7f, 2f));
class CorruptionTransformed(BossModule module) : Components.Adds(module, (uint)OID.CorruptionTransformed, 3);
class CorruptionAdds(BossModule module) : Components.AddsMulti(module, [(uint)OID.CorruptionSpider, (uint)OID.CorruptionRaptor], 2);

class PoisonPuddle(BossModule module) : Components.Voidzone(module, 4.5f, OID.PoisonPuddle, a => a.EventState == 7);

class Prey(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _screamers = module.Enemies(OID.SiriusScreamer);
    private readonly IReadOnlyList<Actor> _spiders = module.Enemies(OID.Spider);
    private readonly Dictionary<ulong, ulong> _tethers = [];

    private bool IsAlreadyTargeted(Actor mob) => mob.FindStatus(SID.Prey) != null || _tethers.ContainsValue(mob.InstanceID);
    private IEnumerable<Actor> FreeMobs => _screamers.Concat(_spiders).Where(m => !m.IsDead && !IsAlreadyTargeted(m));
    private Actor? BestMob(Actor actor) => FreeMobs.MinBy(m => (m.Position - actor.Position).Length() + ((OID)m.OID == OID.Spider ? 12 : 0));

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Targeting)
            _tethers[source.InstanceID] = tether.Target;
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Targeting)
            _tethers.Remove(source.InstanceID);
    }

    public override void OnActorDestroyed(Actor actor) => _tethers.Remove(actor.InstanceID);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.FindStatus(SID.Prey) != null)
            hints.Add("Pass Prey to a Screamer, spiders leave poison!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.FindStatus(SID.Prey) != null && BestMob(actor) is Actor mob)
            hints.GoalZones.Add(AIHints.GoalSingleTarget(mob.Position, 1.5f, 10));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (pc.FindStatus(SID.Prey) == null)
            return;
        foreach (var m in FreeMobs)
        {
            var color = (OID)m.OID == OID.Spider ? ArenaColor.Object : ArenaColor.Safe;
            Arena.Actor(m, color, true);
            Arena.AddCircle(m.Position, m.HitboxRadius + 0.5f, color);
        }
    }
}

class D101GhrahLuminaryStates : StateMachineBuilder
{
    public D101GhrahLuminaryStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<VorpalBlade>()
            .ActivateOnEnter<VorpalBladeAdd>()
            .ActivateOnEnter<LuminousLancet>()
            .ActivateOnEnter<DamnationDive>()
            .ActivateOnEnter<CorruptionTransformed>()
            .ActivateOnEnter<CorruptionAdds>()
            .ActivateOnEnter<PoisonPuddle>()
            .ActivateOnEnter<Prey>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 40, NameID = 4567)]
public class D101GhrahLuminary(ModuleInit init) : BossModule(init, default, new ArenaBoundsCircle(19.7f));
