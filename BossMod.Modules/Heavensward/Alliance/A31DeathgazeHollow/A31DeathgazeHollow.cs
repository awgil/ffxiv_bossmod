namespace BossMod.Heavensward.Alliance.A31DeathgazeHollow;

public enum OID : uint
{
    Boss = 0x190F, // R26.000, x1
    Helper = 0x1911, // R0.500, x9
    FierceWind = 0x1912, // R1.000, x0 (spawn during fight)
    VoidSprite = 0x1910, // R2.000, x0 (spawn during fight)

    // icicles: 0x1EA233-0x1EA238

    // weird square puddles: 0x1EA239-0x1EA240
}

public enum AID : uint
{
    _Weaponskill_SpikeOfDarkness = 7761, // Boss->player, no cast, single-target
    _Weaponskill_ = 7313, // 1911->self, no cast, range 40 circle
    _Weaponskill_1 = 7314, // 1911->self, no cast, range 40 circle
    _Weaponskill_VoidDeath = 7295, // Boss->self, 8.4s cast, single-target
    _Weaponskill_VoidDeath1 = 7312, // 1911->self, 9.0s cast, range 10 circle
    _Weaponskill_VoidAeroII = 7289, // Boss->self, 5.0s cast, single-target
    _Weaponskill_VoidAeroII1 = 7308, // 1911->player, no cast, range 5 circle
    _Weaponskill_BitingWind = 7317, // 1912->self, no cast, range 4 circle
    _Weaponskill_VoidBlizzardIII = 7285, // Boss->self, 2.5s cast, single-target
    _Weaponskill_VoidBlizzardIII1 = 7306, // 1911->self, 3.0s cast, range 40+R 20-degree cone
    _Weaponskill_VoidAeroIII = 7291, // Boss->self, 3.0s cast, single-target
    _Weaponskill_2 = 7310, // 1911->self, 6.0s cast, range 40 circle
    _Weaponskill_VoidAeroIII1 = 7309, // 1911->self, 6.0s cast, range 10 circle
    _Weaponskill_Doomsay = 7301, // Boss->self, 3.0s cast, range 100 circle
    _Weaponskill_3 = 7297, // Boss->self, no cast, single-target
    _Weaponskill_VoidBlizzardIV = 7287, // Boss->self, 3.0s cast, single-target
    _Weaponskill_Benediction = 6844, // 1911->location, 5.0s cast, range 6 circle
    _Weaponskill_VoidBlizzardIV1 = 7307, // 1911->location, 5.0s cast, range 40 circle
    _Weaponskill_VoidAeroIV = 7292, // Boss->self, 2.5s cast, single-target
    _Weaponskill_VoidAeroIV1 = 7311, // 1911->self, 3.0s cast, range 31+R width 60 rect
    _Weaponskill_VoidAeroII2 = 7288, // Boss->self, 5.0s cast, single-target
    _Weaponskill_VoidAeroIII2 = 7290, // Boss->self, 3.0s cast, single-target
    _Weaponskill_BoltOfDarkness = 7303, // Boss->self, 6.0s cast, single-target
    _Weaponskill_BoltOfDarkness1 = 7315, // 1911->self, 6.8s cast, range 31+R width 20 rect
    _Weaponskill_VoidDeathIV = 7299, // Boss->self, 3.0s cast, single-target
    _Spell_Ruin = 2214, // 1910->player, 1.0s cast, single-target
}

public enum SID : uint
{
    _Gen_Windburn = 269, // 1912->player, extra=0x0
    _Gen_Frostbite = 268, // 1911->player, extra=0x0
    _Gen_Doom = 910, // Boss->player, extra=0x0
    _Gen_Bleeding = 273, // 1911->player, extra=0x0
}

public enum IconID : uint
{
    _Gen_Icon_a2fd_boss_gimmick01_0c = 70, // player->self
}

class VoidDeath(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_VoidDeath1, 10);
class BigSuck(BossModule module) : Components.Knockback(module)
{
    DateTime Next;
    WPos Center;

    public override IEnumerable<Source> Sources(int slot, Actor actor)
    {
        if (Next != default)
            yield return new(Center, 15, Next, Kind: Kind.TowardsOrigin);
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID._Weaponskill_VoidDeath1)
        {
            Center = caster.Position;
            Next = WorldState.FutureTime(1.1f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID._Weaponskill_:
                Next = WorldState.FutureTime(5);
                break;
            case AID._Weaponskill_1:
                Center = default;
                Next = default;
                break;
        }
    }
}

