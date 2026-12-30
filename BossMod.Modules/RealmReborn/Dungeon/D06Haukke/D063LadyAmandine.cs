namespace BossMod.RealmReborn.Dungeon.D06Haukke.D063LadyAmandine;

public enum OID : uint
{
    Boss = 0x38A8, // x1
    Sentry = 0x38A9, // x1
    Handmaiden = 0x38AA, // spawn during fight
}

public enum AID : uint
{
    AutoAttackBoss = 28647, // Boss->player, no cast
    Teleport = 28644, // Boss->location, no cast
    VoidCall = 28640, // Boss->self, 4.0s cast, visual (summons add)
    DarkMist = 28646, // Boss->self, 4.0s cast, range 9 aoe
    BeguilingMist = 28649, // Boss->self, 3.9s cast, visual
    BeguilingMistAOE = 28643, // Boss->self, no cast, unavoidable
    VoidThunder3 = 28645, // Boss->player, 5.0s cast, interruptible tankbuster

    PetrifyingEye = 28648, // Sentry->self, 5.0s cast, gaze

    AutoAttackAdd = 870, // Handmaiden->player, no cast
    ColdCaress = 28642, // Handmaiden->player, no cast
    Stoneskin = 28641, // Handmaiden->Boss, 5.0s cast, buff target
}

class DarkMist(BossModule module) : Components.StandardAOEs(module, AID.DarkMist, new AOEShapeCircle(9));
class BeguilingMist(BossModule module) : Components.CastHint(module, AID.BeguilingMist, "Forced movement towards boss");
class VoidThunder(BossModule module) : Components.SingleTargetCast(module, AID.VoidThunder3, "Interruptible tankbuster");
class VoidThunderInterrupt(BossModule module) : Components.CastInterruptHint(module, AID.VoidThunder3);
class PetrifyingEye(BossModule module) : Components.CastGaze(module, AID.PetrifyingEye);

class D063LadyAmandineStates : StateMachineBuilder
{
    public D063LadyAmandineStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DarkMist>()
            .ActivateOnEnter<BeguilingMist>()
            .ActivateOnEnter<VoidThunder>()
            .ActivateOnEnter<VoidThunderInterrupt>()
            .ActivateOnEnter<PetrifyingEye>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 6, NameID = 422)]
public class D063LadyAmandine(ModuleInit init) : BossModule(init, new(0, 4), new ArenaBoundsSquare(20))
{
    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = (OID)e.Actor.OID switch
            {
                OID.Handmaiden => 2,
                OID.Boss => 1,
                _ => 0
            };
        }
    }
}
