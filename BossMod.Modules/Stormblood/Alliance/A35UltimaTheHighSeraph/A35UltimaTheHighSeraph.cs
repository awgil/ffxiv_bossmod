namespace BossMod.Stormblood.Alliance.A35UltimaTheHighSeraph;

public enum OID : uint
{
    Boss = 0x25A9, // R8.000, x1
    Helper = 0x233C, // R0.500, x41
    BossP1 = 0x2604, // R10.400, x1
    Dominion1 = 0x25AE, // R1.700, x0 (spawn during fight)
    Dominion2 = 0x25B6, // R1.700, x0 (spawn during fight)
    Dominion3 = 0x2689, // R1.000, x0 (spawn during fight)
    AuraciteShard = 0x2639, // R1.250, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 14501, // Boss->player, no cast, single-target
    DemiVirgo = 14530, // Boss->self, 3.0s cast, single-target
    EastwardMarchCast1 = 14494, // Boss->self, 4.0s cast, single-target
    EastwardMarchCast2 = 14502, // Boss->self, 4.0s cast, single-target
    EastwardMarchMove = 14496, // Helper->self, no cast, single-target
    RayOfLightVisual = 14518, // 25AE->self, no cast, single-target
    RayOfLight = 14519, // Helper->self, no cast, range 70 width 10 rect
    Redemption = 14506, // Boss->player, 4.0s cast, single-target
    GrandCrossCast = 14536, // Boss->self, 3.0s cast, single-target
    Plummet = 14509, // 2639->self, 3.5s cast, range 15 width 15 rect
    GrandCross = 14510, // 2639->self, 4.0s cast, range 60 width 15 cross
    Penultima = 14524, // 25B6->player, no cast, single-target
    EmbraceVisual = 14520, // 25AE->self, 3.0s cast, single-target
    EmbraceSpawn = 14521, // Helper->location, 3.0s cast, range 3 circle
    EmbraceTrigger = 14522, // Helper->self, no cast, range 7 circle
    LifeDrain = 14523, // Helper->player, no cast, single-target
    HolyIVCast = 14534, // Boss->self, 3.0s cast, single-target
    HolyIVPuddle = 14490, // Helper->location, 3.0s cast, range 6 circle
    HolyIVSpread = 14491, // Helper->players, 5.5s cast, range 6 circle
    Cataclysm = 14500, // Boss->self, no cast, single-target
    Shockwave = 14484, // Helper->self, no cast, range 80 circle
    AuralightLong = 14504, // Helper->self, 2.5s cast, range 50 width 10 rect
    AuralightShort = 14505, // Helper->self, 2.5s cast, range 25 width 10 rect
    Bombardment = 14526, // Helper->location, 2.5s cast, range 6 circle
    Holy = 14507, // Helper->location, 2.5s cast, range 2 circle
    FlareIV = 14493, // Helper->players, 5.5s cast, range 80 circle
}

public enum SID : uint
{
    Clashing = 1271, // none->player, extra=0x17E3
    Fearless = 1747, // 25B6->player, extra=0x0
    Bind = 564, // Helper->player, extra=0x0
    OutOfTheAction = 1284, // none->player, extra=0x63E
    AccelerationBomb = 1072, // none->player, extra=0x0
}

public enum IconID : uint
{
    Tankbuster = 198, // player->self
    Spread = 139, // player->self
    AccelerationBomb = 75, // player->self
    Flare = 87, // player->self
}

public enum TetherID : uint
{
    LifeDrain = 84, // 25AE->player
}

class RayOfLight(BossModule module) : Components.GenericAOEs(module, AID.RayOfLight)
{
    readonly List<AOEInstance> _predicted = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EastwardMarchCast1)
            foreach (var actor in Module.Enemies(OID.Dominion1).Where(d => d.ModelState.ModelState == 24))
                _predicted.Add(new(new AOEShapeRect(70, 5), actor.Position + new WDir(10, 0), actor.Rotation, WorldState.FutureTime(9.1f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            if (_predicted.Count > 0)
                _predicted.RemoveAt(0);
        }
    }
}
class Redemption(BossModule module) : Components.SingleTargetCast(module, AID.Redemption);
class Plummet(BossModule module) : Components.StandardAOEs(module, AID.Plummet, new AOEShapeRect(15, 7.5f));

class GrandCross(BossModule module) : Components.GenericAOEs(module, AID.GrandCross)
{
    readonly List<AOEInstance> _predicted = [];
    DateTime Activation;
    bool Risky;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted.Select(p => p with { Risky = Risky });

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.Plummet)
        {
            if (Activation == default)
                Activation = WorldState.FutureTime(13.8f);
            var src = caster.Position;
            if (_predicted.Count == 2)
                Risky = true;
            else
                src += new WDir(15, 0);
            _predicted.Add(new(new AOEShapeCross(60, 7.5f), src, default, Activation));
        }

        if (spell.Action == WatchedAction)
        {
            if (_predicted.Count == 3)
                _predicted.RemoveAt(0);
            _predicted.Add(new(new AOEShapeCross(60, 7.5f), spell.LocXZ, default, Module.CastFinishAt(spell)));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            if (_predicted.Count > 0)
                _predicted.RemoveAt(0);
            if (_predicted.Count == 0)
            {
                Activation = default;
                Risky = false;
            }
        }
    }
}

