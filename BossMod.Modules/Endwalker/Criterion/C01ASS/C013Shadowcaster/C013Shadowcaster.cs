namespace BossMod.Endwalker.Criterion.C01ASS.C013Shadowcaster;

class FiresteelFracture(BossModule module, AID aid) : Components.Cleave(module, aid, new AOEShapeCone(40, 30.Degrees()));
class NFiresteelFracture(BossModule module) : FiresteelFracture(module, AID.NFiresteelFracture);
class SFiresteelFracture(BossModule module) : FiresteelFracture(module, AID.SFiresteelFracture);

class BlazingBenifice(BossModule module, AID aid) : Components.GenericAOEs(module, aid)
{
    private readonly List<AOEInstance> _aoes = [];

    private static readonly AOEShapeRect _shape = new(100, 5);

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes.TakeWhile(a => a.Activation < _aoes[0].Activation.AddSeconds(5));

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID is OID.NArcaneFont or OID.SArcaneFont)
            _aoes.Add(new(_shape, actor.Position, actor.Rotation, WorldState.FutureTime(21.8f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (spell.Action == WatchedAction)
            _aoes.RemoveAll(a => a.Origin.AlmostEqual(caster.Position, 1) && a.Rotation.AlmostEqual(caster.Rotation, 0.1f));
    }
}
class NBlazingBenifice(BossModule module) : BlazingBenifice(module, AID.NBlazingBenifice);
class SBlazingBenifice(BossModule module) : BlazingBenifice(module, AID.SBlazingBenifice);

class PureFire(BossModule module, AID aid) : Components.StandardAOEs(module, aid, 6);
class NPureFire(BossModule module) : PureFire(module, AID.NPureFireAOE);
class SPureFire(BossModule module) : PureFire(module, AID.SPureFireAOE);

public abstract class C013Shadowcaster(ModuleInit init) : BossModule(init, new(289, -105), new ArenaBoundsRect(15, 20));

[ModuleInfo(Contributors = "Kagekazu", PrimaryActorOID = (uint)OID.NBoss, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 878, NameID = 11393, SortOrder = 9, PlanLevel = 90)]
public class C013NShadowcaster(ModuleInit init) : C013Shadowcaster(init);

[ModuleInfo(Contributors = "Kagekazu", PrimaryActorOID = (uint)OID.SBoss, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 879, NameID = 11393, SortOrder = 9, PlanLevel = 90)]
public class C013SShadowcaster(ModuleInit init) : C013Shadowcaster(init);
