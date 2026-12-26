namespace BossMod.Heavensward.Dungeon.D14HullbreakerIsleHard.D141SanguineSirens;

public enum OID : uint
{
    Boss = 0x1638,
    Targirl = 0x1639,
    Lodeswoman = 0x163B,
    Gunner = 0x163E,
    BattleCoeurl = 0x1641,
    LadyInfernal = 0x1678,
    Helper = 0x1683
}

public enum AID : uint
{
    AutoAttack = 870,
    AutoAttackCoeurl = 872,

    Overpower = 6109,
    IronTempest = 1003,
    DeadOrAlive = 6110,
    Cannonfire = 6112,
    Pounce = 6111
}

public enum SID : uint
{
    HealingMagicDown = 697,
    PhysicalDamageUp = 1018,
    VulnerabilityUp = 893
}

public enum TetherID : uint
{
    BattleCoeurl = 12
}

class DeadOrAlive(BossModule module) : Components.StandardAOEs(module, AID.DeadOrAlive, new AOEShapeRect(40.55f, 1.5f));
class Cannonfire(BossModule module) : Components.StandardAOEs(module, AID.Cannonfire, 7f);
class Overpower(BossModule module) : Components.StandardAOEs(module, AID.Overpower, new AOEShapeCone(6.55f, 45f.Degrees()));
class IronTempest(BossModule module) : Components.StandardAOEs(module, AID.IronTempest, 5.55f);
class Sirens(BossModule module) : Components.AddsMulti(module, [(uint)OID.Targirl, (uint)OID.Lodeswoman, (uint)OID.Gunner], 1);

class BattleCoeurl(BossModule module) : Components.Adds(module, (uint)OID.BattleCoeurl, 2);

class D141SanguineSirensStates : StateMachineBuilder
{
    public D141SanguineSirensStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DeadOrAlive>()
            .ActivateOnEnter<Cannonfire>()
            .ActivateOnEnter<Overpower>()
            .ActivateOnEnter<IronTempest>()
            .ActivateOnEnter<Sirens>()
            .ActivateOnEnter<BattleCoeurl>()
            .Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed || module.PrimaryActor.IsTargetable;
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 172, NameID = 4848)]
public class D141SanguineSirens(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos[] vertices = [new(220f, 10.8f), new(230.2f, 10.8f), new(232.4f, 6.7f), new(236.6f, 3f), new(240.4f, -1.5f), new(242f, -9.1f), new(241.8f, -16.8f),
        new(239.6f, -24.7f), new(237.5f, -28.5f), new(232.1f, -31.9f), new(229.2f, -36.1f), new(224.9f, -39.1f), new(220f, -38.6f), new(217.6f, -38.3f), new(215.1f, -38.6f),
        new(212.8f, -37.7f), new(210.7f, -36.5f), new(207.3f, -32.9f), new(206.9f, -29.7f), new(205.7f, -28f), new(200.7f, -24.5f), new(199.7f, -22.7f), new(198.4f, -16.8f),
        new(197.4f, -15f), new(197.4f, -9f), new(198.4f, -7.2f), new(200.3f, 0.3f), new(207.2f, 7.2f), new(214.2f, 10.8f)];
    private static readonly WPos ArenaCenter = new(219.7f, -14.15f);
    private static readonly ArenaBoundsCustom arena = new(27.2f, new PolygonClipper().Simplify(new(vertices.Select(v => v - ArenaCenter))));
    private static readonly uint[] _trash = [(uint)OID.Targirl, (uint)OID.Lodeswoman, (uint)OID.Gunner, (uint)OID.BattleCoeurl];

    protected override bool CheckPull() => !PrimaryActor.IsTargetable && _trash.SelectMany(Enemies).Any(a => a.InCombat);
}
