namespace BossMod.RealmReborn.Dungeon.D27SastashaHard.D273Kraken;

public enum OID : uint
{
    Boss = 0xCC0, // R18.000, x1, at the deck's west edge
    Tentacle = 0xCC1, // R7.500, x4, two per wave
    KrakensArm = 0xCC2, // R7.200, x12, two to four per wave
    Waterspout = 0xE10, // R1.000, two at a time, on a player ~1s after Stranger Tides
}

public enum AID : uint
{
    InkJet = 3069, // Boss->self, 3.0s cast, range 16+R 120-degree cone
    InkBlot = 3070, // Boss->location, 2.5s cast, range 5 circle
    Wallop = 3071, // Tentacle->player, no cast, single-target, stuns (149) a player who comes close, then the grab chain
    Strangle = 3072, // Tentacle->player, no cast, single-target
    Seize = 3073, // Tentacle->player, no cast, single-target, Fetters (504)
    Hurl = 3074, // Tentacle->self, no cast, throws the seized player
    WaterCannon = 3075, // Tentacle->player, no cast, single-target
    ArmWallop = 3076, // KrakensArm->self, no cast, range 20+R width 8 rect, at its target
    Clearout = 3077, // KrakensArm->self, no cast, range 13+R cone, at its target
    StrangerTides = 3266, // Boss->self, 3.0s cast, no damage; a new wave of arms and tentacles ~8s later, or a pair of Waterspouts
    WorldsEnd = 3267, // Waterspout->self, no cast, hits the player it spawned on (2.8-14.3y away, never missed), then it dies
}

public enum SID : uint
{
    Blind = 571, // Boss->player, from Ink Jet
}

class InkJet(BossModule module) : Components.StandardAOEs(module, AID.InkJet, new AOEShapeCone(34, 60.Degrees()));
class InkBlot(BossModule module) : Components.StandardAOEs(module, AID.InkBlot, 5);
class ArmAttacks(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeRect _line = new(27.2f, 4);
    private static readonly AOEShapeCone _cone = new(20.2f, 50.Degrees());
    private readonly Dictionary<ulong, (DateTime Next, float Interval, bool Cones)> _arms = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var arm in Module.Enemies(OID.KrakensArm).Where(a => !a.IsDead))
        {
            if (!_arms.TryGetValue(arm.InstanceID, out var a) || a.Next > WorldState.FutureTime(2) || WorldState.Actors.Find(arm.TargetID) is not { } target)
                continue;
            var dir = Angle.FromDirection(target.Position - arm.Position);
            yield return new(_line, arm.Position, dir, a.Next, Risky: target != actor);
            if (a.Cones)
                yield return new(_cone, arm.Position, dir, a.Next, Risky: target != actor);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.KrakensArm)
            _arms[actor.InstanceID] = (WorldState.FutureTime(4), 6.1f, false);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.ArmWallop or AID.Clearout && _arms.TryGetValue(caster.InstanceID, out var a))
        {
            var cones = a.Cones || (AID)spell.Action.ID == AID.Clearout || Module.Enemies(OID.KrakensArm).Count(e => !e.IsDead) >= 5;
            var interval = cones ? 2.2f : a.Interval;
            _arms[caster.InstanceID] = (WorldState.FutureTime(interval), interval, cones);
        }
    }
}
class StrangerTides(BossModule module) : Components.CastHint(module, AID.StrangerTides, "")
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Active)
        {
            var arms = Module.Enemies(OID.KrakensArm).Count(a => !a.IsDead);
            hints.Add(arms > 0 ? $"New wave soon; {arms} arm{(arms > 1 ? "s" : "")} still up, expect Waterspouts" : "New wave soon");
        }
    }
}

class WorldsEnd(BossModule module) : Components.CastCounter(module, AID.WorldsEnd)
{
    private readonly List<(Actor Spout, Actor? Target, DateTime At)> _spouts = [];

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Waterspout)
            _spouts.Add((actor, Raid.WithoutSlot().MinBy(p => (p.Position - actor.Position).LengthSq()), WorldState.FutureTime(1.8f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.WorldsEnd)
        {
            ++NumCasts;
            _spouts.RemoveAll(s => s.Spout == caster);
        }
    }

    public override void Update() => _spouts.RemoveAll(s => s.Spout.IsDestroyed || WorldState.CurrentTime > s.At.AddSeconds(2));

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_spouts.Count > 0)
            hints.Add($"World's End on {_spouts[0].Target?.Name ?? "someone"}: {_spouts.Count} hit{(_spouts.Count > 1 ? "s" : "")}, can't be dodged");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var g in _spouts.GroupBy(s => s.Target))
        {
            var target = g.Key == null ? -1 : Raid.FindSlot(g.Key.InstanceID);
            if (target >= 0)
                hints.AddPredictedDamage(new BitMask().WithBit(target), g.Min(s => s.At), AIHints.PredictedDamageType.Raidwide, g.Count(), g.Max(s => s.At));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var s in _spouts)
            Arena.Actor(s.Spout, ArenaColor.Danger, true);
    }
}
class Arms(BossModule module) : Components.Adds(module, (uint)OID.KrakensArm, 2);
class Tentacles(BossModule module) : Components.Adds(module, (uint)OID.Tentacle, 1);

class Blind(BossModule module) : Components.CleanseHint(module, (uint)SID.Blind, hint: "Esuna Blind!");

