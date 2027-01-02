namespace BossMod.Stormblood.Dungeon.D02ShisuiOfTheVioletTides.D022RubyPrincess;

public enum OID : uint
{
    Boss = 0x1B0E, // R1.6
    Helper = 0x18D6
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target

    Tornadogenesis = 8063, // Boss->player, 4.7s cast, range 8+R 120-degree cone
    Old = 8062, // Helper->self, no cast, range 4 circle, chest when polymorphing player
    Seduce = 8058, // Boss->self, 9.7s cast, range 50 circle
    CoriolisKick = 8059, // Boss->self, 4.7s cast, range 13 circle
    AbyssalVolcano = 8060, // Boss->self, 5.7s cast, range 7 circle
    GeothermalFlatulenceFirst = 9431, // Helper->location, 3.5s cast, range 4 circle
    GeothermalFlatulenceRest = 8061 // Helper->location, no cast, range 4 circle
}

public enum SID : uint
{
    Old = 1259, // none->player, extra=0x3D
    Seduced = 991 // Boss->player, extra=0xF
}

public enum IconID : uint
{
    Tornadogenesis = 218, // player
}

class SeduceOld(BossModule module) : BossComponent(module)
{
    private const uint ChestNameID = 6274;
    private const float ChestRadius = 2.5f;
    private const float AvoidRadius = 3.5f;
    private readonly Dictionary<ulong, DateTime> _openUntil = [];
    private readonly DateTime[] _oldUntil = new DateTime[PartyState.MaxAllianceSize];
    private DateTime _seduce;

    private IEnumerable<Actor> Chests => Module.Enemies(OID.Helper).Where(h => h.NameID == ChestNameID);
    private IEnumerable<Actor> FreeChests => Chests.Where(h => !(_openUntil.TryGetValue(h.InstanceID, out var t) && t > WorldState.CurrentTime));
    private bool NeedsChest(int slot) => _seduce != default && slot >= 0 && slot < _oldUntil.Length && _oldUntil[slot] < _seduce;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (NeedsChest(slot) && !FreeChests.Any(c => actor.Position.InCircle(c.Position, ChestRadius)))
            hints.Add("Open a chest!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!NeedsChest(slot))
        {
            foreach (var c in Chests)
                hints.AddForbiddenZone(ShapeDistance.Circle(c.Position, AvoidRadius), _openUntil.GetValueOrDefault(c.InstanceID, WorldState.CurrentTime));
            return;
        }
        var chests = FreeChests.Select(c => ShapeDistance.Circle(c.Position, ChestRadius)).ToList();
        if (chests.Count > 0)
            hints.AddForbiddenZone(ShapeDistance.Union(chests).Inverted(), _seduce);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (NeedsChest(pcSlot))
        {
            foreach (var c in FreeChests)
                Arena.ZoneCircle(c.Position, ChestRadius, ArenaColor.SafeFromAOE);
        }
        else
        {
            foreach (var c in Chests)
                Arena.ZoneCircle(c.Position, ChestRadius, ArenaColor.AOE);
        }
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if (status.ID == (uint)SID.Old && Raid.FindSlot(actor.InstanceID) is var slot && slot >= 0 && slot < _oldUntil.Length)
            _oldUntil[slot] = status.ExpireAt;
    }

    public override void OnStatusLose(Actor actor, ActorStatus status)
    {
        if (status.ID == (uint)SID.Old && Raid.FindSlot(actor.InstanceID) is var slot && slot >= 0 && slot < _oldUntil.Length)
            _oldUntil[slot] = default;
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.Seduce)
            _seduce = Module.CastFinishAt(spell);
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.Seduce)
            _seduce = default;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Old)
            _openUntil[caster.InstanceID] = WorldState.FutureTime(13.8f);
    }
}

class SeduceCoriolisKick(BossModule module) : Components.SimpleGenericAOE(module, AID.CoriolisKick, new AOEShapeCircle(13))
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Seduce:
                Predict(Module.Center, default, Module.CastFinishAt(spell, 8));
                break;
            case AID.CoriolisKick:
                Predict(spell.LocXZ, default, Module.CastFinishAt(spell));
                break;
        }
    }
}

class AbyssalVolcano(BossModule module) : Components.StandardAOEs(module, AID.AbyssalVolcano, 7f);

class GeothermalFlatulence(BossModule module) : Components.StandardChasingAOEs(module, new AOEShapeCircle(4), AID.GeothermalFlatulenceFirst, AID.GeothermalFlatulenceRest, 3, 0.85f, 7);

class Tornadogenesis(BossModule module) : Components.BaitAwayCast(module, AID.Tornadogenesis, new AOEShapeCone(9.6f, 60.Degrees()));

class D022RubyPrincessStates : StateMachineBuilder
{
    public D022RubyPrincessStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SeduceOld>()
            .ActivateOnEnter<SeduceCoriolisKick>()
            .ActivateOnEnter<AbyssalVolcano>()
            .ActivateOnEnter<GeothermalFlatulence>()
            .ActivateOnEnter<Tornadogenesis>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 235, NameID = 6241)]
public class D022RubyPrincess(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-0.046f, -208.362f);
    private static readonly ArenaBoundsCustom ArenaShape = BuildArena();

    private static ArenaBoundsCustom BuildArena()
    {
        var cuts = new PolygonClipper.Operand();
        cuts.AddContour(CurveApprox.Rect(new WPos(-0.4f, -187.4f) - ArenaCenter, new WDir(20, 0), new WDir(0, 2.5f)));
        cuts.AddContour(CurveApprox.Rect(new WPos(-20, -208) - ArenaCenter, new WDir(1.5f, 0), new WDir(0, 20)));
        return new(20, new PolygonClipper().Difference(new(CurveApprox.Circle(20, 0.05f)), cuts, Clipper2Lib.FillRule.NonZero));
    }
}
