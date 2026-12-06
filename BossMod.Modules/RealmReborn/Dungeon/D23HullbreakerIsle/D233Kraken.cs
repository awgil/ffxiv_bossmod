namespace BossMod.RealmReborn.Dungeon.D23HullbreakerIsle.D233Kraken;

public enum OID : uint
{
    Boss = 0xB9A, // R18.000, x1, off the south-west, never takes damage
    Geyser = 0x1B2, // R0.500, x4, Ink Blot splashes
    Tentacle = 0xB9B, // R7.500, x2, one after the other; the fight ends when the second dies
    KrakensArm = 0xB9C, // R7.200, x8, four at the start, each respawns once
    Waterspout = 0xB9D, // R1.000, drops on a player 10.2s after icon 7 and bursts (World's End) 9.2-10.9s later
}

public enum AID : uint
{
    Wallop = 2209, // KrakensArm->self, no cast, range 26+R width 8 rect, at its target
    Clearout = 2210, // KrakensArm->self, 4.0s cast, range 13+R cone
    InkBlot = 2212, // Boss->location, 3.0s cast, range 5 circle
    InkBlotSplash = 2213, // Geyser->location, no cast, range 3 circle, four round the Ink Blot 4.1-5.6s after it
    Seize = 2215, // Tentacle->player, no cast, single-target, Fetters (504)
    Hurl = 2216, // Tentacle->player, no cast, single-target, throws the seized player
    WaterCannon = 2217, // Tentacle->player, no cast, single-target
    TentacleClearout = 2218, // Tentacle->self, 4.0s cast, range 13+R cone
    TentacleWallop = 2219, // Tentacle->player, no cast, single-target, stun (149), starts the grab
    WorldsEnd = 2220, // Waterspout->self, no cast, range 23+R circle (hit at 30.3y, missed at 33.4y)
    Ink = 2318, // Boss->player, no cast, single-target, Ink (484)
}

public enum SID : uint
{
    Suppuration = 375, // player, +1 stack per spout jump (max HP down, damage taken up)
    Fetters = 504, // player, seized by a tentacle
}

public enum IconID : uint
{
    WorldsEnd = 7, // player
}

static class Platforms
{
    public static readonly WPos[] Centers = [new(-345.3f, 7.5f), new(-323.8f, 36.3f), new(-359.8f, 57.2f), new(-378.2f, 25.3f)];
    public static readonly string[] Names = ["north", "east", "south", "west"];
    public const float Radius = 12.5f;

    public static readonly Dictionary<uint, (WPos Pos, int To)> Spouts = new()
    {
        [0x1E9578] = (new(-341.0f, 15.6f), 1),
        [0x1E9579] = (new(-348.2f, 15.9f), 2),
        [0x1E957A] = (new(-353.5f, 11.6f), 3),
        [0x1E956F] = (new(-334.4f, 43.8f), 2),
        [0x1E9570] = (new(-336.9f, 37.1f), 3),
        [0x1E9571] = (new(-332.8f, 30.7f), 0),
        [0x1E9572] = (new(-362.5f, 48.5f), 3),
        [0x1E9573] = (new(-355.2f, 47.9f), 0),
        [0x1E9574] = (new(-349.6f, 52.1f), 1),
        [0x1E9575] = (new(-368.8f, 20.2f), 0),
        [0x1E9576] = (new(-367.5f, 27.0f), 1),
        [0x1E9577] = (new(-371.7f, 32.6f), 2),
    };

    public static int Of(WPos p)
    {
        for (int i = 0; i < Centers.Length; ++i)
            if (p.InCircle(Centers[i], 16))
                return i;
        return -1;
    }
}