class D273KrakenStates : StateMachineBuilder
{
    public D273KrakenStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<InkJet>()
            .ActivateOnEnter<InkBlot>()
            .ActivateOnEnter<ArmAttacks>()
            .ActivateOnEnter<StrangerTides>()
            .ActivateOnEnter<WorldsEnd>()
            .ActivateOnEnter<Arms>()
            .ActivateOnEnter<Tentacles>()
            .ActivateOnEnter<Blind>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 28, NameID = 2904)]
public class D273Kraken(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-322, 310);
    private static readonly ArenaBoundsCustom ArenaShape = new(59, new([new RelPolygonWithHoles([new(24.71f, -31.75f), new(26.4f, -30.31f), new(27f, -29.76f), new(27.27f, -29.71f), new(27.86f, -29f), new(28.71f, -27.98f), new(29.16f, -26.14f), new(30.94f, -25.64f), new(31.5f, -22.29f), new(31.5f, -15.77f), new(31.75f, -9.49f), new(31.22f, -2.58f), new(28.22f, -2.03f), new(26.13f, -0.17f), new(24.71f, 1.48f), new(24.5f, 2.53f), new(24.74f, 7.11f), new(25.9f, 9.43f), new(27.95f, 11.02f), new(32.11f, 11.62f), new(31.25f, 12.91f), new(31.25f, 16.88f), new(31.75f, 17.88f), new(31.82f, 31f), new(32f, 38.24f), new(32f, 48.97f), new(27.77f, 49.25f), new(-5.78f, 49.25f), new(-5.51f, 45.18f), new(-6.25f, 44.46f), new(-6.25f, 40.39f), new(-7.07f, 39.02f), new(-6.14f, 37.17f), new(-6f, 36.88f), new(-6f, 32.35f), new(-6.23f, 31.82f), new(-6.57f, 31f), new(-6.68f, 30.75f), new(-8.53f, 28.67f), new(-11.1f, 27.5f), new(-14.62f, 27.74f), new(-16.9f, 28.72f), new(-17.21f, 26.48f), new(-17.45f, 26.25f), new(-19.68f, 26.25f), new(-25.35f, 27.54f), new(-26.95f, 26.46f), new(-29.25f, 25.89f), new(-29.25f, 24.21f), new(-27.09f, 22.98f), new(-25.58f, 23.23f), new(-22.86f, 22f), new(-16.79f, 22f), new(-13.71f, 21.76f), new(-12.78f, 20.82f), new(-9.51f, 19.56f), new(-7.65f, 17.93f), new(-5.99f, 14.61f), new(-5.5f, 9.25f), new(-7.21f, 0.23f), new(-8.71f, -1.52f), new(-8.96f, -2.76f), new(-10.31f, -4.11f), new(-13.4f, -6.25f), new(-14.78f, -6.25f), new(-21.26f, -6.99f), new(-26.3f, -6.51f), new(-27.82f, -5.25f), new(-29.77f, -5.25f), new(-30.27f, -6f), new(-31.39f, -6f), new(-30.12f, -11.07f), new(-26.61f, -10.48f), new(-24.46f, -9.53f), new(-22.75f, -10.02f), new(-21f, -9.52f), new(-18.56f, -10.25f), new(-14.49f, -10f), new(-10.18f, -10.24f), new(-7.89f, -12.07f), new(-6.25f, -15.12f), new(-6.25f, -18.9f), new(-7.82f, -22.83f), new(-6.77f, -24.14f), new(-7.01f, -25.76f), new(-6.72f, -27.19f), new(-3.77f, -31.75f), new(1.02f, -31.75f), new(1.25f, -31.4f), new(4.52f, -31.4f), new(4.61f, -31.75f), new(8.31f, -31.75f), new(8.48f, -31.4f), new(8.84f, -30.68f), new(12.01f, -29.89f), new(13.02f, -29.97f), new(15.52f, -30.14f), new(17.8f, -31.2f), new(19.26f, -31.75f), new(19.37f, 32.27f), new(15.86f, 32.49f), new(14.25f, 33.18f), new(12.86f, 34.11f), new(11.93f, 35.51f), new(11.42f, 36.28f), new(10.83f, 37.45f), new(10.75f, 37.62f), new(10.75f, 39.67f), new(11.93f, 43.7f), new(14.48f, 45.78f), new(17.5f, 46.48f), new(21.76f, 45.53f), new(23.33f, 43.97f), new(24.75f, 41.13f), new(24.75f, 38.81f), new(24.5f, 37.74f), new(24.03f, 35.71f), new(22.58f, 33.9f), new(22.19f, 33.41f), new(21.43f, 33.06f), new(19.64f, 32.25f), new(7.45f, 2.96f), new(5.38f, 4.58f), new(3.98f, 6.67f), new(3.75f, 9.25f), new(3.99f, 12.6f), new(5.11f, 14.4f), new(7.21f, 16.03f), new(10.29f, 16.74f), new(13.54f, 16.27f), new(14.93f, 15.35f), new(17.28f, 12.53f), new(17.74f, 10.23f), new(17.5f, 7.86f), new(15.86f, 4.34f), new(13.59f, 2.75f), new(11.96f, 2.75f), new(10.25f, 2.5f), new(8.95f, -28.5f), new(5.71f, -25.26f), new(5.25f, -23.2f), new(5.49f, -19.39f), new(7.1f, -16.63f), new(10.37f, -15f), new(15.28f, -15.23f), new(17.62f, -17.57f), new(18.78f, -18.96f), new(19.24f, -21.02f), new(18.76f, -24.83f), new(17.14f, -27.38f), new(15.45f, -28.5f)], [99, 121, 138])]));

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.KrakensArm), ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.Tentacle), ArenaColor.Enemy);
    }
}
