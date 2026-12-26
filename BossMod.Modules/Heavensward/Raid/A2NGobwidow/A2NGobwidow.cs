namespace BossMod.Heavensward.Raid.A2NGobwidow;

public enum OID : uint
{
    Boss = 0x1E9886, // R0.500, x1, EventObj type, Gobwalker boarding spot, only exists in this duty (stays for the whole fight)
    CentreMarker = 0x1E9C59, // R2.000, x1, EventObj type, shared with other Alexander floors (A5N), so not the primary
    GobwalkerMount = 0x11AD, // R2.240, x2, the two parked Gobwalkers, despawn when a player boards one
    Actor1e9837 = 0x1E9837, // R2.000, x2, EventObj type
    SteamSpoutingContraption = 0x1E99B3, // R2.000, x1, EventObj type
    Actor1e99b4 = 0x1E99B4, // R2.000, x1, EventObj type
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x2, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x1, EventObj type
    MagitekGobwalkerGVII1 = 0x1E99E2, // R0.500, x1, EventObj type
    Exit = 0x1E9941, // R2.000, x1, EventObj type
    Exit1 = 0x1E850B, // R0.500, x1, EventObj type
    GordianSoldier = 0xF13, // R0.700, x2 (spawn during fight)
    GordianSniper = 0xF12, // R1.050, x0 (spawn during fight)
    GordianHardhelm = 0xF10, // R1.400, x0 (spawn during fight)
    GordianHardmind = 0xF11, // R1.400, x0 (spawn during fight)
    JagdDoll = 0xF16, // R2.000, x0 (spawn during fight)
    Gobwalker = 0xF15, // R2.240, x0 (spawn during fight)
    KingGobtank = 0xF18, // R4.000, x0 (spawn during fight)
    Bomb = 0xF19, // R0.800, x0 (spawn during fight)
    Gobwidow = 0xF17, // R9.600, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack1 = 870, // GordianSoldier/GordianHardhelm/GordianHardmind->player, no cast, single-target
    GoblinRush = 4047, // GordianSoldier->player, no cast, single-target
    SniperShot = 4046, // GordianSniper->player, 1.0s cast, single-target
    Brainshaker = 5071, // GordianHardhelm/GordianHardmind->player, no cast, single-target
    Blitzstrahl = 4911, // JagdDoll->location, 3.0s cast, range 4 circle
    BrainhurtBreakblock = 4903, // GordianHardmind->self, no cast, range 20 ???
    AutoAttack2 = 871, // JagdDoll->player, no cast, single-target
    Kaltstrahl = 4909, // JagdDoll->self, no cast, range 6+R ?-degree cone
    SnapcannonGobwalker = 4049, // Gobwalker->player, no cast, single-target
    Meltyspume = 4908, // Gobwalker->player, no cast, single-target
    CarpetBomb = 4058, // KingGobtank->self, no cast, single-target
    SnapcannonGobwidow = 4055, // Gobwidow->player, no cast, single-target
    Bangyzoom = 4912, // Gobwidow->self, 2.0s cast, range 20 ???
    Explosion = 4060, // Bomb->self, no cast, range 24 circle
    BodyhurtBreakblock = 4902, // GordianHardhelm->self, no cast, range 20 ???
    Heavydoom = 4907, // Gobwalker->player, 2.0s cast, single-target
    Gobbieboom = 4905, // GordianSoldier->self, no cast, range 30+R circle, a Charged soldier's death blast, hits the whole party

    PilotHeavydoom = 4913, // player->enemy, Heavy
    Cracklyplume = 4914, // player->self, range 10 cone, damage only in Normal (no stun seen)
    PilotMeltyspume = 4915, // player->enemy
    Stickyloom = 4916, // player->enemy, pulls the target into melee range, used to drag bombs
    Recharge = 4917, // player->enemy, 2.0s cast, range 3, "saps a target of its electrical charge": +1500 EP, only on a Boomtype Gobwalker with Severe Damage
}
public enum SID : uint
{
    HealingPotencyDown = 933, // GordianHardhelm/GordianHardmind->player, extra=0x0
    MagicVulnerabilityDown = 812, // GordianHardmind->GordianHardmind/GordianSoldier/JagdDoll/GordianHardhelm, extra=0x0
    VulnerabilityUp = 714, // Gobwalker->player, extra=0x1/0x2
    SevereDamage = 713, // none->Gobwalker, extra=0x0
    FireResistanceDown = 670, // Bomb->player, extra=0x1/0x2
    PhysicalVulnerabilityDown = 899, // GordianHardhelm->GordianHardhelm/GordianSoldier/Gobwidow/JagdDoll, extra=0x0
    Heavy = 240, // Gobwalker->player, extra=0x50
    Charge = 710, // Gobwidow->GordianSoldier, extra=0x0
}