class Spouts(BossModule module) : BossComponent(module)
{
    private bool _on;
    private readonly DateTime[] _landed = new DateTime[PartyState.MaxPartySize];
    private readonly int[] _lastPlatform = [-1, -1, -1, -1, -1, -1, -1, -1];
    public readonly int[] Wanted = [-1, -1, -1, -1, -1, -1, -1, -1];
    public readonly bool[] Urgent = new bool[PartyState.MaxPartySize];

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (state == 0x00040008 && Platforms.Spouts.ContainsKey(actor.OID))
            _on = true;
    }

    public override void Update()
    {
        foreach (var (i, p) in Raid.WithSlot())
        {
            var now = Platforms.Of(p.Position);
            if (now >= 0 && now != _lastPlatform[i])
            {
                _landed[i] = WorldState.CurrentTime;
                _lastPlatform[i] = now;
            }
        }
    }

    public (uint Oid, WPos Pos)? Route(int from, int to) => Platforms.Spouts.Where(kv => kv.Value.To == to && Platforms.Of(kv.Value.Pos) == from && _on).Select(kv => ((uint, WPos)?)(kv.Key, kv.Value.Pos)).FirstOrDefault();

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var to = Wanted[slot];
        var from = Platforms.Of(actor.Position);
        if (to >= 0 && from >= 0 && to != from)
            hints.Add($"Take the spout to the {Platforms.Names[to]} platform", false);
        if (actor.FindStatus(SID.Suppuration) is { } s && s.Extra >= 3)
            hints.Add($"Suppuration x{s.Extra}: jump less", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var to = Wanted[slot];
        var from = Platforms.Of(actor.Position);
        if (to < 0 || from < 0 || to == from || !Urgent[slot] && WorldState.CurrentTime < _landed[slot].AddSeconds(5))
            return;
        if (Route(from, to) is { } spout)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(spout.Pos, 0.8f, 10));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var to = Wanted[pcSlot];
        var route = to >= 0 ? Route(Platforms.Of(pc.Position), to) : null;
        foreach (var (oid, s) in Platforms.Spouts)
            Arena.AddCircle(s.Pos, 1, route?.Oid == oid ? ArenaColor.Safe : _on ? ArenaColor.Object : ArenaColor.Border);
    }
}

class ArmWallop(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeRect _line = new(33.2f, 4);
    private readonly Dictionary<ulong, DateTime> _next = [];
    private readonly Dictionary<ulong, Actor> _target = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var arm in Module.Enemies(OID.KrakensArm).Where(a => !a.IsDead && a.CastInfo == null))
        {
            if (WorldState.Actors.Find(arm.TargetID) is { } current)
                _target[arm.InstanceID] = current;
            if (!_next.TryGetValue(arm.InstanceID, out var next) || next > WorldState.FutureTime(2) || !_target.TryGetValue(arm.InstanceID, out var target) || target.IsDead)
                continue;
            var overdue = next < WorldState.CurrentTime;
            if (overdue && !target.Position.InCircle(arm.Position, _line.LengthFront + target.HitboxRadius))
                continue;
            var at = overdue ? WorldState.CurrentTime : next;
            yield return new(_line, arm.Position, Angle.FromDirection(target.Position - arm.Position), at, Risky: target != actor);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var aoe in ActiveAOEs(slot, actor).Where(a => !a.Risky))
        {
            foreach (var p in Raid.WithoutSlot().Exclude(actor))
            {
                var d = (p.Position - aoe.Origin).Length();
                var halfWidth = _line.HalfWidth + p.HitboxRadius;
                if (d > halfWidth && d < _line.LengthFront + p.HitboxRadius)
                    hints.AddForbiddenZone(ShapeDistance.Cone(aoe.Origin, 100, Angle.FromDirection(p.Position - aoe.Origin), Angle.Asin(halfWidth / d)), aoe.Activation);
            }
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.KrakensArm)
            _next[actor.InstanceID] = WorldState.FutureTime(3.8f);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Clearout)
            _next[caster.InstanceID] = Module.CastFinishAt(spell, 5.2f);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.Wallop)
            _next[caster.InstanceID] = WorldState.FutureTime(6.1f);
    }
}

class Clearout(BossModule module) : Components.StandardAOEs(module, AID.Clearout, new AOEShapeCone(20.2f, 90.Degrees()));
class TentacleClearout(BossModule module) : Components.StandardAOEs(module, AID.TentacleClearout, new AOEShapeCone(20.5f, 90.Degrees()));

