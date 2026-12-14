namespace BossMod.Stormblood.Alliance.A33ThunderGod;

public enum OID : uint
{
    Boss = 0x25D7, // R19.880, x1
    Helper = 0x233C, // R0.500, x39, mixed types
    EphemeralKnight = 0x25D8, // R7.100, x3
    Icewolf = 0x25D9, // R2.000, x0 (spawn during fight)
    QuestionMark = 0x261E, // R14.000, x3, who knows

    ShadowbladePuddle = 0x1EAA54,
    DuskbladeTower = 0x1EAA55
}

public enum AID : uint
{
    AutoAttackVisual = 14151, // Boss->self, no cast, single-target
    AutoAttack = 14152, // Helper->player, no cast, single-target
    CleansingStrike = 14161, // Boss->self, 3.0s cast, range 40 circle, doom
    TGHolySwordTriple1 = 14153, // Boss->self, 6.0s cast, single-target
    TGHolySwordTriple2 = 14154, // Boss->self, 6.0s cast, single-target
    HallowedBolt = 14155, // Helper->self, no cast, range 15 circle
    TGHolySwordDonut = 14160, // Boss->self, 6.0s cast, single-target
    JudgmentBlade = 15060, // Helper->self, no cast, range 20-35 donut
    TGHolySwordCircle = 14159, // Boss->self, 6.0s cast, single-target
    NorthswainsStrike = 15059, // Helper->self, no cast, range 26 circle
    TGHolySwordTripleSlow1 = 14156, // Boss->self, 8.0s cast, single-target
    TGHolySwordTripleSlow2 = 14157, // Boss->self, 8.0s cast, single-target
    DivineRuination = 14158, // Helper->self, no cast, range 16 circle
    ShadowbladeCast = 14173, // Boss->self, 8.0s cast, single-target
    ShadowbladeSpawn = 14174, // Helper->players, no cast, range 5 circle
    ShadowbladeHit = 14175, // Helper->self, no cast, range 1 circle
    ShadowbladeExplosion = 14176, // Helper->self, no cast, range 70 circle, puddle overlap
    CrushHelmCast = 14162, // Boss->self, 6.0s cast, single-target
    CrushHelmInitial = 14163, // Helper->player, no cast, single-target
    CrushHelmLast = 14164, // Helper->player, no cast, single-target
    DuskbladeRaidwide = 14177, // Boss->self, 10.0s cast, range 70 circle
    CrushWeaponCast = 14165, // Boss->self, 4.0s cast, single-target
    CrushWeaponFirst = 14166, // Helper->self, 4.0s cast, range 6 circle
    CrushWeaponRest = 14167, // Helper->self, no cast, range 6 circle
    Colosseum = 14178, // Boss->self, no cast, range 40 circle, triggers GimmickJump + intermission arena
    EphemeralKnightAuto = 870, // 25D8->player, no cast, single-target
    HallowedBoltCast = 14181, // 25D8->self, 5.0s cast, single-target
    HallowedBoltInside = 14182, // Helper->self, 5.0s cast, range 15 circle
    HallowedBoltOutside = 14183, // Helper->self, 5.0s cast, range 15-30 donut
    HallowedBoltStack = 14184, // Helper->players, no cast, range 6 circle
    IntermissionUnk1 = 14059, // Helper->self, no cast, single-target
    IntermissionUnk2 = 14372, // Helper->self, no cast, single-target
    BalanceAsunderVisual = 14186, // Boss->self, no cast, single-target
    BalanceAsunder = 14187, // Helper->self, no cast, range 40 circle
    CrushArmorCast = 14168, // Boss->self, 5.0s cast, single-target
    CrushArmorHit = 14169, // Helper->player, no cast, single-target
    CrushAccessoryCast = 14170, // Boss->self, 8.0s cast, single-target
    CrushAccessory = 14171, // Helper->self, 8.0s cast, range 5-20 donut
    DivineRuinationIntermissionCast = 14179, // _Gen_EphemeralKnight->self, 5.0s cast, single-target
    DivineRuinationIntermissionHit = 14180, // Helper->self, no cast, range 70 width 6 rect
    Burst = 14172, // _Gen_Icewolf->self, 24.0s cast, range 70 circle
}

