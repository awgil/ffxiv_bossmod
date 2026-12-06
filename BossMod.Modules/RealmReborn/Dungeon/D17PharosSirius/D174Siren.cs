namespace BossMod.RealmReborn.Dungeon.D17PharosSirius.D174Siren;

public enum OID : uint
{
    Boss = 0x8EF,
    ZombieStormPrivate = 0x8F0,
    ZombieStormSergeant = 0x8F1,
}

public enum AID : uint
{
    AutoAttack = 1482, // Boss->player, no cast, range 7+R cone
    AutoAttackPrivate = 872, // ZombieStormPrivate->player, no cast, single-target
    DeathlyVerse = 1483, // Boss->player, 1.0s cast, single-target
    FeralLunge = 1484, // Boss->self, 3.0s cast, range 50+R width 12 rect
    LunaticVoice = 1485, // Boss->self, 4.0s cast, range 50+R circle
    SongOfTorment = 1486, // Boss->player, 1.5s cast, single-target
    DeathlyCadenza = 1487, // Boss->self, 3.0s cast, range 50+R circle, BMR: donut, stand in the middle
    DeathThroes = 1539, // ZombieStormSergeant->player, no cast, single-target
    Wallop = 1658, // ZombieStormPrivate->self, 2.5s cast, range 3+R width 3 rect
    Zombify = 1675, // 1B2->player, no cast, single-target
}

public enum SID : uint
{
    Confused = 11,
    Bleeding = 273, // Boss->player
    SirenSong = 370, // Boss->player
    DeathThroes = 378, // ZombieStormSergeant->player
}

class DeathlyCadenza(BossModule module) : Components.StandardAOEs(module, AID.DeathlyCadenza, new AOEShapeDonut(4.5f, 30));
class FeralLunge(BossModule module) : Components.StandardAOEs(module, AID.FeralLunge, new AOEShapeRect(60, 6));
class DeathlyVerse(BossModule module) : Components.CastHint(module, AID.DeathlyVerse, "Heal the Siren Song target to full, or they get confused");
class SongOfTorment(BossModule module) : Components.CastHint(module, AID.SongOfTorment, "Esuna the tank's bleed");
class LunaticVoice(BossModule module) : Components.RaidwideCast(module, AID.LunaticVoice);
class LunaticVoiceInterrupt(BossModule module) : Components.CastInterruptHint(module, AID.LunaticVoice);
class Wallop(BossModule module) : Components.StandardAOEs(module, AID.Wallop, new AOEShapeRect(3.75f, 1.5f));
class Privates(BossModule module) : Components.Adds(module, (uint)OID.ZombieStormPrivate, 1);
class Sergeants(BossModule module) : Components.Adds(module, (uint)OID.ZombieStormSergeant, 2);

class D174SirenStates : StateMachineBuilder
{
    public D174SirenStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DeathlyCadenza>()
            .ActivateOnEnter<FeralLunge>()
            .ActivateOnEnter<DeathlyVerse>()
            .ActivateOnEnter<SongOfTorment>()
            .ActivateOnEnter<LunaticVoice>()
            .ActivateOnEnter<LunaticVoiceInterrupt>()
            .ActivateOnEnter<Wallop>()
            .ActivateOnEnter<Privates>()
            .ActivateOnEnter<Sergeants>();
    }
}

[ModuleInfo(Contributors = "wen & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 17, NameID = 2265)]
public class D174Siren(ModuleInit init) : BossModule(init, new(0, 0), new ArenaBoundsCircle(24));