class InkBlot(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _blot = new(5);
    private static readonly AOEShapeDonut _ring = new(2, 8);
    private static readonly AOEShapeCircle _splash = new(3);
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.InkBlot)
            _aoes.Add(new(_blot, spell.LocXZ, default, Module.CastFinishAt(spell)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.InkBlot:
                _aoes.RemoveAll(a => a.Shape == _blot && a.Origin.AlmostEqual(spell.TargetXZ, 1));
                _aoes.Add(new(_ring, spell.TargetXZ, default, WorldState.FutureTime(4.1f)));
                break;
            case AID.InkBlotSplash:
                var pos = spell.TargetXZ;
                var known = _aoes.FindIndex(a => a.Shape == _splash && a.Origin.InCircle(pos, 1.5f));
                if (known >= 0)
                {
                    _aoes.RemoveAt(known);
                    break;
                }
                var ring = _aoes.FindIndex(a => a.Shape == _ring && a.Origin.InCircle(pos, 6.5f));
                if (ring >= 0)
                {
                    var center = _aoes[ring].Origin;
                    _aoes.RemoveAt(ring);
                    var first = Angle.FromDirection(pos - center);
                    for (int i = 1; i < 4; ++i)
                        _aoes.Add(new(_splash, center + (first + (90 * i).Degrees()).ToDirection() * 5, default, WorldState.FutureTime(0.5f * i)));
                }
                break;
        }
    }

    public override void Update() => _aoes.RemoveAll(a => a.Shape != _blot && WorldState.CurrentTime > a.Activation.AddSeconds(1.5f));
}

class WorldsEnd(BossModule module) : Components.GenericAOEs(module, AID.WorldsEnd)
{
    private static readonly AOEShapeCircle _burst = new(32);
    private readonly List<(Actor Spout, DateTime At)> _spouts = [];
    private readonly List<(Actor Target, DateTime Drop)> _marked = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var s in _spouts)
            yield return new(_burst, s.Spout.Position, default, s.At);
        foreach (var m in _marked)
            yield return new(_burst, m.Target.Position, default, m.Drop.AddSeconds(9.2f), Risky: false);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.WorldsEnd)
            _marked.Add((actor, WorldState.FutureTime(10.2f)));
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID != OID.Waterspout)
            return;
        _spouts.Add((actor, WorldState.FutureTime(9.2f)));
        var m = _marked.FindIndex(m => m.Target.Position.InCircle(actor.Position, 6));
        if (m >= 0)
            _marked.RemoveAt(m);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            _spouts.RemoveAll(s => s.Spout == caster);
        }
    }

    public override void Update()
    {
        _spouts.RemoveAll(s => s.Spout.IsDestroyed || s.Spout.IsDead);
        _marked.RemoveAll(m => WorldState.CurrentTime > m.Drop.AddSeconds(2));
        if (Module.FindComponent<Spouts>() is not { } spouts)
            return;
        foreach (var (i, p) in Raid.WithSlot())
        {
            spouts.Wanted[i] = WantedPlatform(p);
            spouts.Urgent[i] = spouts.Wanted[i] >= 0;
        }
    }

    private static IEnumerable<WPos> PlatformSpots(int i)
    {
        yield return Platforms.Centers[i];
        for (int d = 0; d < 16; ++d)
            yield return Platforms.Centers[i] + (d * 22.5f).Degrees().ToDirection() * (Platforms.Radius - 2);
    }

    public bool Safe(int platform) => SafeSpotOn(platform) && !_marked.Any(m => Platforms.Of(m.Target.Position) == platform);

    private bool SafeSpotOn(int platform) => PlatformSpots(platform).Any(s => _spouts.All(sp => !s.InCircle(sp.Spout.Position, _burst.Radius + 1)));

    private int WantedPlatform(Actor p)
    {
        var here = Platforms.Of(p.Position);
        if (here < 0)
            return -1;
        if (_marked.Any(m => m.Target == p))
        {
            var others = Raid.WithoutSlot().Where(o => o != p).Select(o => Platforms.Of(o.Position)).ToList();
            if (!others.Contains(here))
                return -1;
            var empty = Enumerable.Range(0, 4).Where(i => !others.Contains(i)).ToList();
            return empty.Count > 0 ? empty.MinBy(i => (Platforms.Centers[i] - p.Position).LengthSq()) : -1;
        }
        if (_spouts.Count == 0 || SafeSpotOn(here))
            return -1;
        var safe = Enumerable.Range(0, 4).Where(SafeSpotOn).ToList();
        return safe.Count > 0 ? safe.MinBy(i => (Platforms.Centers[i] - p.Position).LengthSq()) : -1;
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_marked.Any(m => m.Target == actor))
            hints.Add("World's End on you: take it to an empty platform's far edge!");
        else if (_spouts.Any(s => actor.Position.InCircle(s.Spout.Position, _burst.Radius)))
            hints.Add("Get out of World's End (another platform)!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var here = Platforms.Of(actor.Position);
        if (here >= 0 && SafeSpotOn(here))
            foreach (var s in _spouts)
                hints.AddForbiddenZone(_burst, s.Spout.Position, default, s.At);
        var marked = _marked.FirstOrDefault(m => m.Target == actor);
        if (marked.Target != null && here >= 0)
        {
            var others = Raid.WithoutSlot().Where(o => o != actor).Select(o => o.Position).ToList();
            if (others.Count > 0)
            {
                var away = (Platforms.Centers[here] - new WPos(others.Average(o => o.X), others.Average(o => o.Z))).Normalized();
                hints.GoalZones.Add(AIHints.GoalSingleTarget(Platforms.Centers[here] + away * (Platforms.Radius - 3), 2, 5));
            }
        }
        foreach (var s in _spouts)
            hints.AddPredictedDamage(Raid.WithSlot().InRadius(s.Spout.Position, _burst.Radius).Mask(), s.At);
    }
}