class Kaltstrahl(BossModule module) : Components.Cleave(module, AID.Kaltstrahl, new AOEShapeCone(8f, 45f.Degrees()), (uint)OID.JagdDoll);
class Blitzstrahl(BossModule module) : Components.StandardAOEs(module, AID.Blitzstrahl, 4f);
class Bangyzoom(BossModule module) : Components.CastHint(module, AID.Bangyzoom, "Buffs nearby soldiers");

class Explosion(BossModule module) : Components.GenericAOEs(module, AID.Explosion)
{
    private static readonly AOEShapeCircle _shape = new(24f);
    private readonly List<(Actor Bomb, DateTime Spawn, DateTime Fuse)> _bombs = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var b in _bombs)
        {
            var lit = b.Fuse != default || WorldState.CurrentTime >= b.Spawn.AddSeconds(9d);
            var activation = b.Fuse != default ? b.Fuse.AddSeconds(4d) : b.Spawn.AddSeconds(14d);
            yield return new(_shape, b.Bomb.Position, default, activation, lit ? ArenaColor.Danger : ArenaColor.AOE, lit);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.Bomb)
            _bombs.Add((actor, WorldState.CurrentTime, default));
    }

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if (actor.OID != (uint)OID.Bomb || animState1 != 1)
            return;
        var i = _bombs.FindIndex(b => b.Bomb == actor);
        if (i >= 0)
            _bombs[i] = _bombs[i] with { Fuse = WorldState.CurrentTime };
        else
            _bombs.Add((actor, WorldState.CurrentTime, WorldState.CurrentTime));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Explosion)
        {
            ++NumCasts;
            Remove(caster);
        }
    }

    public override void OnActorDestroyed(Actor actor) => Remove(actor);

    private void Remove(Actor actor) => _bombs.RemoveAll(b => b.Bomb == actor);
}

class Gobbieboom(BossModule module) : BossComponent(module)
{
    private IEnumerable<Actor> Charged() => Module.Enemies(OID.GordianSoldier).Where(a => !a.IsDead && a.FindStatus(SID.Charge) != null);

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Charged().Any())
            hints.Add("Charged soldier: raidwide when it dies");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var a in Charged())
            if (a.HPRatio < 0.15f)
                hints.AddPredictedDamage(Raid.WithSlot().Mask(), WorldState.FutureTime(3f), AIHints.PredictedDamageType.Raidwide);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc) => Arena.Actors(Charged(), ArenaColor.Danger);
}

class GobwalkerPilot(BossModule module) : BossComponent(module)
{
    private const float StickyRange = 14.5f;
    private const float WalkWhileCloser = 12.5f;
    public const uint Mount = 61;
    private static readonly WPos[] Corners = [new(-25.6f, -91.6f), new(25.6f, -91.6f), new(-25.6f, -58.4f), new(25.6f, -58.4f)];
    private const float DoneRadius = 5f;
    private readonly Dictionary<ulong, WPos> _bombCorner = [];
    private static readonly uint[] Goblins = [(uint)OID.GordianSoldier, (uint)OID.GordianSniper, (uint)OID.GordianHardhelm, (uint)OID.GordianHardmind];

    private static void Press(AIHints hints, AID aid, Actor target, Actor actor, Angle? facing = null)
    {
        var id = ActionID.MakeSpell(aid);
        if (ActionDefinitions.Instance[id] == null)
            ActionDefinitions.Instance.RegisterSpell(id);
        hints.ActionsToExecute.Push(id, target, ActionQueue.Priority.High, facingAngle: facing);
    }

    private WPos BombCorner(Actor pilot)
    {
        var party = Raid.WithoutSlot().Where(p => p != pilot && p.MountId != Mount && !p.IsDead).ToList();
        return party.Count == 0 ? Corners[0] : Corners.MaxBy(c => party.Min(p => (p.Position - c).LengthSq()));
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.MountId != Mount)
            return;

        foreach (var id in _bombCorner.Keys.Where(id => WorldState.Actors.Find(id) is not { IsDead: false }).ToList())
            _bombCorner.Remove(id);
        foreach (var b in Module.Enemies(OID.Bomb).Where(b => !b.IsDead && !_bombCorner.ContainsKey(b.InstanceID)))
            if (Corners.FirstOrDefault(c => b.Position.InCircle(c, DoneRadius)) is var home && home != default)
                _bombCorner[b.InstanceID] = home;
        var bomb = Module.Enemies(OID.Bomb).Where(b => !b.IsDead && !(_bombCorner.TryGetValue(b.InstanceID, out var c) && b.Position.InCircle(c, DoneRadius))).MinBy(b => (b.Position - actor.Position).LengthSq());
        if (bomb != null)
        {
            if (!_bombCorner.TryGetValue(bomb.InstanceID, out var corner))
                _bombCorner[bomb.InstanceID] = corner = BombCorner(actor);
            var dist = (bomb.Position - actor.Position).Length();
            if (dist is <= StickyRange and > 4f)
                Press(hints, AID.Stickyloom, bomb, actor);
            if (dist <= WalkWhileCloser)
                hints.GoalZones.Add(AIHints.GoalSingleTarget(corner, 2f, 2f));
            else if (dist <= StickyRange)
                hints.GoalZones.Add(AIHints.GoalSingleTarget(actor.Position, 1f, 2f));
            else
                hints.GoalZones.Add(AIHints.GoalSingleTarget(bomb.Position, WalkWhileCloser, 2f));
            return;
        }

