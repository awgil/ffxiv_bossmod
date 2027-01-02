namespace BossMod.Stormblood.Dungeon.D07KuganeCastle.D071ZuikoMaru;

public enum OID : uint
{
    Boss = 0x1A74, // R3.200, x1
    HarakiriKosho = 0x1A75 // R1.120, x3
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    Clearout = 7826, // Boss->self, 3.0s cast, range 8+R 120-degree cone
    KenkiRelease = 7827, // Boss->self, 3.0s cast, range 50+R circle
    HelmCrack = 7828, // Boss->players, 5.0s cast, range 6 circle
    Harakiri1 = 7830, // HarakiriKosho->self, 10.0s cast, range 20 circle
    Harakiri2 = 9465 // HarakiriKosho->self, 10.0s cast, range 20 circle
}

public enum TetherID : uint
{
    HarakiriKosho = 17 // HarakiriKosho->player
}

class Clearout(BossModule module) : Components.StandardAOEs(module, AID.Clearout, new AOEShapeCone(11.2f, 60.Degrees()));
class KenkiRelease(BossModule module) : Components.RaidwideCast(module, AID.KenkiRelease);
class HelmCrack(BossModule module) : Components.StackWithCastTargets(module, AID.HelmCrack, 6, 4);
class Harakiri(BossModule module) : Components.GroupedAOEs(module, [AID.Harakiri1, AID.Harakiri2], new AOEShapeCircle(20));

class HarakiriKosho(BossModule module) : Components.Adds(module, (uint)OID.HarakiriKosho, 1)
{
    private readonly HashSet<ulong> _tethered = [];

    public override void OnTethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.HarakiriKosho)
            _tethered.Add(tether.Target);
    }

    public override void OnUntethered(Actor source, ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.HarakiriKosho)
            _tethered.Remove(tether.Target);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_tethered.Contains(actor.InstanceID))
            hints.Add("Lead the bomb to one side of the room!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (_tethered.Contains(actor.InstanceID))
            hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 12), WorldState.FutureTime(5));
    }
}

class D071ZuikoMaruStates : StateMachineBuilder
{
    public D071ZuikoMaruStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Clearout>()
            .ActivateOnEnter<KenkiRelease>()
            .ActivateOnEnter<HelmCrack>()
            .ActivateOnEnter<Harakiri>()
            .ActivateOnEnter<HarakiriKosho>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 262, NameID = 6085)]
public class D071ZuikoMaru(ModuleInit init) : BossModule(init, new(-130, 0), arena)
{
    private static readonly ArenaBoundsCustom arena = new(19.5f, new PolygonClipper().Simplify(new(CurveApprox.Circle(19.5f, 0.05f).Select(p => new WDir(Math.Clamp(p.X, -18.75f, 18.74f), p.Z)))));
}
