namespace BossMod.Endwalker.Criterion.C01ASS.C012Gladiator;

class RushOfMightFront(BossModule module, AID aid) : Components.StandardAOEs(module, aid, new AOEShapeCone(60, 90.Degrees()))
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        if (SwapSpot() is { } spot)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(spot, 5), Module.CastFinishAt(Casters[0].CastInfo));
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (SwapSpot() is { } spot)
            Arena.AddCircle(spot, 1, ArenaColor.Safe, 2);
    }

    private WPos? SwapSpot()
    {
        if (Casters.Count != 2)
            return null;
        var origin = Casters[0].CastInfo!.LocXZ;
        var dir = Casters[1].CastInfo!.Rotation.ToDirection();
        return origin + dir * (Casters[1].CastInfo!.LocXZ - origin).Dot(dir);
    }
}
class NRushOfMightFront(BossModule module) : RushOfMightFront(module, AID.NRushOfMightFront);
class SRushOfMightFront(BossModule module) : RushOfMightFront(module, AID.SRushOfMightFront);

class RushOfMightBack(BossModule module, AID aid) : Components.StandardAOEs(module, aid, new AOEShapeCone(60, 90.Degrees()));
class NRushOfMightBack(BossModule module) : RushOfMightBack(module, AID.NRushOfMightBack);
class SRushOfMightBack(BossModule module) : RushOfMightBack(module, AID.SRushOfMightBack);

public abstract class C012Gladiator(ModuleInit init) : BossModule(init, new(-35, -271), new ArenaBoundsSquare(20));

[ModuleInfo(Contributors = "Kagekazu", PrimaryActorOID = (uint)OID.NBoss, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 878, NameID = 11387, SortOrder = 8, PlanLevel = 90)]
public class C012NGladiator(ModuleInit init) : C012Gladiator(init);

[ModuleInfo(Contributors = "Kagekazu", PrimaryActorOID = (uint)OID.SBoss, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 879, NameID = 11387, SortOrder = 8, PlanLevel = 90)]
public class C012SGladiator(ModuleInit init) : C012Gladiator(init);