public enum SID : uint
{
    Doom = 1769, // Boss->player, extra=0x0
    PhysicalVulnerabilityUp1 = 200, // Helper->player, extra=0x1/0x2/0x3/0x4
    Bleeding = 643, // Helper->player, extra=0x2, applied by shadowblade explosion
    Electrocution = 271, // Helper->player, extra=0x0
    MagicVulnerabilityUp = 1138, // Helper->player, extra=0x0
    PhysicalVulnerabilityUp2 = 695, // Helper->player, extra=0x0
}

public enum IconID : uint
{
    Shadowblade = 170, // player->self
    CrushWeapon = 197, // player->self
    HallowedBoltDonut = 23, // player->self
    HallowedBoltStack = 62, // player->self
}

public enum TetherID : uint
{
    CrushArmor = 84, // Helper->player
}

class ShadowbladeBait(BossModule module) : Components.BaitAwayIcon(module, new AOEShapeCircle(12), (uint)IconID.Shadowblade, AID.ShadowbladeSpawn, 8.2f, true)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var b in CurrentBaits)
            if (b.Target == actor)
                hints.AddForbiddenZone(ShapeDistance.Circle(Arena.Center, 32), b.Activation);
    }
}

class ShadowbladePuddle(BossModule module) : Components.Voidzone(module, 12, OID.ShadowbladePuddle, m => m.TimelineState == 4);

class CrushHelm(BossModule module) : Components.CastCounter(module, AID.CrushHelmLast)
{
    DateTime TankbusterAt;

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (TankbusterAt != default)
            hints.Add("Tankbuster");
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.CrushHelmInitial && TankbusterAt == default)
            TankbusterAt = WorldState.FutureTime(7.1f);

        if ((AID)spell.Action.ID == AID.CrushHelmLast)
            TankbusterAt = default;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (TankbusterAt != default)
            hints.AddPredictedDamage(Raid.WithSlot().WhereActor(a => a.Role == Role.Tank).Mask(), TankbusterAt, AIHints.PredictedDamageType.Tankbuster);
    }
}

class CrushHelmVuln(BossModule module) : Components.CleanseHint(module, (uint)SID.PhysicalVulnerabilityUp1, hint: "Cleanse tank(s)!", minStacks: 4);

class Duskblade(BossModule module) : Components.RaidwideCast(module, AID.DuskbladeRaidwide);
class DuskbladeTower(BossModule module) : Components.GenericTowers(module)
{
    DateTime Activation;

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if ((OID)actor.OID == OID.DuskbladeTower && actor.TimelineState == 1)
            Towers.Add(new(actor.Position, 3, 3, 8, activation: Activation));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.DuskbladeRaidwide)
        {
            Activation = Module.CastFinishAt(spell);
            foreach (ref var t in Towers.AsSpan())
                t.Activation = Activation;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.DuskbladeRaidwide)
            Towers.Clear();
    }
}

class CrushWeapon : Components.StandardChasingAOEs
{
    DateTime FirstCastStart;

    public CrushWeapon(BossModule module) : base(module, new AOEShapeCircle(6), AID.CrushWeaponFirst, AID.CrushWeaponRest, 5, 0.7f, 4)
    {
        ExcludedTargets = new(~0ul);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if ((IconID)iconID == IconID.CrushWeapon)
        {
            ExcludedTargets.Clear(Raid.FindSlot(actor.InstanceID));
            if (FirstCastStart == default)
                FirstCastStart = WorldState.FutureTime(4.1f);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);

        if (FirstCastStart != default)
            foreach (var (_, player) in Raid.WithSlot().ExcludedFromMask(ExcludedTargets))
                Arena.AddCircle(player.Position, 6, ArenaColor.Danger);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);

        if (spell.Action == ActionFirst)
            FirstCastStart = default;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        var home = A33ThunderGod.GetHomePos(Raid.Members[slot].Alliance);
        if (home == default)
            return;

