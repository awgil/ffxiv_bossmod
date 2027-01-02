namespace BossMod.Stormblood.Dungeon.D07KuganeCastle.D072DojunMaru;

public enum OID : uint
{
    Boss = 0x1A76, // R2.800, x1
    EliteOnmitsuClone = 0x1A77, // R2.000, x2
    EliteOnmitsuTatami = 0x1BC8, // R2.000, x6
    Helper = 0x18D6 // R0.500, x29
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/EliteOnmitsuClone->player, no cast, single-target
    Issen = 7831, // Boss->player, no cast, single-target
    JujiShuriken = 7832, // Boss->self, 3.0s cast, range 60+R width 3 rect
    JujiShurikenClone = 7840, // EliteOnmitsuClone/EliteOnmitsuTatami->self, 3.0s cast, range 60+R width 3 rect
    ClockworkMedium = 7833, // Boss->self, 3.0s cast, single-target
    ClockworkRaitonVisual = 7835, // Boss->self, 5.0s cast, single-target
    ClockworkRaiton = 7836, // Helper->players, no cast, range 8 circle
    TatamiGaeshiVisual = 7837, // EliteOnmitsuTatami->self, 3.0s cast, single-target
    TatamiGaeshi = 7838, // Helper->self, 3.0s cast, range 42+R width 10 rect
    TatamiGaeshiKnockUp = 9446, // Helper->player, no cast, single-target
    Harakiri = 7839 // EliteOnmitsuClone->self, 8.0s cast, range 50+R circle
}

public enum IconID : uint
{
    ClockworkRaiton = 95 // player->self
}

class JujiShuriken(BossModule module) : Components.StandardAOEs(module, AID.JujiShuriken, new AOEShapeRect(62.8f, 1.5f));
class JujiShurikenClone(BossModule module) : Components.StandardAOEs(module, AID.JujiShurikenClone, new AOEShapeRect(62, 1.5f));
class ClockworkRaiton(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.ClockworkRaiton, AID.ClockworkRaiton, 8, 5.7f);
class Harakiri(BossModule module) : Components.RaidwideCast(module, AID.Harakiri);

class TatamiGaeshi(BossModule module) : Components.StandardAOEs(module, AID.TatamiGaeshiVisual, new AOEShapeRect(42.5f, 5));

class EliteOnmitsuClone(BossModule module) : Components.Adds(module, (uint)OID.EliteOnmitsuClone, 1);

class D072DojunMaruStates : StateMachineBuilder
{
    public D072DojunMaruStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<JujiShuriken>()
            .ActivateOnEnter<JujiShurikenClone>()
            .ActivateOnEnter<ClockworkRaiton>()
            .ActivateOnEnter<TatamiGaeshi>()
            .ActivateOnEnter<Harakiri>()
            .ActivateOnEnter<EliteOnmitsuClone>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 262, NameID = 6087)]
public class D072DojunMaru(ModuleInit init) : BossModule(init, new(280, 50), new ArenaBoundsSquare(19.8f));
