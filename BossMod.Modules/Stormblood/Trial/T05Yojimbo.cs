namespace BossMod.Stormblood.Trial.T05Yojimbo;

public enum OID : uint
{
    Boss = 0x25FD, // R1.800-2.000, x1
    Helper = 0x233C, // R0.500, x18, mixed types
    Embodiment = 0x25FF, // R2.000, x2
    Gilgamesh = 0x2600, // R0.000, x1
    Inoshikacho = 0x25FE, // R0.600, x0 (spawn during fight)
    DragonsHead = 0x2601, // R3.000, x0 (spawn during fight)
    ElectrogeneticForce = 0x2603, // R1.000, x0 (spawn during fight)
    IronChain = 0x2602 // R1.000, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/Embodiment->player, no cast, single-target

    AmeNoMurakumo = 14397, // Gilgamesh->self, 4.0s cast, range 100 circle

    BitterEnd1 = 12766, // Boss->self, no cast, range 8+R 90-degree cone
    BitterEnd2 = 14382, // Boss/Embodiment->self, no cast, range 8+R 90-degree cone

    Bunshin = 14394, // Boss->self, no cast, single-target
    DragonNight = 14392, // Helper->self, no cast, range 40+R circle
    DragonsLair = 14390, // Boss->self, no cast, single-target

    ElectrogeneticForce1 = 14399, // Boss->self, no cast, single-target
    ElectrogeneticForce2 = 14400, // ElectrogeneticForce->self, 2.0s cast, range 8 circle

    Enchain = 14401, // Boss->self, 5.0s cast, chains the four tethered players
    EpicStormsplitter = 14405, // Boss->self, 5.0s cast, range 40+R width 4 rect
    Fragility = 14378, // Inoshikacho->self, 3.0s cast, range 8 circle

    Gekko1 = 14384, // Boss/Embodiment->self, no cast, single-target
    Gekko2 = 14387, // Helper->players, no cast, range 5 circle

    GigaJump1 = 14396, // Embodiment->players, no cast, range 50 circle with falloff
    GigaJump2 = 14398, // Boss->players, no cast, range 50 circle with falloff

    HellsGate = 14402, // Boss->location, 20.0s cast, single-target
    Inoshikacho = 14377, // Boss->self, 3.0s cast, single-target

    Kasha1 = 14385, // Boss/Embodiment->self, no cast, single-target
    Kasha2 = 14388, // Helper->location, 4.0s cast, range 3-10 donut

    Masamune = 14403, // Boss->location, 2.5s cast, width 8 rect charge
    MettaGiri = 14376, // Boss->self, 3.0s cast, range 80 circle
    TinySong = 14389, // Boss->self, 5.0s cast, shrinks everyone standing alone
    HellsGateKill = 14410, // Helper->self, no cast, kills whoever is still chained
    UnknownAbility = 14395, // Embodiment->self, no cast, single-target
    UnknownWeaponskill = 14379, // Boss->location, no cast, single-target

    Unveiling1 = 14380, // Boss->self, 3.0s cast, single-target
    Unveiling2 = 14381, // Boss->self, no cast, single-target

    Wakizashi = 14375, // Boss->player, no cast, single-target

    Yukikaze1 = 14383, // Boss->self, no cast, single-target
    Yukikaze2 = 14386, // Helper->self, 3.0s cast, range 44+R width 4 rect

    ZanmaZanmai = 14404, // Boss->self, 3.0s cast, range 80 circle

    Seasplitter1 = 14409, // Helper->self, 5.0s cast, range 21+R width 40 rect
    Seasplitter2 = 14406, // Helper->self, no cast, range 7+R width 40 rect
    Seasplitter3 = 14407, // Helper->self, no cast, range 7+R width 40 rect
    Seasplitter4 = 14408, // Helper->self, no cast, range 7+R width 40 rect
    MightyBlow = 14393 // Helper->player, no cast, single-target
}

public enum SID : uint
{
    Unveiled = 1620, // none->Boss, extra=0xC4
    Fetters = 668 // Boss->player, extra=0xEC4
}

public enum IconID : uint
{
    Gekko = 144, // player
    TinySong = 55, // player
    GigaJump = 87, // player
    Enchain = 5 // player
}

public enum TetherID : uint
{
    EnchainClose = 57, // player->Boss
    EnchainFar = 1, // player->Boss
    HellsGate = 81 // player->Boss
}

