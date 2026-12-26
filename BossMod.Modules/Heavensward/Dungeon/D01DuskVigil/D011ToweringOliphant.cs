namespace BossMod.Heavensward.Dungeon.D01DuskVigil.D011ToweringOliphant;

public enum OID : uint
{
    Boss = 0xE89, // R8.000, x1
    FrostbittenOfficer = 0xEE2, // R0.550, x7
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    TrunkTawse = 3670, // Boss->self/players, 5.0s cast, single-target
    RockOfAges = 3671, // Boss->player/3943/3944/3945, no cast, range 5 circle
    WoolyInspiration = 3672, // Boss->self, 2.5s cast, range 60+R 60-degree cone
    TuskButt = 3673, // Boss->self, no cast, range 6+R 60-degree cone
    Rout = 3674, // Boss->player/3943/3944, 5.0s cast, width 10 rect charge
    Rear = 3675, // Boss->self, 4.0s cast, range 6+R circle
    PrehistoricTrumpet = 3676, // Boss->self, 5.0s cast, range 60+R circle
}

public enum IconID : uint
{
    RockOfAges = 1, // 3943/3944/3945/player
    TrunkTawse = 218, // player
}

class TrunkTawse(BossModule module) : Components.SingleTargetCast(module, AID.TrunkTawse);
class WoolyInspiration(BossModule module) : Components.StandardAOEs(module, AID.WoolyInspiration, new AOEShapeCone(68, 30.Degrees()));
class Rout(BossModule module) : Components.ChargeAOEs(module, AID.Rout, 5);
class Rear(BossModule module) : Components.StandardAOEs(module, AID.Rear, 14);
class PrehistoricTrumpet(BossModule module) : Components.RaidwideCast(module, AID.PrehistoricTrumpet);

class RockOfAges(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.RockOfAges, AID.RockOfAges, 5, 3.1f);

class TuskButt(BossModule module) : Components.SimpleGenericAOE(module, AID.TuskButt, new AOEShapeCone(14, 30.Degrees()))
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.WoolyInspiration)
            Predict(caster.Position, spell.Rotation, WorldState.FutureTime(2.7f));
    }
}

class D011ToweringOliphantStates : StateMachineBuilder
{
    public D011ToweringOliphantStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<RockOfAges>()
            .ActivateOnEnter<TrunkTawse>()
            .ActivateOnEnter<WoolyInspiration>()
            .ActivateOnEnter<TuskButt>()
            .ActivateOnEnter<Rout>()
            .ActivateOnEnter<Rear>()
            .ActivateOnEnter<PrehistoricTrumpet>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 36, NameID = 3405)]
public class D011ToweringOliphant(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsSquare(20.5f));