        if (!ExcludedTargets[slot] && FirstCastStart != default)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(home, 3), FirstCastStart);
        else if (Chasers.Any(c => c.NumRemaining == 4 && c.Target == actor))
        {
            // i arbitrarily decree that the target should start on the party "home" space and dodge to the left, while the rest of the party stands on the right
            // (the standard pf strat is "good luck")
            var safeSide = (Arena.Center - home).Normalized().OrthoL();
            hints.AddForbiddenZone(ShapeDistance.HalfPlane(home, safeSide), DateTime.MaxValue);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);

        if (spell.Action == ActionRest && Chasers.Count == 0)
            ExcludedTargets = new(~0ul);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => FirstCastStart != default && !ExcludedTargets[playerSlot]
            ? PlayerPriority.Danger
            : base.CalcPriority(pcSlot, pc, playerSlot, player, ref customColor);
}

class Bounds(BossModule module) : BossComponent(module)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Colosseum)
            Arena.Bounds = A33ThunderGod.IntermissionBounds;

        if ((AID)spell.Action.ID == AID.BalanceAsunder)
            Arena.Bounds = A33ThunderGod.DefaultBounds;
    }
}

class EphemeralKnight(BossModule module) : Components.Adds(module, (uint)OID.EphemeralKnight);

class HallowedBoltInner(BossModule module) : Components.StandardAOEs(module, AID.HallowedBoltInside, 15);
class HallowedBoltOuter(BossModule module) : Components.StandardAOEs(module, AID.HallowedBoltOutside, new AOEShapeDonut(15, 30));
class HallowedBoltStack(BossModule module) : Components.StackWithIcon(module, (uint)IconID.HallowedBoltStack, AID.HallowedBoltStack, 6, 5.1f, 6);
class BalanceAsunder(BossModule module) : Components.RaidwideInstant(module, AID.BalanceAsunder, 10.2f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);

        if ((AID)spell.Action.ID == AID.BalanceAsunderVisual)
            Activation = WorldState.FutureTime(Delay);
    }
}

class CrushArmor(BossModule module) : BossComponent(module)
{
    DateTime NextHit;

    readonly DateTime[] ExpireAt = new DateTime[PartyState.MaxAllianceSize];

    readonly List<(Actor From, Actor To)> Tethers = [];

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID == TetherID.CrushArmor)
        {
            if (NextHit == default)
                NextHit = WorldState.FutureTime(5.1f);

            if (WorldState.Actors.Find(tether.Target) is { } target)
                Tethers.Add((source, target));
        }
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID == TetherID.CrushArmor)
        {
            Tethers.RemoveAll(t => t.From == source);
            if (Tethers.Count == 0)
                NextHit = default;
        }
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.PhysicalVulnerabilityUp2 && Raid.TryFindSlot(actor, out var slot))
            ExpireAt[slot] = status.ExpireAt;
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.PhysicalVulnerabilityUp2 && Raid.TryFindSlot(actor, out var slot))
            ExpireAt[slot] = default;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Tethers.Any(t => t.To == actor) && ExpireAt[slot] != default)
            hints.Add("Pass tether!");
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (from, to) in Tethers)
        {
            if (Arena.Config.ShowOutlinesAndShadows)
                Arena.AddLine(from.Position, to.Position, 0xff000000, 2);
            Arena.AddLine(from.Position, to.Position, ArenaColor.Danger);
        }
    }
}

class CrushAccessory(BossModule module) : Components.StandardAOEs(module, AID.CrushAccessory, new AOEShapeDonut(5, 20));

class IcePuddles(BossModule module) : Components.GenericAOEs(module, AID.CrushAccessory)
{
    bool Active;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (!Active)
            yield break;

        yield return new(new AOEShapeDonut(5, 20), new(-567, -600));
        yield return new(new AOEShapeDonut(5, 20), new(-616.5f, -571.4f));
        yield return new(new AOEShapeDonut(5, 20), new(-616.5f, -628.6f));
        yield return new(new AOEShapeDonut(5, 20), new(-583.5f, -628.6f));
        yield return new(new AOEShapeDonut(5, 20), new(-583.5f, -571.4f));
        yield return new(new AOEShapeDonut(5, 20), new(-633, -600));
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID == 0x1EA1A1 && actor.TimelineState == 4)
            Active = false;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
            Active = true;
    }
}

class Icewolf(BossModule module) : Components.Adds(module, (uint)OID.Icewolf);

