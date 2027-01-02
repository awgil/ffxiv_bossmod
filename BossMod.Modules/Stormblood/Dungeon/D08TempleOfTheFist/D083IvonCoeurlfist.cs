namespace BossMod.Stormblood.Dungeon.D08TempleOfTheFist.D083IvonCoeurlfist;

public enum OID : uint
{
    Boss = 0x1B56, // R2.500, x1
    Twister = 0x1B57, // R1.000, x3
    HeadOfTheCoeurl = 0x1B58, // R3.000, x23
    SpiritOrb = 0x1B59, // R0.500, x16
    Helper = 0x18D6 // R0.500, x45
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    HurricaneKick = 8165, // Boss->self, 2.5s cast, range 6+R 270-degree cone
    TouchOfSlaughter = 8166, // Boss->player, 4.0s cast, single-target
    SpiritWave = 8167, // Boss->self, 4.0s cast, range 60+R circle
    Windburn = 8168, // Twister->self, no cast, range 6 circle
    CoeurlWhisper = 8169, // Boss->self, no cast, single-target
    MightyBlow = 8170, // Helper->player, no cast, single-target
    SilentRoar = 8171, // Boss->self, 3.0s cast, range 60+R width 12 rect
    Jump = 8172, // Boss->location, no cast, single-target
    RhalgrsPiece = 8173, // Boss->self, 4.5s cast, range 80+R circle, proximity
    TheRoseOfDestruction = 8174, // Boss->player, 5.0s cast, range 5 circle
    FuriousFists = 8175, // Boss->self, 15.0s cast, single-target
    RhalgrsFist = 8176, // Helper->self, no cast, range 80 circle
    Impact = 8177, // Helper->self, no cast, range 80 circle
    ChakraDrainBoss = 8178, // SpiritOrb->Boss, no cast, single-target
    ChakraDrainPlayer = 8179 // SpiritOrb->player, no cast, single-target
}

class SpiritWave(BossModule module) : Components.RaidwideCast(module, AID.SpiritWave);
class HurricaneKick(BossModule module) : Components.StandardAOEs(module, AID.HurricaneKick, new AOEShapeCone(8.5f, 135.Degrees()));
class TouchOfSlaughter(BossModule module) : Components.SingleTargetCast(module, AID.TouchOfSlaughter, "HP to 1, heal them", AIHints.PredictedDamageType.None);
class SilentRoar(BossModule module) : Components.StandardAOEs(module, AID.SilentRoar, new AOEShapeRect(62.5f, 6));
class RhalgrsPiece(BossModule module) : Components.ProximityAOEs(module, AID.RhalgrsPiece, 20);
class TheRoseOfDestruction(BossModule module) : Components.StackWithCastTargets(module, AID.TheRoseOfDestruction, 5, 4);
class RhalgrsFist(BossModule module) : Components.RaidwideMultiHit(module, AID.FuriousFists, [AID.RhalgrsFist], 4.2f, 0.45f, 5);
class Impact(BossModule module) : Components.RaidwideCastDelay(module, AID.FuriousFists, AID.Impact, 8.4f, "Heavy raidwide after the fists");
class Twister(BossModule module) : Components.Voidzone(module, 6, OID.Twister, a => a.IsDead);

class HeadOfTheCoeurl(BossModule module) : Components.Voidzone(module, 3.5f, OID.HeadOfTheCoeurl, a => a.IsDead, moveHintLength: 15);

class SpiritOrbs(BossModule module) : BossComponent(module)
{
    private bool _ready;

    private IEnumerable<Actor> Orbs => Module.Enemies(OID.SpiritOrb).Where(o => !o.IsDead);

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_ready && Orbs.Any())
            hints.Add("Collect the orbs!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!_ready)
            return;
        foreach (var o in Orbs)
            hints.GoalZones.AddSimple(p => p.InCircle(o.Position, 1), 2);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc) => Arena.Actors(Orbs, _ready ? ArenaColor.Object : ArenaColor.Border, true);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.FuriousFists)
            _ready = true;
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.FuriousFists)
            _ready = false;
    }
}

class D083IvonCoeurlfistStates : StateMachineBuilder
{
    public D083IvonCoeurlfistStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SpiritWave>()
            .ActivateOnEnter<HurricaneKick>()
            .ActivateOnEnter<TouchOfSlaughter>()
            .ActivateOnEnter<SilentRoar>()
            .ActivateOnEnter<RhalgrsPiece>()
            .ActivateOnEnter<TheRoseOfDestruction>()
            .ActivateOnEnter<RhalgrsFist>()
            .ActivateOnEnter<Impact>()
            .ActivateOnEnter<Twister>()
            .ActivateOnEnter<HeadOfTheCoeurl>()
            .ActivateOnEnter<SpiritOrbs>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 236, NameID = 6117)]
public class D083IvonCoeurlfist(ModuleInit init) : BossModule(init, new(-250, -462), new ArenaBoundsSquare(20));
