namespace BossMod.Heavensward.Raid.A5NRatfinx;

public enum OID : uint
{
    Helper = 0x19A, // R0.500, x12 (Aether Converter, the tower's tether anchor)
    Boss = 0x14E9, // R1.400-5.250, x1
    GlupgloopPuddle = 0x1E958B, // R0.500, x0 (spawn during fight), EventObj type
    Smartbomb = 0x14EA, // R1.600, x0 (spawn during fight)
    Gobbledygroper = 0x14ED, // R3.700, x0 (spawn during fight)
    GlassyEyedCobra = 0x14EF, // R1.200, x0 (spawn during fight)
    Tower = 0x1E9FB5, // R2.000, x1, EventObj type, standing next to it lights both puddles; spawns off (0x00080000), usable from 0x00010002 ~45s in
    VulturePuddle = 0x1E9591, // R0.500, x1, EventObj type, violet, west wall
    SasquatchPuddle = 0x1E9590, // R0.500, x1, EventObj type, red, east wall
}

public enum AID : uint
{
    Guzzle = 5528, // Boss->self, no cast, single-target, grows into the giant
    GuzzleHelper = 5529, // Helper->self, no cast, single-target
    AutoAttackGiant = 5530, // Boss->player, no cast, single-target
    Gobjab = 5525, // Boss->player, no cast, single-target, Headache stack, the 4th is a Concussion
    Gobstraight = 5526, // Boss->self, no cast, range 40+R width 4 rect
    Relaxant = 5531, // Boss->self, no cast, single-target, shrinks back
    RelaxantHelper = 5767, // Helper->self, no cast, single-target
    AutoAttack = 5527, // Boss->player, no cast, single-target
    Glupgloop = 5534, // Boss->location, 3.0s cast, range 8 circle
    BombsAway = 5520, // Boss->self, 2.0s cast, single-target
    BigBurst = 5521, // Smartbomb->self, no cast, range 35 circle
    Boost = 5522, // Boss->self, 6.0s cast, single-target
    Gobswing = 5523, // Boss->self, no cast, range 50 circle, x4, vultures dodge it
    AutoAttackAdd = 870, // Gobbledygroper/GlassyEyedCobra->player, no cast, single-target
    LionsBreath = 5524, // Gobbledygroper->self, no cast, range 6 cone
    SteelScales = 5517, // GlassyEyedCobra->self, 3.0s cast, single-target
    ShockTherapy = 5532, // Boss->self, 3.0s cast, single-target
    ShockTherapyAOE = 5533, // Helper->self, no cast, range 45 circle

    Browbeat = 5475, // sasquatch, knocks the target back about 20y
    Apothecary = 5476, // either form, turns back
    WingCutter = 5477, // vulture, range 6 cone
}

public enum SID : uint
{
    BigbulgeBiggerbrain = 1003, // Boss->Boss, extra=0x27
    Headache = 995, // Boss->player, extra=0x1/0x2/0x3
    Concussion = 996, // Boss->player, extra=0xF43
    BigbulgeGoblixer = 998, // none->player, extra=0x25, sasquatch
    GoblixerOvergulp = 1001, // none->player, extra=0x1/0x2/0x3, one stack per drink
    VulnerabilityUp = 202, // Smartbomb/Boss->player, extra=0x1/0x2/0x3/0x4/0x5
    SwiftkicksGoblixer = 999, // none->player, extra=0x26, vulture
}

public enum IconID : uint
{
    Glupgloop = 23, // player->self
}

public enum TetherID : uint
{
    Tower = 16, // player->Helper
}

class ShockTherapy(BossModule module) : Components.RaidwideCastDelay(module, AID.ShockTherapy, AID.ShockTherapyAOE, 1f);
class Glupgloop(BossModule module) : Components.StandardAOEs(module, AID.Glupgloop, 8f);

class GlupgloopBait(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Glupgloop, null, 8f, 8.1f)
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Glupgloop)
            Spreads.Clear();
    }
}

class GlupgloopPuddle(BossModule module) : Components.Voidzone(module, 8f, OID.GlupgloopPuddle);

class Gobstraight(BossModule module) : Components.GenericBaitAway(module, AID.Gobstraight, damageType: AIHints.PredictedDamageType.Tankbuster)
{
    private DateTime _activation;

