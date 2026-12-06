namespace BossMod.RealmReborn.Dungeon.D17PharosSirius.D171SymondTheUnsinkable;

public enum OID : uint
{
    Boss = 0x8FB, // R0.750, x1
    ZombieWarHound = 0x8FC, // R1.650, x3
    CorruptedCrystal = 0x1B2, // R0.500, x18
    VoidZone1 = 0x1E9058, // R0.500, EventObj type, puddle a crystalline shower leaves, first stage, hits ~9
    VoidZone2 = 0x1E9059, // R0.500, EventObj type, second stage, hits ~11
    VoidZone3 = 0x1E905A, // R0.500, EventObj type, third stage, hits ~14
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/ZombieWarHound->player, no cast, single-target
    PiercingThrust = 1527, // Boss->player, no cast, single-target
    CorruptingShot = 1498, // Boss->self, 2.2s cast, range 30+R width 3 rect
    CorruptingSpit = 1499, // ZombieWarHound->location, 1.0s cast, range 6 circle
    CorruptingBurst = 1500, // CorruptedCrystal->player, no cast, range 6 circle, at 3 crystal stacks
    CrystallineShot = 1501, // Boss->self, 2.5s cast, single-target
    GigaSlash = 1502, // Boss->self, 4.0s cast, range 20+R circle
    CrystallineShower = 1542, // CorruptedCrystal->location, 3.5s cast, range 9 circle
}

public enum SID : uint
{
    CorruptedCrystal = 374, // ZombieWarHound->player, extra=stacks
    VulnerabilityUp = 202, // CorruptedCrystal->player, extra=stacks
}

class CorruptingShot(BossModule module) : Components.StandardAOEs(module, AID.CorruptingShot, new AOEShapeRect(30.75f, 1.5f));
class CorruptingSpit(BossModule module) : Components.StandardAOEs(module, AID.CorruptingSpit, 6);

class CrystallineShower(BossModule module) : Components.GenericAOEs(module, AID.CrystallineShower)
{
    private static readonly float[] _radii = [9.5f, 11.5f, 14.5f];
    private const float StageGap = 5, Lead = 1.5f;

    private class Puddle(WPos origin, DateTime activation)
    {
        public WPos Origin = origin;
        public int Stage = -1;
        public DateTime Activation = activation;
    }

    private readonly List<Puddle> _puddles = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var p in _puddles)
        {
            var stage = Math.Max(p.Stage, 0);
            if (p.Stage >= 0 && stage < _radii.Length - 1 && WorldState.CurrentTime >= p.Activation.AddSeconds(StageGap - Lead))
                ++stage;
            yield return new(new AOEShapeCircle(_radii[stage]), p.Origin, default, p.Activation);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.CrystallineShower)
            _puddles.Add(new(spell.LocXZ, Module.CastFinishAt(spell)));
    }

    public override void OnActorCreated(Actor actor)
    {
        var stage = (OID)actor.OID switch
        {
            OID.VoidZone1 => 0,
            OID.VoidZone2 => 1,
            OID.VoidZone3 => 2,
            _ => -1
        };
        if (stage < 0)
            return;
        var p = _puddles.Find(p => p.Origin.InCircle(actor.Position, 3));
        if (p == null)
            _puddles.Add(p = new(actor.Position, WorldState.CurrentTime));
        p.Stage = stage;
        p.Activation = WorldState.CurrentTime;
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.VoidZone3)
            _puddles.RemoveAll(p => p.Origin.InCircle(actor.Position, 3));
    }

    public override void Update()
    {
        _puddles.RemoveAll(p => WorldState.CurrentTime > p.Activation.AddSeconds(30));
    }
}

class GigaSlash(BossModule module) : Components.StandardAOEs(module, AID.GigaSlash, 19.5f);

class GigaSlashKnockback(BossModule module) : Components.KnockbackFromCastTarget(module, AID.GigaSlash, 10, shape: new AOEShapeCircle(19.5f), stopAtWall: true)
{
    public override PointTest DestinationUnsafe(int slot, Actor actor)
    {
        var puddles = Module.FindComponent<CrystallineShower>()?.ActiveAOEs(slot, actor).Select(a => a.DistV).ToList();
        return puddles is { Count: > 0 } ? ShapeDistance.Union([.. puddles]).Discretize() : PointTest.Never;
    }
}
class ZombieWarHound(BossModule module) : Components.Adds(module, (uint)OID.ZombieWarHound, 1);

class CorruptingBurst(BossModule module) : Components.GenericBaitAway(module, centerAtTarget: true)
{
    private static readonly AOEShapeCircle Shape = new(6);

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if ((SID)status.ID == SID.CorruptedCrystal && status.Extra >= 3)
            CurrentBaits.Add(new(actor, actor, Shape, WorldState.FutureTime(2.5f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID.CorruptingBurst)
            CurrentBaits.Clear();
    }
}

class D171SymondTheUnsinkableStates : StateMachineBuilder
{
    public D171SymondTheUnsinkableStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<CorruptingShot>()
            .ActivateOnEnter<CorruptingSpit>()
            .ActivateOnEnter<CrystallineShower>()
            .ActivateOnEnter<GigaSlash>()
            .ActivateOnEnter<GigaSlashKnockback>()
            .ActivateOnEnter<ZombieWarHound>()
            .ActivateOnEnter<CorruptingBurst>();
    }
}

[ModuleInfo(Contributors = "wen & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 17, NameID = 2259)]
public class D171SymondTheUnsinkable(ModuleInit init) : BossModule(init, new(42, -56), new ArenaBoundsCircle(19.5f));