class MettaGiri(BossModule module) : Components.RaidwideCast(module, AID.MettaGiri);
class AmeNoMurakumo(BossModule module) : Components.RaidwideCast(module, AID.AmeNoMurakumo);
class ZanmaZanmai(BossModule module) : Components.RaidwideCast(module, AID.ZanmaZanmai, "Raidwide, drops everyone to 1 hp");
class DragonNight(BossModule module) : Components.RaidwideInstant(module, AID.DragonNight, 18)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.DragonsLair)
            Activation = WorldState.FutureTime(Delay);
        base.OnEventCast(caster, spell);
    }
}

class BitterEnd(BossModule module) : Components.Cleave(module, AID.BitterEnd2, new AOEShapeCone(9.8f, 45.Degrees()), (uint)OID.Embodiment, activeWhileCasting: false);

class BitterEndBoss(BossModule module) : Components.Cleave(module, AID.BitterEnd2, new AOEShapeCone(9.8f, 45.Degrees()), activeWhileCasting: false)
{
    private DateTime _lastSwing;

    private bool Soon => NextExpected != default && WorldState.CurrentTime > NextExpected.AddSeconds(-4) && WorldState.CurrentTime < NextExpected.AddSeconds(1.5f);

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Soon)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Soon)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Soon)
            base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((OID)caster.OID != OID.Boss)
            return;

        switch ((AID)spell.Action.ID)
        {
            case AID.Kasha1:
                NextExpected = WorldState.FutureTime(10.1f);
                break;
            case AID.DragonsLair:
                NextExpected = WorldState.FutureTime(8.5f);
                break;
            case AID.ElectrogeneticForce1:
                NextExpected = WorldState.FutureTime(17.5f);
                break;
            case AID.BitterEnd1:
            case AID.BitterEnd2:
                ++NumCasts;
                NextExpected = WorldState.CurrentTime > _lastSwing.AddSeconds(8) ? WorldState.FutureTime(5.3f) : default;
                _lastSwing = WorldState.CurrentTime;
                break;
        }
    }
}

class Fragility(BossModule module) : Components.GenericAOEs(module, AID.Fragility)
{
    private readonly List<(WPos Origin, DateTime Activation)> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes.Where(a => a.Activation < WorldState.FutureTime(3.5f)).Select(a => new AOEInstance(new AOEShapeCircle(8), a.Origin, default, a.Activation));

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Inoshikacho)
            _aoes.Add((actor.Position, WorldState.FutureTime(8)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _aoes.Clear();
        }
    }
}

class Yukikaze(BossModule module) : Components.StandardAOEs(module, AID.Yukikaze2, new AOEShapeRect(44.5f, 2.25f));

class Gekko(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Gekko, AID.Gekko2, 5, 4.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == SpreadAction)
        {
            Spreads.Clear();
            ++NumFinishedSpreads;
        }
    }
}

class Kasha(BossModule module) : Components.StandardAOEs(module, AID.Kasha2, new AOEShapeDonut(3, 10));

class TinySong(BossModule module) : Components.StackTogether(module, (uint)IconID.TinySong, 5, AID.TinySong)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (Module.PrimaryActor.CastInfo?.IsSpell(AID.TinySong) == true)
        {
            foreach (var p in Raid.WithoutSlot().Exclude(actor))
                hints.GoalZones.Add(AIHints.GoalSingleTarget(p.Position, 2.5f, 0.5f));
        }
    }
}

class DragonsLair(BossModule module) : Components.Exaflare(module, new AOEShapeRect(3, 3, 3))
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.DragonsHead)
            Lines.Add(new() { Next = actor.Position, Advance = 3 * actor.Rotation.ToDirection(), Rotation = actor.Rotation, NextExplosion = WorldState.FutureTime(5.7f), TimeToMove = 0.6f, ExplosionsLeft = 20, MaxShownExplosions = 20 });
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.DragonsHead)
            Lines.Clear();
    }

    public override void Update()
    {
        foreach (var line in Lines)
            if (line.ExplosionsLeft > 0 && WorldState.CurrentTime >= line.NextExplosion)
                AdvanceLine(line, line.Next);
        base.Update();
    }
}

class GigaJump(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.GigaJump, AID.GigaJump1, 20, 6.4f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.GigaJump1 or AID.GigaJump2)
            Spreads.Clear();
    }
}