    public override void Update()
    {
        CurrentBaits.Clear();
        if (_activation != default && WorldState.Actors.Find(Module.PrimaryActor.TargetID) is var target && target != null)
            CurrentBaits.Add(new(Module.PrimaryActor, target, new AOEShapeRect(40f + Module.PrimaryActor.HitboxRadius, 2f), _activation));
    }

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if (actor == Module.PrimaryActor && modelState == 8)
            _activation = WorldState.FutureTime(5.1f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Gobstraight)
        {
            _activation = default;
            ++NumCasts;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Role == Role.Tank && Module.PrimaryActor.FindStatus(SID.BigbulgeBiggerbrain) != null)
        {
            var tanking = Module.PrimaryActor.TargetID == actor.InstanceID;
            if (tanking && actor.FindStatus(SID.Headache) is ActorStatus headache && headache.Extra >= 3)
                hints.Add("Headache x3: the next Gobjab concusses you, swap tanks!");
            else if (!tanking && Raid.WithoutSlot().Any(p => p.FindStatus(SID.Concussion) != null))
                hints.Add("Provoke and take Gobstraight!");
        }
        base.AddHints(slot, actor, hints);
    }
}

class Gobbledygroper(BossModule module) : Components.Adds(module, (uint)OID.Gobbledygroper);

class Goblixers(BossModule module) : BossComponent(module)
{
    public static readonly WPos TowerPos = new(0f, -190f);
    public static readonly WPos VulturePos = new(-16f, -190f);
    public static readonly WPos SasquatchPos = new(16f, -190f);
    public const float Radius = 4f;
    private const float CornerOffset = 17f;

    public bool PuddlesLit { get; private set; }
    public bool TowerOn { get; private set; }
    public bool BoostPending { get; private set; }
    private bool _boosted;
    private DateTime _boostEnd;

    public static bool IsVulture(Actor a) => a.FindStatus(SID.SwiftkicksGoblixer) != null;
    public static bool IsSasquatch(Actor a) => a.FindStatus(SID.BigbulgeGoblixer) != null;

    private static void EnsureRegistered(AID aid)
    {
        var id = ActionID.MakeSpell(aid);
        if (ActionDefinitions.Instance[id] == null)
            ActionDefinitions.Instance.RegisterSpell(id);
    }

    public IEnumerable<Actor> LiveBombs() => Module.Enemies((uint)OID.Smartbomb).Where(b => !b.IsDead);

    public WPos BombCorner()
    {
        var boss = Module.PrimaryActor.Position;
        var c = Module.Center;
        WPos[] corners = [c + new WDir(CornerOffset, CornerOffset), c + new WDir(-CornerOffset, CornerOffset), c + new WDir(CornerOffset, -CornerOffset), c + new WDir(-CornerOffset, -CornerOffset)];
        return corners.MaxBy(p => (p - boss).LengthSq());
    }

    public const float CornerDone = 8f;

    public IEnumerable<Actor> BombsToPush(Actor? pusher = null)
    {
        var corner = BombCorner();
        var bursts = Module.FindComponent<BigBurst>();
        return LiveBombs().Where(b => !b.Position.InCircle(corner, CornerDone) && (bursts == null || bursts.TimeLeft(b) > (pusher == null ? 0f : (b.Position - pusher.Position).Length() / 6f) + 4f));
    }

    private WPos PushSpot(Actor bomb) => bomb.Position - (BombCorner() - bomb.Position).Normalized() * (bomb.HitboxRadius + 1.5f);

    private bool NeedVulture(Actor actor) => TowerOn && BoostPending && !IsVulture(actor);
    private bool NeedSasquatch(Actor actor) => TowerOn && !BoostPending && actor.Role != Role.Tank && !IsVulture(actor) && !IsSasquatch(actor)
        && BombsToPush().Any() && !Raid.WithoutSlot().Any(IsSasquatch);

