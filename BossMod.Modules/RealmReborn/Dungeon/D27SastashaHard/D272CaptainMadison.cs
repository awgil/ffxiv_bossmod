namespace BossMod.RealmReborn.Dungeon.D27SastashaHard.D272CaptainMadison;

public enum OID : uint
{
    Boss = 0xCBB,
    CaptainsGuard = 0xCBC,
    CaptainsBoy = 0xCBD,
    CaptainsLeech = 0xCBE,
    CaptainsSlave = 0xCBF, // R0.500, Tackles a player and latches on (Grappled 608) until it dies
}

public enum SID : uint
{
    Grappled = 608, // CaptainsSlave->player, extra=0x64, can't move until the slave dies
}

public enum AID : uint
{
    AutoAttack = 870, // CaptainsBoy/Boss/CaptainsGuard->player, no cast, single-target
    Thunder = 968, // CaptainsLeech->player, 1.0s cast, single-target
    Water = 971, // CaptainsLeech->player, 1.0s cast, single-target
    Bloodstain = 1099, // CaptainsGuard->self, 2.5s cast, range 5 circle
    Rive = 1299, // CaptainsBoy->self, 2.5s cast, range 30+R width 2 rect
    Hornswaggle = 3062, // Boss->self, no cast, range 5+R cone
    WalkThePlank = 3067, // Boss->self, no cast, range 8+R circle, stuns; Scuttle ~2.2s later in solo runs, not always in a party
    Scuttle = 3063, // Boss->location, no cast, jumps there; Keelhaul follows 1.2s later
    Keelhaul = 3064, // Boss->self, no cast, range 12+R 180-degree cone from the landing spot; knocks back
    Aim = 3065, // Boss->self, no cast, single-target, then a marker and Musket
    Musket = 3066, // Boss->player, no cast, single-target, every ~1.25s at the marked player until he takes enough damage
    Tackle = 3068, // CaptainsSlave->player, no cast, single-target, then latches on
}

class Bloodstain(BossModule module) : Components.StandardAOEs(module, AID.Bloodstain, 5);
class Rive(BossModule module) : Components.StandardAOEs(module, AID.Rive, new AOEShapeRect(30.5f, 1)); // TODO: plus the boy's hitbox
class Slaves(BossModule module) : Components.Adds(module, (uint)OID.CaptainsSlave, 3)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        var held = Raid.WithoutSlot().Where(p => p.FindStatus(SID.Grappled) != null).Select(p => p.Name).ToList();
        if (held.Count > 0)
            hints.Add($"Kill the Captain's Slave on {string.Join(", ", held)}!");
    }
}
class Crew(BossModule module) : Components.AddsMulti(module, [(uint)OID.CaptainsGuard, (uint)OID.CaptainsBoy, (uint)OID.CaptainsLeech], 1);

class Keelhaul(BossModule module) : Components.GenericAOEs(module, AID.Keelhaul)
{
    private static readonly AOEShapeCone _shape = new(12, 90.Degrees());
    private (WPos Spot, Angle Jump, Actor? Target, DateTime At)? _next;

    private Angle Direction(WPos spot, Angle jump, Actor? target)
        => target != null && !target.Position.InCircle(spot, 0.3f) ? Angle.FromDirection(target.Position - spot) : jump;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        if (_next is var (spot, jump, target, at) && target != actor)
            yield return new(_shape, spot, Direction(spot, jump, target), at);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (_next is var (spot, jump, target, _) && target == pc)
            _shape.Outline(Arena, spot, Direction(spot, jump, target), ArenaColor.Danger);
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Scuttle:
                var target = Raid.WithoutSlot().MinBy(p => (p.Position - spell.TargetXZ).LengthSq());
                _next = (spell.TargetXZ, spell.Rotation, target, WorldState.FutureTime(1.3f));
                break;
            case AID.Keelhaul:
                ++NumCasts;
                _next = null;
                break;
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_next is var (_, _, target, _) && target != null)
            hints.Add($"Keelhaul on {target.Name}");
    }
}

class Musket(BossModule module) : BossComponent(module)
{
    private Actor? _target;

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == 1)
            _target = actor;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.Scuttle or AID.Hornswaggle)
            _target = null;
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_target != null)
            hints.Add($"Musket on {_target.Name}: burn Madison to stop it");
    }
}

class D272CaptainMadisonStates : StateMachineBuilder
{
    public D272CaptainMadisonStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Bloodstain>()
            .ActivateOnEnter<Rive>()
            .ActivateOnEnter<Slaves>()
            .ActivateOnEnter<Crew>()
            .ActivateOnEnter<Keelhaul>()
            .ActivateOnEnter<Musket>()
            .Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed && !((D272CaptainMadison)module).CrewLeft || ((D272CaptainMadison)module).DoneElsewhere;
    }
}

[ModuleInfo(Contributors = "Zaventh & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 28, NameID = 3015)]
public class D272CaptainMadison(ModuleInit init) : BossModule(init, new(-103.7f, 134.1f), new ArenaBoundsRect(18.1f, 20.1f))
{
    private bool Elsewhere => !PrimaryActor.IsTargetable && !PrimaryActor.Position.InCircle(Center, 60);
    private DateTime _startedElsewhere;
    public bool CrewLeft => Enemies(OID.CaptainsGuard).Concat(Enemies(OID.CaptainsBoy)).Concat(Enemies(OID.CaptainsLeech)).Concat(Enemies(OID.CaptainsSlave)).Any(e => !e.IsDead);
    public bool DoneElsewhere => Elsewhere && _startedElsewhere != default && WorldState.CurrentTime > _startedElsewhere;

    protected override bool CheckPull()
    {
        if (base.CheckPull())
            return true;
        if (!Elsewhere)
            return false;
        _startedElsewhere = WorldState.CurrentTime;
        return true;
    }
}
