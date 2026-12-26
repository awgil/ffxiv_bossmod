namespace BossMod.Heavensward.Raid.A8NOnslaughter;

public enum OID : uint
{
    Boss = 0x15D4, // R6.400, x1, Onslaughter; leaves at ~1 HP, comes back for one Mega Beam in the split
    Helper = 0x15DF, // R0.500, x30, mixed types
    SteamRegulatorA = 0x15D6, // R1.000, x0 (spawn during fight)
    SteamRegulatorB = 0x15D7, // R1.000, x0 (spawn during fight)
    Blaster = 0x15D8, // R2.250, x0 (spawn during fight)
    BlasterMirage = 0x15D9, // R2.250, x0 (spawn during fight)
    Vortexer = 0x15DA, // R2.250, x0 (spawn during fight)
    Swindler = 0x15DB, // R2.250, x0 (spawn during fight)
    Brawler = 0x15DC, // R2.250, x0 (spawn during fight)
    BruteJustice = 0x15DD, // R5.400, x0 (spawn during fight)
    SteamBomb = 0x15DE, // R1.000, x0 (spawn during fight)
    SludgeVoidzone = 0x1E958C, // R0.500, x0 (spawn during fight), EventObj type
    IceVoidzone = 0x1E958D, // R0.500, x0 (spawn during fight), EventObj type
    Floor = 0x1E9FC8, // R2.000, x1, EventObj type, the panel controller at the centre (same as A6N)
    Actor1e9fcd = 0x1E9FCD, // R2.000, x1, EventObj type
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    Exit1 = 0x1E9941, // R2.000, x1, EventObj type
}

public enum AID : uint
{
    Discharge = 5934, // Boss->player, no cast, single-target
    HydrothermalMissile = 5935, // Boss->player, no cast, range 3 circle
    PerpetualRay = 5936, // Boss->player, 4.0s cast, single-target
    SeedOfTheSky = 5937, // Helper->self, 3.0s cast, range 5 circle
    MegaBeam = 5938, // Boss->self, 4.0s cast, range 70+R width 6 rect
    Execution = 5682, // Boss->self, 3.0s cast, single-target, summons the regulators
    Explosion = 5939, // SteamRegulator->self, no cast, range 4 circle
    RetributionA = 5940, // SteamRegulatorA->self, no cast, range 100 circle
    RetributionB = 5941, // SteamRegulatorB->self, no cast, range 100 circle
    HundredMegatonzeShock = 5942, // Boss->self, no cast, range 80+R circle (split, proximity)
    Drop = 5686, // Helper->self, 3.0s cast, range 80+R circle (split, no damage)

    AutoAttackBlaster = 5943, // Blaster->player, no cast, single-target
    BruteForceBlaster = 5944, // Blaster->player, no cast, single-target
    MindBlast = 5945, // Blaster->self, no cast, range 80+R circle
    Mirage = 5960, // BlasterMirage->location, no cast, range 5 circle
    Supercharge = 5961, // BlasterMirage->self, 5.0s cast, range 70+R width 5 rect

    AutoAttackBrawler = 5946, // Brawler->player, no cast, single-target
    MagickedMarkBrawler = 5947, // Brawler->player, no cast, single-target
    Attachment = 5692, // Brawler->self, no cast, single-target
    SingleBuster = 5948, // Brawler->self, no cast, range 70+R width 8 rect
    DoubleBuster = 5949, // Brawler->self, no cast, range 70+R width 16 rect

    AutoAttackSwindler = 5950, // Swindler->player, no cast, single-target
    MagickedMarkSwindler = 5951, // Swindler->player, no cast, single-target
    Height = 5952, // Swindler->self, 5.0s cast, single-target
    HeightError = 5953, // Helper->player, no cast, single-target
    Enumeration = 5954, // Helper->self, no cast, range 5 circle

    AutoAttackVortexer = 5955, // Vortexer->player, no cast, single-target
    BruteForceVortexer = 5956, // Vortexer->player, no cast, single-target
    BallisticMissile = 5712, // Vortexer->self, no cast, single-target
    EarthMissile = 5957, // Helper->location, 3.0s cast, range 5 circle
    IceMissile = 5958, // Helper->player, no cast, range 6 circle
    SuperCyclone = 5959, // Vortexer->self, 3.0s cast, range 80+R circle