    private IEnumerable<WPos> PuddlesToAvoid(Actor actor)
    {
        if (!PuddlesLit)
            yield break;
        if (!NeedVulture(actor))
            yield return VulturePos;
        if (!NeedSasquatch(actor))
            yield return SasquatchPos;
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID is OID.VulturePuddle or OID.SasquatchPuddle)
            PuddlesLit = state == 0x00040008;
        else if ((OID)actor.OID == OID.Tower)
            TowerOn = state == 0x00010002;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Boost)
        {
            BoostPending = true;
            _boostEnd = Module.CastFinishAt(spell);
        }
    }

    public override void OnActorModelStateChange(Actor actor, byte modelState, byte animState1, byte animState2)
    {
        if (actor != Module.PrimaryActor || !BoostPending)
            return;
        if (modelState == 4)
            _boosted = true;
        else if (modelState == 0 && _boosted)
            BoostPending = _boosted = false;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (NeedVulture(actor))
            hints.Add(PuddlesLit ? "Drink the violet (west) puddle: vultures dodge Gobswing!" : "Stand at the tower to light the puddles, then go violet (west)!");
        else if (NeedSasquatch(actor))
            hints.Add(PuddlesLit ? "Drink the red (east) puddle and Browbeat the bombs into the far corner" : "Stand at the tower to light the puddles for a sasquatch");
        else if (IsVulture(actor) && !BoostPending)
            hints.Add("Boost is over: Apothecary to turn back", false);
        else if (IsSasquatch(actor) && LiveBombs().Any() && !BombsToPush(actor).Any())
            hints.Add("No time to Browbeat: get away from the bombs!");
        else if (IsSasquatch(actor) && !BombsToPush().Any())
            hints.Add("Bombs are away: Apothecary to turn back", false);

        if (PuddlesToAvoid(actor).Any(p => actor.Position.InCircle(p, Radius)))
            hints.Add("Get out of the puddle, it makes you drink again!");

        if (actor.FindStatus(SID.GoblixerOvergulp) is ActorStatus gulp && gulp.Extra >= 3 && (NeedVulture(actor) || NeedSasquatch(actor)))
            hints.Add("Overgulp x3: another drink brings side effects", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var pushed = IsSasquatch(actor) ? BombsToPush(actor).MinBy(b => (b.Position - actor.Position).LengthSq()) : null;
        foreach (var p in PuddlesToAvoid(actor))
            if (pushed == null || !PushSpot(pushed).InCircle(p, Radius + 1.5f))
                hints.AddForbiddenZone(ShapeDistance.Circle(p, Radius + 0.5f));

        if (NeedVulture(actor) || NeedSasquatch(actor))
        {
            var dest = !PuddlesLit ? TowerPos : NeedVulture(actor) ? VulturePos + new WDir(1.5f, 0) : SasquatchPos - new WDir(1.5f, 0);
            var radius = PuddlesLit ? 2f : Radius - 1f;
            if (NeedVulture(actor))
                hints.AddForbiddenZone(ShapeDistance.InvertedCircle(dest, radius), _boostEnd);
            else
                hints.GoalZones.Add(AIHints.GoalSingleTarget(dest, radius, 5f));
            return;
        }

        if (IsVulture(actor))
        {
            if (BoostPending)
            {
                var boss = Module.PrimaryActor;
                hints.GoalZones.Add(AIHints.GoalSingleTarget(boss.Position, 5f + boss.HitboxRadius, 1f));
                if (actor.Position.InCircle(boss.Position, 5.5f + boss.HitboxRadius))
                {
                    EnsureRegistered(AID.WingCutter);
                    hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.WingCutter), actor, ActionQueue.Priority.High, facingAngle: Angle.FromDirection(boss.Position - actor.Position));
                }
            }
            else
            {
                EnsureRegistered(AID.Apothecary);
                hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.Apothecary), actor, ActionQueue.Priority.High);
            }
        }
        else if (IsSasquatch(actor))
        {
            if (pushed == null && LiveBombs().Any(b => !b.Position.InCircle(BombCorner(), CornerDone)))
                return;
            if (pushed == null)
            {
                EnsureRegistered(AID.Apothecary);
                hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.Apothecary), actor, ActionQueue.Priority.High);
                return;
            }
            var spot = PushSpot(pushed);
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(spot, 1f));
            if (actor.Position.InCircle(spot, 1.5f))
            {
                EnsureRegistered(AID.Browbeat);
                hints.ActionsToExecute.Push(ActionID.MakeSpell(AID.Browbeat), pushed, ActionQueue.Priority.High);
            }
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        var lit = PuddlesLit;
        if (!TowerOn)
            return;
        foreach (var p in PuddlesToAvoid(pc))
            Arena.ZoneCircle(p, Radius, ArenaColor.AOE);
        if (NeedVulture(pc) || NeedSasquatch(pc))
        {
            if (!lit)
                Arena.ZoneCircle(TowerPos, Radius, ArenaColor.SafeFromAOE);
            else
                Arena.ZoneCircle(NeedVulture(pc) ? VulturePos : SasquatchPos, Radius, ArenaColor.SafeFromAOE);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (!TowerOn)
            return;
        Arena.AddCircle(TowerPos, Radius, ArenaColor.Object);
        Arena.AddCircle(VulturePos, Radius, PuddlesLit && NeedVulture(pc) ? ArenaColor.Safe : ArenaColor.Object);
        Arena.AddCircle(SasquatchPos, Radius, PuddlesLit && NeedSasquatch(pc) ? ArenaColor.Safe : ArenaColor.Object);
        if (IsSasquatch(pc) && BombsToPush().Any())
            Arena.AddCircle(BombCorner(), CornerDone, ArenaColor.Safe);
    }
}

