namespace BossMod.Stormblood.Dungeon.D08TempleOfTheFist.D081CoeurlSruti;

public enum OID : uint
{
    Boss = 0x1B53, // R4.200, x1
    CoeurlSmriti = 0x1B54, // R4.200, x1
    Helper = 0x18D6 // R0.500, x45
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/CoeurlSmriti->player, no cast, single-target
    Pounce = 8145, // Boss/CoeurlSmriti->player, no cast, single-target
    Jump = 8146, // Boss/CoeurlSmriti->location, no cast, single-target
    RadialBlaster = 8147, // Boss->self, 4.0s cast, range 11+R circle
    WideBlaster = 8148, // CoeurlSmriti->self, 4.0s cast, range 26+R 120-degree cone
    BasicInstinct = 8149, // CoeurlSmriti->self, 3.0s cast, single-target
    ElectricBurst = 8150, // CoeurlSmriti->self, 4.0s cast, range 80+R circle
    HeatLightningVisual = 8151, // CoeurlSmriti->self, 3.4s cast, single-target
    HeatLightning = 8152 // Helper->player, 4.0s cast, range 5 circle
}

class RadialBlaster(BossModule module) : Components.StandardAOEs(module, AID.RadialBlaster, 15.2f);
class WideBlaster(BossModule module) : Components.StandardAOEs(module, AID.WideBlaster, new AOEShapeCone(30.2f, 60.Degrees()));
class ElectricBurst(BossModule module) : Components.RaidwideCast(module, AID.ElectricBurst);
class HeatLightning(BossModule module) : Components.SpreadFromCastTargets(module, AID.HeatLightning, 5);
class CoeurlSmriti(BossModule module) : Components.Adds(module, (uint)OID.CoeurlSmriti);

class D081CoeurlSrutiStates : StateMachineBuilder
{
    private bool _smritiSeen;

    public D081CoeurlSrutiStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<RadialBlaster>()
            .ActivateOnEnter<WideBlaster>()
            .ActivateOnEnter<ElectricBurst>()
            .ActivateOnEnter<HeatLightning>()
            .ActivateOnEnter<CoeurlSmriti>()
            .Raw.Update = () => BothDead(module);
    }

    private bool BothDead(BossModule module)
    {
        var smriti = module.Enemies(OID.CoeurlSmriti);
        _smritiSeen |= smriti.Count > 0;
        return module.PrimaryActor.IsDeadOrDestroyed && smriti.All(a => a.IsDeadOrDestroyed) && (_smritiSeen || module.PrimaryActor.IsDestroyed);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 236, NameID = 6119)]
public class D081CoeurlSruti(ModuleInit init) : BossModule(init, new(423.15f, 460.9f), arena)
{
    private static readonly ArenaBoundsCustom arena = new(19.5f, new PolygonClipper().Simplify(new(CurveApprox.Circle(19.5f, 0.05f).Select(p => new WDir(Math.Min(p.X, 18.6f), Math.Max(p.Z, -18.2f))))));

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        hints.SetPriority(PrimaryActor, 1);
    }
}