    Minefield = 5962, // Helper->location, 3.0s cast, range 5 circle
    Mine = 5963, // SteamBomb->self, no cast, range 12 circle

    AutoAttack = 5964, // BruteJustice->player, no cast, single-target
    Flarethrower = 5965, // BruteJustice->self, no cast, range 31+R 90-degree cone
    DoubleRocketPunch = 5966, // BruteJustice->players, 4.0s cast, range 3 circle
    MegaBeamBJ = 5967, // BruteJustice->self, 4.0s cast, range 70+R width 6 rect
    SuperJump = 5968, // BruteJustice->players, 4.0s cast, range 10 circle
    ApocalypticRayVisual = 5969, // BruteJustice->self, 3.0s cast, single-target
    ApocalypticRay = 5970, // Helper->self, no cast, range 25+R 90-degree cone
    ShortNeedle = 5971, // Helper->self, no cast, range 80 circle
    LongNeedlePuddle = 5972, // Helper->location, 3.0s cast, range 6 circle
    LongNeedleStack = 5973, // Helper->players, no cast, range 6 circle
    JKick = 5974, // BruteJustice->self, no cast, range 80+R circle
    FinalSentence = 5975, // BruteJustice->self, no cast, enrage
    Transform = 5976, // Helper->self, no cast, range 80 circle
    MissileCommand = 5736, // BruteJustice->self, no cast, single-target
}

public enum SID : uint
{
    MagicVulnerabilityUp = 658, // Boss->player, extra=0x1
    Sludge = 287, // none->player, extra=0x0
    Leaden = 67, // none->player, extra=0x1E
    Frostbite = 285, // none->player, extra=0x0
    AlliedArithmeticks = 1020, // none->Swindler, extra=0x0
    LowArithmeticks = 1021, // none->player, extra=0x0, stand high
    HighArithmeticks = 1022, // none->player, extra=0x0, stand low
    MagneticLevitation = 1044, // none->player, extra=0x1E
    VulnerabilityUp = 202, // Helper->player, extra=0x1
}

public enum IconID : uint
{
    Mirage = 8, // player->self
    Height = 37, // player->self
    LongNeedle = 62, // player->self
    Enumeration2 = 64, // player->self
    Enumeration3 = 65, // player->self
    Enumeration4 = 66, // player->self
    IceMissile = 67, // player->self
}

class PerpetualRay(BossModule module) : Components.SingleTargetCast(module, AID.PerpetualRay);
class SeedOfTheSky(BossModule module) : Components.StandardAOEs(module, AID.SeedOfTheSky, 5f);
class MegaBeam(BossModule module) : Components.StandardAOEs(module, AID.MegaBeam, new AOEShapeRect(76.4f, 3f));

class HydrothermalMissile(BossModule module) : TimedTankBait(module, AID.HydrothermalMissile, new AOEShapeCircle(3f), true)
{
    private int _beams;
    private bool _started;

    protected override Actor? Source => Module.PrimaryActor;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.PerpetualRay:
                Expect(5.1f);
                Expect(8.3f);
                break;
            case AID.Execution:
                Expect(4.1f);
                break;
            case AID.MegaBeam:
                if (++_beams == 2)
                    Expect(3.2f);
                break;
        }
    }

    public override void Update()
    {
        if (!_started)
        {
            _started = true;
            Expect(6.2f);
        }
        base.Update();
    }
}

class SteamRegulators(BossModule module) : BossComponent(module)
{
    private static readonly uint[] _oids = [(uint)OID.SteamRegulatorA, (uint)OID.SteamRegulatorB];
    private DateTime _explode;

