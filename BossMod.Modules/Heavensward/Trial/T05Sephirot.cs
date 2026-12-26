namespace BossMod.Heavensward.Trial.T05Sephirot;

public enum OID : uint
{
    Boss = 0x15B3, // R4.500, x1
    BossP3 = 0x15B4, // R15.000, x1
    Cochma = 0x15B5, // R2.550, x0 (spawn during fight)
    Binah = 0x15B6, // R1.275, x0 (spawn during fight)
    StormOfWords = 0x15B7, // R1.000, x0 (spawn during fight)
    CoronalWind = 0x15B8, // R1.000, x0 (spawn during fight)
    Helper = 0x15B9, // R0.500, x25, mixed types
}

public enum AID : uint
{
    AutoAttack = 872, // Boss/Cochma/Binah->player, no cast, single-target
    Ratzon = 5482, // Boss->self, no cast, single-target
    RatzonAOE = 5854, // Helper->player, no cast, range 5 circle
    TripleTrial = 5850, // Boss->self, no cast, range 14+R ?-degree cone
    Chesed = 5851, // Boss->player, 4.0s cast, single-target
    Tiferet = 5852, // Boss->self, no cast, range 80+R circle
    Ein = 5853, // Boss->self, 5.0s cast, range 45+R width 45 rect
    FiendishRage = 5855, // Boss->players, no cast, range 6 circle
    EmptyHand = 5871, // Cochma->player, no cast, single-target

    EinSofOhrVisual = 5488, // BossP3->self, no cast, single-target
    EinSofOhr = 5856, // Helper->self, no cast, range 80+R circle
    PillarOfMercyVisual = 5503, // BossP3->self, no cast, single-target
    PillarOfMercy = 5866, // Helper->self, 4.5s cast, range 5 ???
    PillarOfMercyTelegraph = 5579, // Helper->self, 5.0s cast, range 5 circle
    PillarOfMercyKnockback = 5865, // Helper->self, no cast, range 80 ???
    EarthShakerVisual = 5500, // BossP3->self, no cast, single-target
    EarthShaker = 5863, // Helper->self, no cast, range 60+R ?-degree cone
    Malkuth = 5867, // BossP3->self, 6.0s cast, range 80+R circle
    Revelation = 5868, // StormOfWords->self, 15.0s cast, range 80+R circle
    Yesod = 5864, // Helper->self, 3.0s cast, range 4 circle
    PillarOfSeverityVisual = 5509, // BossP3->self, no cast, single-target
    ImpactOfHod = 5932, // Helper->self, no cast, range 90 circle
    Ascension = 5869, // CoronalWind->self, 6.0s cast, range 6 circle
    PillarOfSeverity = 5870, // Helper->self, no cast, range 90 ???
    DaatMT = 5857, // BossP3->players, 6.0s cast, range 5 circle
    DaatRandom = 5858, // BossP3->players, no cast, range 5 circle
    GevurahChesed = 5496, // BossP3->self, 5.0s cast, single-target, Life Force on the west half, Spirit on the east
    ChesedGevurah = 5497, // BossP3->self, 5.0s cast, single-target, Life Force on the east half, Spirit on the west
    LifeForce = 5861, // Helper->self, no cast, range 80 ???
    Spirit = 5862, // Helper->self, no cast, range 80 ???
    FiendishWailVisual = 5493, // BossP3->self, no cast, single-target
    FiendishWail = 5859, // Helper->self, 4.0s cast, range 5 circle
}

public enum IconID : uint
{
    EarthShaker = 40, // player->self
    Ascension = 62, // CoronalWind->self
    Ratzon = 70, // player->self
    FiendishRage = 72, // player->self
}

public enum SID : uint
{
    VulnerabilityUp = 202, // Boss/Helper->player, extra=0x1/0x7
}

class TripleTrial(BossModule module) : Components.Cleave(module, AID.TripleTrial, new AOEShapeCone(18.5f, 45f.Degrees()));
class Chesed(BossModule module) : Components.SingleTargetCast(module, AID.Chesed);
class Ein(BossModule module) : Components.StandardAOEs(module, AID.Ein, new AOEShapeRect(49.5f, 22.5f));
class Ratzon(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Ratzon, AID.RatzonAOE, 5f, 5.2f);
class FiendishRage(BossModule module) : Components.StackWithIcon(module, (uint)IconID.FiendishRage, AID.FiendishRage, 6f, 5.7f);

