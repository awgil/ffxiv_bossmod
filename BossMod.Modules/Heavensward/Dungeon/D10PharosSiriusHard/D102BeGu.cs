namespace BossMod.Heavensward.Dungeon.D10PharosSiriusHard.D102BeGu;

public enum OID : uint
{
    Boss = 0x1441,
    CorruptedGel = 0x1445,
    Furnaceman = 0x1444,
    AlchemyEngine = 0x1443,
    Helper = 0xD25,
    Plume = 0x1E9E23
}

public enum AID : uint
{
    AutoAttack = 872,

    StripMine = 5317,
    Corrupture = 5318,
    Frack = 5319,
    Batter = 5320,
    LooseScrewVisual = 5315,
    LooseScrew = 5400,
    TitansAnger = 5314,
    ShockingCounter = 5338
}

public enum SID : uint
{
    ShockingCounter = 948,
    DamageUp = 443
}

public enum TetherID : uint
{
    CorruptedGel = 17,
    AlchemyEngine = 6
}

class StripMine(BossModule module) : Components.ProximityAOEs(module, AID.StripMine, 15f);
class Corrupture(BossModule module) : Components.RaidwideCast(module, AID.Corrupture);
class Frack(BossModule module) : Components.Cleave(module, AID.Frack, new AOEShapeRect(10, 2))
{
    private DateTime _from;
    private DateTime _to;

    private bool Active => WorldState.CurrentTime >= _from && WorldState.CurrentTime < _to;

    private void Expect(float from, float to)
    {
        _from = WorldState.FutureTime(from);
        _to = WorldState.FutureTime(to);
        NextExpected = WorldState.FutureTime(to - 0.5f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.StripMine:
                Expect(4.7f, 8.5f);
                break;
            case AID.Batter:
                Expect(0, 3.6f);
                break;
            case AID.LooseScrewVisual:
                Expect(3, 6.5f);
                break;
            case AID.Frack:
                _to = WorldState.CurrentTime;
                break;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active)
            base.DrawArenaForeground(pcSlot, pc);
    }
}
class Batter(BossModule module) : Components.StandardAOEs(module, AID.Batter, 7.5f);
class LooseScrew(BossModule module) : Components.SimpleGenericAOE(module, AID.LooseScrew, new AOEShapeRect(50.5f, 3f))
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.LooseScrewVisual)
            Predict(caster.Position, spell.Rotation, Module.CastFinishAt(spell, 0.1f));
    }
}
class TitansAnger(BossModule module) : Components.StandardAOEs(module, AID.TitansAnger, 3f);
class Furnaceman(BossModule module) : Components.Adds(module, (uint)OID.Furnaceman, 2);

class AlchemyEngine(BossModule module) : Components.Adds(module, (uint)OID.AlchemyEngine, 4)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Actors.Any(a => !a.IsDead))
            hints.Add("Destroy the Alchemy Engines to stop his counter!");
    }
}

class ShockingCounter(BossModule module) : BossComponent(module)
{
    private bool Active => Module.PrimaryActor.FindStatus((uint)SID.ShockingCounter) != null;

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Active)
        {
            hints.Add("Don't hit Be Gu, he shocks you back!");
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
        {
            hints.SetPriority(Module.PrimaryActor, AIHints.Enemy.PriorityForbidden);
        }
    }
}

class Plumes(BossModule module) : BossComponent(module)
{
    private readonly IReadOnlyList<Actor> _plumes = module.Enemies(OID.Plume);
    private readonly IReadOnlyList<Actor> _gels = module.Enemies(OID.CorruptedGel);
    private readonly HashSet<ulong> _plugged = [];
    private readonly Dictionary<ulong, ulong> _tethers = [];
    private readonly Dictionary<ulong, DateTime> _killBy = [];
    private const float PlugRadius = 2;

    private IEnumerable<Actor> Open => _plumes.Where(p => p.EventState != 7 && !_plugged.Contains(p.InstanceID));
    private IEnumerable<Actor> ActiveGels => _gels.Where(g => g.IsTargetable && !g.IsDead);
    private Actor? NearestOpen(Actor gel) => Open.MinBy(p => (p.Position - gel.Position).LengthSq());
    private Actor? MyGel(Actor player) => ActiveGels.FirstOrDefault(g => _tethers.TryGetValue(g.InstanceID, out var target) && target == player.InstanceID);
    private bool OutOfTime(Actor gel) => _killBy.TryGetValue(gel.InstanceID, out var by) && WorldState.CurrentTime > by;
    private bool ShouldKill(Actor gel) => NearestOpen(gel) is not { } plume || gel.Position.InCircle(plume.Position, PlugRadius - 0.2f) || OutOfTime(gel);

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.CorruptedGel)
            _killBy[actor.InstanceID] = WorldState.FutureTime(17);
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.Plume && state == 0x00400080)
            _plugged.Add(actor.InstanceID);
    }

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.CorruptedGel)
            _tethers[source.InstanceID] = tether.Target;
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.CorruptedGel)
            _tethers.Remove(source.InstanceID);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Open.Any() && ActiveGels.Any())
            hints.Add("Kill gels on top of the fissures to plug them!");
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (MyGel(actor) is { } gel && !ShouldKill(gel))
            hints.Add("Drag your gel onto a fissure!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var g in ActiveGels)
            hints.SetPriority(g, ShouldKill(g) ? 3 : AIHints.Enemy.PriorityPointless);

        if (MyGel(actor) is { } gel && !OutOfTime(gel) && NearestOpen(gel) is { } plume)
        {
            var toPlume = plume.Position - gel.Position;
            var spot = toPlume.LengthSq() > 1 ? plume.Position + 1.5f * toPlume.Normalized() : plume.Position;
            hints.GoalZones.Add(AIHints.GoalSingleTarget(spot, 1, 5));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var mine = MyGel(pc);
        foreach (var p in Open)
            Arena.AddCircle(p.Position, PlugRadius, mine != null && p == NearestOpen(mine) ? ArenaColor.Safe : ArenaColor.Object);
        foreach (var g in ActiveGels)
        {
            Arena.Actor(g, ShouldKill(g) ? ArenaColor.Enemy : ArenaColor.Object);
            if (_tethers.TryGetValue(g.InstanceID, out var target) && WorldState.Actors.Find(target) is { } player)
                Arena.AddLine(g.Position, player.Position, g == mine ? ArenaColor.Safe : ArenaColor.Object);
        }
    }
}

class D102BeGuStates : StateMachineBuilder
{
    public D102BeGuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<StripMine>()
            .ActivateOnEnter<Corrupture>()
            .ActivateOnEnter<Frack>()
            .ActivateOnEnter<Batter>()
            .ActivateOnEnter<LooseScrew>()
            .ActivateOnEnter<TitansAnger>()
            .ActivateOnEnter<Furnaceman>()
            .ActivateOnEnter<ShockingCounter>()
            .ActivateOnEnter<AlchemyEngine>()
            .ActivateOnEnter<Plumes>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 40, NameID = 4571)]
public class D102BeGu(ModuleInit init) : BossModule(init, new(42.05f, -56.05f), new ArenaBoundsCircle(19.5f));