class ElectrogeneticForce(BossModule module) : Components.GenericAOEs(module, AID.ElectrogeneticForce2)
{
    private readonly List<(WPos Origin, DateTime Activation)> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes.Select(a => new AOEInstance(new AOEShapeCircle(8), a.Origin, default, a.Activation));

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.ElectrogeneticForce)
            _aoes.Add((actor.Position, WorldState.FutureTime(6.7f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _aoes.RemoveAll(a => a.Origin.AlmostEqual(caster.Position, 1));
        }
    }
}

class Enchain(BossModule module) : BossComponent(module)
{
    private const float SafeDistance = 15;

    private BitMask _tethered;
    private BitMask _close;
    private DateTime _activation;

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID is TetherID.EnchainClose or TetherID.EnchainFar && Raid.TryFindSlot(source, out var slot))
        {
            _tethered.Set(slot);
            _close[slot] = (TetherID)tether.ID == TetherID.EnchainClose;
        }
    }

    public override void OnUntethered(Actor source, ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID is TetherID.EnchainClose or TetherID.EnchainFar && Raid.TryFindSlot(source, out var slot))
            _close.Clear(slot);
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if ((SID)status.ID == SID.Fetters && Raid.TryFindSlot(actor, out var slot))
            _tethered.Clear(slot);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Enchain)
            _activation = Module.CastFinishAt(spell);
        if ((AID)spell.Action.ID == AID.HellsGate)
            _tethered.Reset();
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_tethered[slot])
            hints.Add("Get away from the boss!", TooClose(slot, actor));
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Module.Enemies(OID.IronChain).Any(c => c.IsTargetable && !c.IsDead))
            hints.Add("Break the chains!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_tethered[slot])
            hints.AddForbiddenZone(ShapeDistance.Circle(Module.PrimaryActor.Position, SafeDistance), _activation);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_tethered[pcSlot])
            Arena.AddLine(pc.Position, Module.PrimaryActor.Position, TooClose(pcSlot, pc) ? ArenaColor.Danger : ArenaColor.Safe, 2);
    }

    private bool TooClose(int slot, Actor actor) => _close[slot] || actor.Position.InCircle(Module.PrimaryActor.Position, 13);
}

class IronChain(BossModule module) : Components.Adds(module, (uint)OID.IronChain, 1);
class Embodiment(BossModule module) : Components.Adds(module, (uint)OID.Embodiment);
class Masamune(BossModule module) : Components.ChargeAOEs(module, AID.Masamune, 4);
class EpicStormsplitter(BossModule module) : Components.StandardAOEs(module, AID.EpicStormsplitter, new AOEShapeRect(42, 2.5f));

class Seasplitter(BossModule module) : Components.StandardAOEs(module, AID.Seasplitter1, new AOEShapeRect(21.5f, 20))
{
    private readonly EpicStormsplitter? _line = module.FindComponent<EpicStormsplitter>();

    public override void Update() => Risky = _line == null || _line.Casters.Count == 0;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (!Risky && _line != null)
            foreach (var c in _line.Casters)
                hints.AddForbiddenZone(ShapeDistance.Rect(c.Position, c.CastInfo!.Rotation, 42, 2, 4).Inverted(), Module.CastFinishAt(c.CastInfo));
    }
}

class T05YojimboStates : StateMachineBuilder
{
    public T05YojimboStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MettaGiri>()
            .ActivateOnEnter<AmeNoMurakumo>()
            .ActivateOnEnter<ZanmaZanmai>()
            .ActivateOnEnter<DragonNight>()
            .ActivateOnEnter<BitterEnd>()
            .ActivateOnEnter<BitterEndBoss>()
            .ActivateOnEnter<Fragility>()
            .ActivateOnEnter<Yukikaze>()
            .ActivateOnEnter<Gekko>()
            .ActivateOnEnter<Kasha>()
            .ActivateOnEnter<TinySong>()
            .ActivateOnEnter<DragonsLair>()
            .ActivateOnEnter<GigaJump>()
            .ActivateOnEnter<ElectrogeneticForce>()
            .ActivateOnEnter<Enchain>()
            .ActivateOnEnter<IronChain>()
            .ActivateOnEnter<Embodiment>()
            .ActivateOnEnter<Masamune>()
            .ActivateOnEnter<EpicStormsplitter>()
            .ActivateOnEnter<Seasplitter>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 595, NameID = 6089)]
public class T05Yojimbo(ModuleInit init) : BossModule(init, new(100, 100), new ArenaBoundsSquare(20));