class PillarOfMercy(BossModule module) : Components.GroupedAOEs(module, [AID.PillarOfMercy, AID.PillarOfMercyTelegraph], new AOEShapeCircle(5f));
class PillarOfMercyKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.PillarOfMercy, 10f);
class Malkuth(BossModule module) : Components.KnockbackFromCastTarget(module, AID.Malkuth, 15f);
class Yesod(BossModule module) : Components.StandardAOEs(module, AID.Yesod, 4f);
class ChesedGevurah(BossModule module) : Components.RaidwideCast(module, AID.ChesedGevurah);
class GevurahChesed(BossModule module) : Components.RaidwideCast(module, AID.GevurahChesed);
class FiendishWail(BossModule module) : Components.CastTowers(module, AID.FiendishWail, 5f);
class DaatMT(BossModule module) : Components.BaitAwayCast(module, AID.DaatMT, new AOEShapeCircle(5f), true);
class Revelation(BossModule module) : Components.CastHint(module, AID.Revelation, "Kill Storm of Words!", true);

class EarthShaker(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeCone(60.5f, 15f.Degrees()), (uint)IconID.EarthShaker, AID.EarthShaker, 4.9f)
{
    public override Actor? BaitSource(Actor target) => ((T05Sephirot)Module).BossP3();
}

class DaatSpread(BossModule module) : Components.GenericStackSpread(module)
{
    private int _randomHits;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.DaatMT)
        {
            var activation = Module.CastFinishAt(spell, 1.1f);
            Spreads.AddRange(Raid.WithoutSlot().Select(p => new Spread(p, 5, activation)));
            _randomHits = 0;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.DaatRandom && ++_randomHits >= 3)
            Spreads.Clear();
    }
}

class Ascension(BossModule module) : Components.SimpleGenericAOE(module, AID.Ascension, new AOEShapeCircle(5), invertedText: "Stand in the Ascension circle!")
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action == WatchedAction)
            Predicted = new(Shape, caster.Position, default, Module.CastFinishAt(spell), ArenaColor.SafeFromAOE, Inverted: true);
    }
}

class StormOfWords(BossModule module) : Components.Adds(module, (uint)OID.StormOfWords, 3);
class Binah(BossModule module) : Components.Adds(module, (uint)OID.Binah, 2);
class Cochma(BossModule module) : Components.Adds(module, (uint)OID.Cochma, 1);

class T05SephirotStates : StateMachineBuilder
{
    public T05SephirotStates(T05Sephirot module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Ascension>()
            .ActivateOnEnter<TripleTrial>()
            .ActivateOnEnter<Chesed>()
            .ActivateOnEnter<Ein>()
            .ActivateOnEnter<Ratzon>()
            .ActivateOnEnter<FiendishRage>()
            .ActivateOnEnter<PillarOfMercy>()
            .ActivateOnEnter<PillarOfMercyKnockback>()
            .ActivateOnEnter<Malkuth>()
            .ActivateOnEnter<Yesod>()
            .ActivateOnEnter<ChesedGevurah>()
            .ActivateOnEnter<GevurahChesed>()
            .ActivateOnEnter<FiendishWail>()
            .ActivateOnEnter<DaatMT>()
            .ActivateOnEnter<DaatSpread>()
            .ActivateOnEnter<Revelation>()
            .ActivateOnEnter<EarthShaker>()
            .ActivateOnEnter<StormOfWords>()
            .ActivateOnEnter<Binah>()
            .ActivateOnEnter<Cochma>()
            .Raw.Update = () => module.BossP3()?.IsDeadOrDestroyed ?? false;
    }
}

[ModuleInfo(Contributors = "LTS & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 134, NameID = 4776)]
public class T05Sephirot(ModuleInit init) : BossModule(init, default, new ArenaBoundsCircle(20f))
{
    private Actor? _bossP3;
    public Actor? BossP3() => _bossP3;

    protected override void UpdateModule()
    {
        _bossP3 ??= Enemies(OID.BossP3).FirstOrDefault();
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor.IsDestroyed ? _bossP3 : PrimaryActor, ArenaColor.Enemy);
    }
}