class VoidAeroII(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID._Gen_Icon_a2fd_boss_gimmick01_0c, AID._Weaponskill_VoidAeroII1, 5, 5.9f);
class Whirlwind(BossModule module) : Components.VoidzoneAtCastTarget(module, 4, AID._Weaponskill_VoidAeroII1, OID.FierceWind, 0.4f, activationDelay: 5.7f);
class VoidBlizzardIII(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_VoidBlizzardIII1, new AOEShapeCone(40.5f, 10.Degrees()));
class VoidAeroIII(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_VoidAeroIII1, 10);
class VoidAeroIIIKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID._Weaponskill_2, 40)
{
    public override VFloat CalculateDistance(WVec position, WVec direction) => Intersect.RayAABBV(position - Arena.Center, direction, 29.5f, 100);
}
class Doomsay(BossModule module) : Components.CastHint(module, AID._Weaponskill_Doomsay, "Dooms apply");
class Doom(BossModule module) : BossComponent(module)
{
    BitMask _shouldCleanse;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (actor.Class.CanEsuna() && _shouldCleanse.Any())
            hints.Add("Cleanse Doom!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        hints.ShouldCleanse |= _shouldCleanse;
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID._Gen_Doom && Raid.TryFindSlot(actor, out var slot))
            _shouldCleanse.Set(slot);
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID._Gen_Doom && Raid.TryFindSlot(actor, out var slot))
            _shouldCleanse.Clear(slot);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => pc.Class.CanEsuna() && _shouldCleanse[playerSlot] ? PlayerPriority.Danger : PlayerPriority.Irrelevant;
}
class VoidBlizzardIV(BossModule module) : Components.ProximityAOEs(module, AID._Weaponskill_VoidBlizzardIV1, 10);

class Icicles(BossModule module) : BossComponent(module)
{
    public readonly List<Actor> Actors = [];

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID is >= 0x1EA233 and <= 0x1EA238)
        {
            if (actor.TimelineState == 4)
                Actors.Add(actor);
            if (actor.TimelineState == 1)
                Actors.Remove(actor);
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        foreach (var a in Actors)
            Arena.ZoneRect(a.Position, a.Rotation, 4, 4, 4, ArenaColor.AOE);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var a in Actors)
            hints.TemporaryObstacles.Add(ShapeDistance.Rect(a.Position, new WDir(0, 1), 4, 4, 4));
    }
}
class VoidAeroIV(BossModule module) : Components.KnockbackFromCastTarget(module, AID._Weaponskill_VoidAeroIV1, 37, kind: Kind.DirForward)
{
    public override VFloat CalculateDistance(WVec position, WVec direction)
    {
        var f = VV.Create(float.MaxValue);
        foreach (var icicle in Module.FindComponent<Icicles>()?.Actors ?? [])
            f = VV.Min(f, Intersect.RayAABBV(position - icicle.Position, direction, 4, 4) - 0.5f);
        return f;
    }
}
class BoltOfDarkness(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_BoltOfDarkness1, new AOEShapeRect(31, 10));

class VoidSprite(BossModule module) : Components.Adds(module, (uint)OID.VoidSprite, 1, true);

class VoidDeathIV(BossModule module) : Components.GenericAOEs(module)
{
    readonly List<AOEInstance> _predicted = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted;

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID is >= 0x1EA239 and <= 0x1EA240)
        {
            if (actor.TimelineState == 0x10)
                _predicted.Add(new(new AOEShapeRect(7.5f, 7.5f, 7.5f), actor.Position, default, WorldState.FutureTime(4.4f)));
            if (actor.TimelineState == 4)
                _predicted.RemoveAll(p => p.Origin.AlmostEqual(actor.Position, 1));
        }
    }
}

class A31DeathgazeHollowStates : StateMachineBuilder
{
    public A31DeathgazeHollowStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<VoidDeath>()
            .ActivateOnEnter<BigSuck>()
            .ActivateOnEnter<VoidAeroII>()
            .ActivateOnEnter<Whirlwind>()
            .ActivateOnEnter<VoidBlizzardIII>()
            .ActivateOnEnter<VoidAeroIII>()
            .ActivateOnEnter<VoidAeroIIIKnockback>()
            .ActivateOnEnter<Doomsay>()
            .ActivateOnEnter<Doom>()
            .ActivateOnEnter<VoidBlizzardIV>()
            .ActivateOnEnter<Icicles>()
            .ActivateOnEnter<VoidAeroIV>()
            .ActivateOnEnter<BoltOfDarkness>()
            .ActivateOnEnter<VoidSprite>()
            .ActivateOnEnter<VoidDeathIV>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 5507)]
public class A31DeathgazeHollow(ModuleInit init) : BossModule(init, new(299, 409.69f), new ArenaBoundsRect(30, 15));