    private bool AnyAlive => _oids.SelectMany(Module.Enemies).Any(a => !a.IsDeadOrDestroyed && a.HPMP.CurHP > 0);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Execution)
            _explode = WorldState.FutureTime(22.1f);
        else if (spell.Action.ID is (uint)AID.RetributionA or (uint)AID.RetributionB)
            _explode = default;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (!AnyAlive)
            return;
        var left = (_explode - WorldState.CurrentTime).TotalSeconds;
        hints.Add(left > 0 ? $"Kill the Steam Regulators! ({left:f0}s)" : "Kill the Steam Regulators!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_explode > WorldState.CurrentTime && AnyAlive)
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), _explode);
    }
}

class A8NOnslaughterStates : StateMachineBuilder
{
    public A8NOnslaughterStates(BossModule module) : base(module)
    {
        SimplePhase(0, id => SimpleState(id, 10000f, "Enrage")
            .ActivateOnEnter<HydrothermalMissile>()
            .ActivateOnEnter<PerpetualRay>()
            .ActivateOnEnter<SeedOfTheSky>()
            .ActivateOnEnter<MegaBeam>()
            .ActivateOnEnter<SteamRegulators>()
            .ActivateOnEnter<Attachment>()
            .ActivateOnEnter<EarthMissile>()
            .ActivateOnEnter<Sludge>()
            .ActivateOnEnter<IcePatch>()
            .ActivateOnEnter<IceMissile>()
            .ActivateOnEnter<SuperCyclone>()
            .ActivateOnEnter<SuperCycloneKnockback>()
            .ActivateOnEnter<MindBlast>()
            .ActivateOnEnter<Mirage>()
            .ActivateOnEnter<Supercharge>()
            .ActivateOnEnter<Height>()
            .ActivateOnEnter<Enumeration>(), "Onslaughter and robots")
            .Raw.Update = () => module.Enemies(OID.BruteJustice).Count != 0;
        SimplePhase(1, id => SimpleState(id, 10000f, "Enrage")
            .ActivateOnEnter<Transform>()
            .ActivateOnEnter<DoubleRocketPunch>()
            .ActivateOnEnter<LongNeedlePuddle>()
            .ActivateOnEnter<LongNeedleStack>()
            .ActivateOnEnter<Flarethrower>()
            .ActivateOnEnter<ApocalypticRay>()
            .ActivateOnEnter<SuperJump>()
            .ActivateOnEnter<ShortNeedle>()
            .ActivateOnEnter<MegaBeamBJ>()
            .ActivateOnEnter<JKick>()
            .ActivateOnEnter<Minefield>()
            .ActivateOnEnter<SteamBomb>()
            .ActivateOnEnter<EarthMissile>()
            .ActivateOnEnter<Sludge>()
            .ActivateOnEnter<IcePatch>()
            .ActivateOnEnter<IceMissile>()
            .ActivateOnEnter<SuperCyclone>()
            .ActivateOnEnter<SuperCycloneKnockback>()
            .ActivateOnEnter<Attachment>()
            .ActivateOnEnter<Mirage>()
            .ActivateOnEnter<Supercharge>()
            .ActivateOnEnter<Height>()
            .ActivateOnEnter<Enumeration>()
            .ActivateOnEnter<HundredMegatonzeShock>()
            .ActivateOnEnter<MegaBeam>(), "Brute Justice")
            .Raw.Update = () => module.Enemies(OID.BruteJustice).All(a => a.IsDeadOrDestroyed);
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 139, NameID = 4707)]
public class A8NOnslaughter(ModuleInit init) : BossModule(init, default, Robots.Bounds)
{
    private static readonly uint[] _regulators = [(uint)OID.SteamRegulatorA, (uint)OID.SteamRegulatorB];

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var e in hints.PotentialTargets)
        {
            e.Priority = e.Actor.OID switch
            {
                (uint)OID.SteamRegulatorA or (uint)OID.SteamRegulatorB => 2,
                (uint)OID.Blaster or (uint)OID.Vortexer or (uint)OID.Swindler or (uint)OID.Brawler => 1,
                _ => e.Priority
            };
        }
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actors(Enemies(OID.Boss), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.BruteJustice), ArenaColor.Enemy);
        Arena.Actors(Robots.All.SelectMany(Enemies), ArenaColor.Enemy);
        Arena.Actors(_regulators.SelectMany(Enemies), ArenaColor.Enemy);
    }
}