class FollowTarget(BossModule module) : BossComponent(module)
{
    private Actor? Target(Actor p)
    {
        if (WorldState.Actors.Find(p.TargetID) is { } t && !t.IsAlly && t != Module.PrimaryActor && !t.IsDead)
            return t;
        return Module.Enemies(OID.KrakensArm).Concat(Module.Enemies(OID.Tentacle)).Where(e => e.IsTargetable && !e.IsDead).MinBy(e => (e.Position - p.Position).LengthSq());
    }

    public override void Update()
    {
        if (Module.FindComponent<Spouts>() is not { } spouts)
            return;
        foreach (var (i, p) in Raid.WithSlot())
        {
            if (spouts.Urgent[i] || Target(p) is not { } target)
            {
                if (!spouts.Urgent[i])
                    spouts.Wanted[i] = -1;
                continue;
            }
            var reach = p.Role is Role.Tank or Role.Melee ? 3f : 24f;
            float Gap(int platform) => (target.Position - Platforms.Centers[platform]).Length() - Platforms.Radius - target.HitboxRadius;
            var here = Platforms.Of(p.Position);
            if (here < 0 || Gap(here) <= reach)
            {
                spouts.Wanted[i] = -1;
                continue;
            }
            var we = Module.FindComponent<WorldsEnd>();
            var best = Enumerable.Range(0, 4).Where(pl => we == null || pl == here || we.Safe(pl)).MinBy(Gap);
            spouts.Wanted[i] = Gap(best) <= reach ? best : -1;
        }
    }
}

class TentacleGrab(BossModule module) : BossComponent(module)
{
    private Actor? _grabbed;
    private DateTime _until;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.TentacleWallop:
                _grabbed = WorldState.Actors.Find(spell.MainTargetID);
                _until = WorldState.FutureTime(13);
                break;
            case AID.Hurl:
                _until = WorldState.FutureTime(2.5f);
                break;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_grabbed != null && WorldState.CurrentTime < _until)
            hints.Add($"Tentacle grabbed {_grabbed.Name}: it throws them to another platform");
    }
}

