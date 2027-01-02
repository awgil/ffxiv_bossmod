namespace BossMod.Stormblood.Dungeon.D14SaintMociannesArboretumHard.D141Nullchu;

public enum OID : uint
{
    Boss = 0x242F, // R6.000, x1
    Raskovnik = 0x2430, // R1.600, x0 (spawn during fight)
    Sludge = 0x1EA9F9, // R0.500, x0 (spawn during fight), EventObj type
    Helper = 0x233C // R0.500, x24, Helper type
}

public enum AID : uint
{
    AutoAttack = 6499, // Boss->player, no cast, single-target
    VineWhip = 11848, // Boss->player, 3.0s cast, single-target
    OdiousAir = 11849, // Boss->self, 3.3s cast, range 8+R 120-degree cone
    FaultWarren = 11850, // Boss->players, 5.0s cast, range 6 circle
    TaprootVisual = 11851, // Boss->self, 4.0s cast, single-target
    Taproot = 11852, // Helper->self, no cast, range 7 circle
    SludgeBombVisual = 11853, // Boss->self, no cast, single-target
    SludgeBomb = 11854, // Helper->self, 3.0s cast, range 6 circle
    Devour = 11855, // Boss->location, 4.0s cast, single-target, jumps onto the raskovnik
    OdiousAtmosphereVisual = 11856, // Boss->self, 1.5s cast, range 40+R 180-degree cone
    OdiousAtmosphere = 11857 // Helper->self, no cast, range 40+R 180-degree cone
}

public enum SID : uint
{
    Poison = 559 // Helper->player, extra=0x0
}

public enum IconID : uint
{
    SludgeBomb = 1, // player
    FaultWarren = 62, // player
    Taproot = 141 // player
}

class VineWhip(BossModule module) : Components.SingleTargetCast(module, AID.VineWhip);
class OdiousAir(BossModule module) : Components.StandardAOEs(module, AID.OdiousAir, new AOEShapeCone(14, 60.Degrees()));
class FaultWarren(BossModule module) : Components.StackWithCastTargets(module, AID.FaultWarren, 6, 4);
class SludgeBombBait(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeCircle(6), (uint)IconID.SludgeBomb, AID.SludgeBombVisual, 3.6f, true);
class SludgeBomb(BossModule module) : Components.VoidzoneAtCastTarget(module, 6, AID.SludgeBomb, OID.Sludge, 2.4f);
class Poison(BossModule module) : Components.CleanseHint(module, (uint)SID.Poison);

class Taproot(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Taproot, AID.Taproot, 7, 5.5f)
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

class OdiousAtmosphere(BossModule module) : Components.GenericAOEs(module, AID.OdiousAtmosphere)
{
    private AOEInstance? _aoe;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_aoe);

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Devour:
                NumCasts = 0;
                _aoe = new(new AOEShapeCone(40.5f, 90.Degrees()), spell.LocXZ, Angle.FromDirection(Module.Center - spell.LocXZ), Module.CastFinishAt(spell, 5.7f));
                break;
            case AID.OdiousAtmosphereVisual:
                NumCasts = 0;
                _aoe = new(new AOEShapeCone(40.5f, 90.Degrees()), caster.Position, spell.Rotation, Module.CastFinishAt(spell, 1.6f));
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction && ++NumCasts == 5)
            _aoe = null;
    }
}

class D141NullchuStates : StateMachineBuilder
{
    public D141NullchuStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<VineWhip>()
            .ActivateOnEnter<OdiousAir>()
            .ActivateOnEnter<FaultWarren>()
            .ActivateOnEnter<SludgeBombBait>()
            .ActivateOnEnter<SludgeBomb>()
            .ActivateOnEnter<Poison>()
            .ActivateOnEnter<Taproot>()
            .ActivateOnEnter<OdiousAtmosphere>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 584, NameID = 7659)]
public class D141Nullchu(ModuleInit init) : BossModule(init, new(0, -82.15f), arena)
{
    private static readonly WDir _wall = 115.4f.Degrees().ToDirection();
    private static readonly ArenaBoundsCustom arena = new(19.5f, new PolygonClipper().Simplify(new(CurveApprox.Circle(19.5f, 0.05f).Select(p => p - Math.Max(p.Dot(_wall) - 18.64f, 0) * _wall).Select(p => new WDir(p.X, Math.Min(p.Z, 18.8f))))));
}
