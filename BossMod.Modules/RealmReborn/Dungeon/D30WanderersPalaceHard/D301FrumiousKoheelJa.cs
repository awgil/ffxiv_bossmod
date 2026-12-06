namespace BossMod.RealmReborn.Dungeon.D30WanderersPalaceHard.D301FrumiousKoheelJa;

public enum OID : uint
{
    Boss = 0xDCA, // R3.600, x1
    SacredSpear = 0xDCB, // R0.600, thrown by Blazing Angon; left alive it gives the party a stacking debuff (wiki)
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    Batterhorn = 3211, // Boss->self, no cast, range 5+R cone, at the tank
    FireAngon = 3212, // Boss->player, no cast, range 4 circle
    BlazingAngon = 3213, // Boss->location, 1.0s cast, single-target, a Sacred Spear lands there 1.5s later
    BurningMemories = 3214, // Boss->location, 2.5s cast, range 5 circle
}

class BurningMemories(BossModule module) : Components.StandardAOEs(module, AID.BurningMemories, 5);

class SacredSpear(BossModule module) : Components.Adds(module, (uint)OID.SacredSpear, 2)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (ActiveActors.Any())
            hints.Add("Kill the Sacred Spear!");
    }
}

class D301FrumiousKoheelJaStates : StateMachineBuilder
{
    public D301FrumiousKoheelJaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SacredSpear>()
            .ActivateOnEnter<BurningMemories>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 30, NameID = 3091)]
public class D301FrumiousKoheelJa(ModuleInit init) : BossModule(init, new(125, 108), new ArenaBoundsSquare(19.75f));