class Penultima(BossModule module) : Components.GenericTowers(module, AID.Penultima)
{
    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID == 0x1EAA53 && actor.TimelineState == 0x0040)
            Towers.Add(new(TowerPosition(actor), 1, activation: WorldState.FutureTime(8.8f)));

        if (actor.OID == 0x1EAA53 && actor.TimelineState == 4)
            Towers.RemoveAll(t => t.Position.AlmostEqual(TowerPosition(actor), 1));
    }

    static WPos TowerPosition(Actor eventObj) => eventObj.ActualPosition + eventObj.Rotation.ToDirection() * 14;
}

class EmbraceSpawn(BossModule module) : Components.StandardAOEs(module, AID.EmbraceSpawn, 3);
class EmbracePuddle(BossModule module) : Components.Voidzone(module, 7, OID.Dominion3);
class HolyIVPuddle(BossModule module) : Components.StandardAOEs(module, AID.HolyIVPuddle, 6);
class HolyIVSpread(BossModule module) : Components.SpreadFromCastTargets(module, AID.HolyIVSpread, 6);

class Auralight1(BossModule module) : Components.StandardAOEs(module, AID.AuralightLong, new AOEShapeRect(50, 5));
class Auralight2(BossModule module) : Components.StandardAOEs(module, AID.AuralightShort, new AOEShapeRect(25, 5));

class MazeHole(BossModule module) : BossComponent(module)
{
    bool Active;

    public override void OnLegacyMapEffect(byte seq, byte param, byte[] data)
    {
        switch (data.BoundSafeAt(7))
        {
            case 0x10:
                Active = true;
                break;
            case 0x20:
                Active = false;
                break;
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (Active)
            Arena.ZoneCircle(Module.PrimaryActor.Position, 8, ArenaColor.SafeFromAOE);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            hints.AddForbiddenZone(ShapeDistance.InvertedCircle(Module.PrimaryActor.Position, 8), DateTime.MaxValue);
    }
}
class MazeWalls(BossModule module) : BossComponent(module)
{
    readonly List<(WPos, Angle, AOEShape)> Obstacles = [];

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.AuralightLong:
                Obstacles.Add((spell.LocXZ, spell.Rotation, new AOEShapeRect(50, 4)));
                break;
            case AID.AuralightShort:
                Obstacles.Add((spell.LocXZ, spell.Rotation, new AOEShapeRect(25, 4)));
                break;
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.LayoutID == 0x7626AF && actor.TimelineState == 4)
            Obstacles.Clear();
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var (p, a, s) in Obstacles)
            s.Draw(Arena, p, a, ArenaColor.AOE);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var (p, a, s) in Obstacles)
            hints.TemporaryObstacles.Add(s.Distance(p, a).Grow(0.5f));
    }
}

class Bombardment(BossModule module) : Components.StandardAOEs(module, AID.Bombardment, 6);
class Holy(BossModule module) : Components.StandardAOEs(module, AID.Holy, 2);
class AccelerationBomb(BossModule module) : Components.StayMove(module)
{
    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.AccelerationBomb && Raid.TryFindSlot(actor.InstanceID, out var slot))
            SetState(slot, new(Requirement.Stay, status.ExpireAt));
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.AccelerationBomb && Raid.TryFindSlot(actor.InstanceID, out var slot))
            ClearState(slot);
    }
}

class FlareIV(BossModule module) : Components.SpreadFromCastTargets(module, AID.FlareIV, 10)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        // should be flare's job to step out of the hole
        if (IsSpreadTarget(actor))
            base.AddAIHints(slot, actor, assignment, hints);
    }
}

class A35UltimaTheHighSeraphStates : StateMachineBuilder
{
    public A35UltimaTheHighSeraphStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<RayOfLight>()
            .ActivateOnEnter<Redemption>()
            .ActivateOnEnter<Plummet>()
            .ActivateOnEnter<GrandCross>()
            .ActivateOnEnter<Penultima>()
            .ActivateOnEnter<EmbraceSpawn>()
            .ActivateOnEnter<EmbracePuddle>()
            .ActivateOnEnter<HolyIVPuddle>()
            .ActivateOnEnter<HolyIVSpread>()
            .ActivateOnEnter<Bombardment>()
            .ActivateOnEnter<Holy>()
            .ActivateOnEnter<Auralight1>()
            .ActivateOnEnter<Auralight2>()
            .ActivateOnEnter<MazeWalls>()
            .ActivateOnEnter<MazeHole>()
            .ActivateOnEnter<AccelerationBomb>()
            .ActivateOnEnter<FlareIV>();
    }
}

[ModuleInfo(GroupType = BossModuleInfo.GroupType.CFC, GroupID = 636, NameID = 7909)]
public class A35UltimaTheHighSeraph(ModuleInit init) : BossModule(init, new(600, -600), new ArenaBoundsSquare(29.5f));