class BigBurst(BossModule module) : Components.GenericAOEs(module)
{
    private const float RiskyWindow = 6f;
    private static readonly AOEShapeCircle circle = new(35f);
    private readonly List<(Actor Bomb, DateTime Activation)> _bombs = [];

    public float TimeLeft(Actor bomb)
    {
        foreach (var b in _bombs)
            if (b.Bomb == bomb)
                return (float)(b.Activation - WorldState.CurrentTime).TotalSeconds;
        return float.MaxValue;
    }

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var now = WorldState.CurrentTime;
        foreach (var b in _bombs)
        {
            if (b.Bomb.IsDeadOrDestroyed)
                continue;
            var risky = (b.Activation - now).TotalSeconds <= RiskyWindow;
            if (Goblixers.IsSasquatch(actor) && Module.FindComponent<Goblixers>() is var g && g != null && g.BombsToPush(actor).Contains(b.Bomb))
                continue;
            yield return new(circle, b.Bomb.Position, default, b.Activation, risky ? ArenaColor.Danger : ArenaColor.AOE, risky);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Smartbomb)
            _bombs.Add((actor, WorldState.FutureTime(15.8f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.BigBurst)
        {
            _bombs.RemoveAll(b => b.Bomb == caster);
            ++NumCasts;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_bombs.Any(b => !b.Bomb.IsDeadOrDestroyed))
            hints.Add("Bombs: a sasquatch Browbeats them into the far corner, everyone else hugs the opposite side");
    }
}

class Boost(BossModule module) : Components.CastHint(module, AID.Boost, "Boost: 4x Gobswing, be a vulture before it lands!");

class Gobswing(BossModule module) : Components.CastCounter(module, AID.Gobswing)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Module.FindComponent<Goblixers>()?.BoostPending == true && !Goblixers.IsVulture(actor))
            hints.AddPredictedDamage(new BitMask().WithBit(slot), WorldState.FutureTime(3f));
    }
}

class A5NRatfinxStates : StateMachineBuilder
{
    public A5NRatfinxStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<ShockTherapy>()
            .ActivateOnEnter<Glupgloop>()
            .ActivateOnEnter<GlupgloopBait>()
            .ActivateOnEnter<GlupgloopPuddle>()
            .ActivateOnEnter<Gobstraight>()
            .ActivateOnEnter<Gobbledygroper>()
            .ActivateOnEnter<Goblixers>()
            .ActivateOnEnter<BigBurst>()
            .ActivateOnEnter<Boost>()
            .ActivateOnEnter<Gobswing>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 136, NameID = 4687)]
public class A5NRatfinx(ModuleInit init) : BossModule(init, new(0f, -190f), new ArenaBoundsSquare(20f))
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = (OID)e.Actor.OID switch
            {
                OID.Gobbledygroper or OID.GlassyEyedCobra => 1,
                OID.Smartbomb => AIHints.Enemy.PriorityPointless,
                _ => 0
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.Gobbledygroper), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.GlassyEyedCobra), ArenaColor.Enemy);
        Arena.Actors(Enemies((uint)OID.Smartbomb), ArenaColor.Object);
    }
}