class A33ThunderGodStates : StateMachineBuilder
{
    public A33ThunderGodStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Bounds>()
            .ActivateOnEnter<TGHallowedBolt>()
            .ActivateOnEnter<TGJudgmentBlade>()
            .ActivateOnEnter<TGNorthswainsStrike>()
            .ActivateOnEnter<TGDivineRuination>()
            .ActivateOnEnter<ShadowbladeBait>()
            .ActivateOnEnter<ShadowbladePuddle>()
            .ActivateOnEnter<CrushHelm>()
            .ActivateOnEnter<CrushHelmVuln>()
            .ActivateOnEnter<Duskblade>()
            .ActivateOnEnter<DuskbladeTower>()
            .ActivateOnEnter<CrushWeapon>()
            .ActivateOnEnter<EphemeralKnight>()
            .ActivateOnEnter<HallowedBoltInner>()
            .ActivateOnEnter<HallowedBoltOuter>()
            .ActivateOnEnter<HallowedBoltStack>()
            .ActivateOnEnter<BalanceAsunder>()
            .ActivateOnEnter<CrushArmor>()
            .ActivateOnEnter<CrushAccessory>()
            .ActivateOnEnter<IcePuddles>()
            .ActivateOnEnter<Icewolf>()
            .Raw.Update = () => Module.PrimaryActor is { HPMP.CurHP: 1, IsTargetable: false };
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 636, NameID = 7899)]
public class A33ThunderGod(ModuleInit init) : BossModule(init, new(-600, -600), DefaultBounds)
{
    public static readonly ArenaBoundsCustom DefaultBounds = MakeBounds();
    public static readonly ArenaBounds IntermissionBounds = new ArenaBoundsCircle(35.5f);

    static ArenaBoundsCustom MakeBounds()
    {
        var platform = CurveApprox.Circle(9.6f, 0.05f);
        var starting = 90;
        var clipper = new PolygonClipper();
        var platforms = new RelSimplifiedComplexPolygon();
        for (var i = 0; i < 6; i++)
            platforms.Parts.Add(new([.. platform.Select(p => p + (starting + 60 * i).Degrees().ToDirection() * 25)]));

        // please avert your eyes
        List<WPos> bridgeAbs = [
            new(-600, -579.7298f),
            new(-598.51733f, -579.9248f), new(-597.07306f, -581.2062f),
            new(-596, -573.1124f), new(-597.7342f, -573.97614f),
            new(-600, -573.67786f),
            new(-602.2658f, -573.97614f), new(-604, -573.1124f),
            new(-602.92694f, -581.2062f), new(-601.48267f, -579.9248f)
        ];

        var b23 = bridgeAbs[2] - bridgeAbs[1];
        bridgeAbs[2] = bridgeAbs[1] + b23 * 2;
        var b43 = bridgeAbs[3] - bridgeAbs[4];
        bridgeAbs[3] = bridgeAbs[4] + b43 * 2;
        var b67 = bridgeAbs[7] - bridgeAbs[6];
        bridgeAbs[7] = bridgeAbs[6] + b67 * 2;
        var b98 = bridgeAbs[8] - bridgeAbs[9];
        bridgeAbs[8] = bridgeAbs[9] + b98 * 2;

        bridgeAbs.Reverse();

        var bridgeS = ShrinkPoly.Shrink(bridgeAbs.Select(s => s - new WPos(-600, -600)), 0.4f);

        for (var i = 0; i < 6; i++)
            platforms = clipper.Union(new(platforms), new(bridgeS.Select(p => p.Rotate((60 * i).Degrees()))));

        return new(34.5f, platforms);
    }

    protected override void CalculateModuleAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.CalculateModuleAIHints(slot, actor, assignment, hints);

        var home = GetHomePos(Raid.Members[slot].Alliance);
        if (home != default)
            hints.GoalZones.Add(AIHints.GoalSingleTarget(home, 22, 0.5f));
    }

    public static WPos GetHomePos(AllianceLetter l)
    {
        var center = new WPos(-600, -600);
        float? angle = l switch
        {
            AllianceLetter.A => -120,
            AllianceLetter.B => 0,
            AllianceLetter.C => 120,
            _ => null
        };
        if (angle.HasValue)
            return center + angle.Value.Degrees().ToDirection() * 22;

        return default;
    }

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        if (PrimaryActor.IsTargetable)
            Arena.ActorInsideBounds(PrimaryActor.Position, PrimaryActor.Rotation, ArenaColor.Enemy);
    }
}