        var ep = actor.HPMP.CurMP;
        if (ep < 1500 && Module.Enemies(OID.Gobwalker).Where(g => !g.IsDead && g.IsTargetable && (g.HPRatio <= 0.25f || g.FindStatus(SID.SevereDamage) != null)).MinBy(g => (g.Position - actor.Position).LengthSq()) is { } drained)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(drained.Position, 2.5f + drained.HitboxRadius, 3f));
            if (drained.Position.InCircle(actor.Position, 3f + drained.HitboxRadius) && (drained.HPRatio <= 0.2f || drained.FindStatus(SID.SevereDamage) != null))
                Press(hints, AID.Recharge, drained, actor);
            return;
        }

        var goblins = Goblins.SelectMany(Module.Enemies).Where(g => !g.IsDead && g.Position.InCircle(actor.Position, 9f + g.HitboxRadius)).ToList();
        if (goblins.Count >= 2 && ep >= 1500)
        {
            var aim = goblins.MaxBy(g => goblins.Count(o => o.Position.InCone(actor.Position, Angle.FromDirection(g.Position - actor.Position), 45f.Degrees())))!;
            Press(hints, AID.Cracklyplume, actor, actor, Angle.FromDirection(aim.Position - actor.Position));
        }

        var target = WorldState.Actors.Find(actor.TargetID);
        if (target != null && target.IsTargetable && !target.IsAlly && target.OID != (uint)OID.Bomb)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(target.Position, 8f + target.HitboxRadius, 1f));
            if (ep >= 100 && target.Position.InCircle(actor.Position, 9.5f + target.HitboxRadius))
                Press(hints, AID.PilotMeltyspume, target, actor);
        }
    }
}

class Heavydoom(BossModule module) : Components.SingleTargetCast(module, AID.Heavydoom);

class A2NGobwidowStates : StateMachineBuilder
{
    public A2NGobwidowStates(BossModule module) : base(module)
    {
        SimplePhase(0, id => SimpleState(id, 10000f, "Enrage"), "Fight")
            .ActivateOnEnter<Heavydoom>()
            .ActivateOnEnter<Kaltstrahl>()
            .ActivateOnEnter<Blitzstrahl>()
            .ActivateOnEnter<Bangyzoom>()
            .ActivateOnEnter<Explosion>()
            .ActivateOnEnter<Gobbieboom>()
            .ActivateOnEnter<GobwalkerPilot>()
            .Raw.Update = () => Module.PrimaryActor.IsDestroyed || Module.Enemies(OID.Exit1).Any(e => e.IsTargetable);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 113, NameID = 3758)]
public class A2NGobwidow(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos ArenaCenter = new(0f, -75f);
    private static readonly WDir[] vertices = [new(-23.8f, -20.5f), new(23.8f, -20.5f), new(29.5f, -14.8f), new(29.5f, 14.8f), new(23.8f, 20.5f), new(-23.8f, 20.5f), new(-29.5f, 14.8f), new(-29.5f, -14.8f)];
    private static readonly ArenaBoundsCustom arena = new(33f, new RelSimplifiedComplexPolygon([.. vertices]));
    public static readonly uint[] Waves = [(uint)OID.GordianSoldier, (uint)OID.GordianSniper, (uint)OID.GordianHardhelm, (uint)OID.GordianHardmind, (uint)OID.Gobwalker, (uint)OID.JagdDoll, (uint)OID.Gobwidow];

    protected override bool CheckPull() => Waves.SelectMany(Enemies).Any(a => a.InCombat);

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = e.Actor.OID switch
            {
                (uint)OID.GordianHardhelm or (uint)OID.GordianHardmind => 5,
                (uint)OID.Gobwalker => e.Actor.FindStatus(SID.SevereDamage) != null ? 1 : 4,
                (uint)OID.JagdDoll => 3,
                (uint)OID.GordianSniper or (uint)OID.GordianSoldier => 2,
                (uint)OID.Gobwidow => 1,
                (uint)OID.Bomb => AIHints.Enemy.PriorityUndesirable,
                _ => e.Priority
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actors(Waves.SelectMany(Enemies), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.Bomb), ArenaColor.Object);
    }
}