class KrakensArm(BossModule module) : Components.Adds(module, (uint)OID.KrakensArm, 1);
class Tentacle(BossModule module) : Components.Adds(module, (uint)OID.Tentacle, 1);

class TentacleKills(BossModule module) : BossComponent(module)
{
    public int Kills { get; private set; }

    public override void OnIsDeadChanged(Actor actor)
    {
        if ((OID)actor.OID == OID.Tentacle && actor.IsDead)
            ++Kills;
    }
}

class D233KrakenStates : StateMachineBuilder
{
    public D233KrakenStates(BossModule module) : base(module)
    {
        SimplePhase(0, id => SimpleState(id, 10000, "Tentacles"), "Arms, waterspouts, tentacles")
            .ActivateOnEnter<Spouts>()
            .ActivateOnEnter<WorldsEnd>()
            .ActivateOnEnter<FollowTarget>()
            .ActivateOnEnter<ArmWallop>()
            .ActivateOnEnter<Clearout>()
            .ActivateOnEnter<TentacleClearout>()
            .ActivateOnEnter<InkBlot>()
            .ActivateOnEnter<TentacleGrab>()
            .ActivateOnEnter<KrakensArm>()
            .ActivateOnEnter<Tentacle>()
            .ActivateOnEnter<TentacleKills>()
            .Raw.Update = () => Module.PrimaryActor.IsDestroyed || Module.FindComponent<TentacleKills>()?.Kills >= 2;
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 23, NameID = 2904)]
public class D233Kraken(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(-353, 33);
    private static readonly ArenaBoundsCustom ArenaShape = new(40, new([
        new RelPolygonWithHoles([new(4.39f, 15.9f), new(6.48f, 20.61f), new(7.02f, 24.07f), new(5.74f, 26.88f), new(5.49f, 30.21f), new(3.06f, 32.9f), new(-4.13f, 36.5f), new(-5.81f, 36.5f), new(-12.25f, 34.95f), new(-14.44f, 32.77f), new(-15.45f, 29.47f), new(-17.7f, 26.48f), new(-18.53f, 23.71f), new(-17.22f, 20.82f), new(-16.72f, 17.51f), new(-14.31f, 15.11f), new(-11.57f, 13.36f), new(-10.26f, 11.78f), new(-3.64f, 10.98f)]),
        new RelPolygonWithHoles([new(34.47f, -2.21f), new(36.04f, -1.96f), new(37.99f, 0.83f), new(38.25f, 4.52f), new(36.97f, 12.25f), new(32.99f, 15.96f), new(23.07f, 18.05f), new(12.39f, 6.07f), new(17.88f, -4.11f), new(22.1f, -6.49f), new(28.66f, -7.01f)]),
        new RelPolygonWithHoles([new(-21.59f, -20.23f), new(-16.15f, -17.63f), new(-11.5f, -9.63f), new(-11.5f, -6.9f), new(-14.34f, 0.08f), new(-19.56f, 3.72f), new(-22.73f, 4.25f), new(-26.35f, 3.99f), new(-29.5f, 2.94f), new(-31.26f, 1.43f), new(-32.09f, 1.16f), new(-34.74f, -3.59f), new(-35.51f, -10.3f), new(-34.19f, -14.52f), new(-32.26f, -16.45f), new(-31.16f, -16.72f), new(-25.94f, -19.72f), new(-23.02f, -20.51f)]),
        new RelPolygonWithHoles([new(13.73f, -36.97f), new(17.61f, -33.35f), new(19.46f, -31.23f), new(20.01f, -28.77f), new(18.71f, -18.94f), new(16.82f, -17.86f), new(13.52f, -14.31f), new(9.82f, -13.25f), new(4.57f, -13.25f), new(2.99f, -14.56f), new(-1.12f, -16.37f), new(-4.76f, -23.91f), new(-4.24f, -28.87f), new(-2.63f, -33.15f), new(-1.75f, -33.43f), new(2.24f, -37.19f), new(5.46f, -38.26f)])
    ]));

    protected override bool CheckPull() => Enemies(OID.KrakensArm).Any(a => a.InCombat);
}
