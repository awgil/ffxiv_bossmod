namespace BossMod.Stormblood.Dungeon.D12SwallowsCompass.D121Otengu;

public enum OID : uint
{
    Boss = 0x21D6, // R2.700, x1
    TenguEmber = 0x21D7 // R1.000, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target
    MightOfTheTengu = 11156, // Boss->player, 3.5s cast, single-target
    CloutOfTheTengu = 11157, // Boss->self, 3.0s cast, range 40+R circle
    YamaKagura = 11158, // Boss->self, 3.0s cast, range 60+R width 6 rect
    WileOfTheTengu = 11159, // Boss->self, 3.0s cast, range 40+R circle, gaze
    FlamesOfHate = 11160, // TenguEmber->self, 6.0s cast, range 6 circle
    Conflagrate = 11161 // TenguEmber->player, no cast, single-target, touching an ember
}

class MightOfTheTengu(BossModule module) : Components.SingleTargetCast(module, AID.MightOfTheTengu);
class CloutOfTheTengu(BossModule module) : Components.RaidwideCast(module, AID.CloutOfTheTengu);
class YamaKagura(BossModule module) : Components.StandardAOEs(module, AID.YamaKagura, new AOEShapeRect(62.7f, 3));
class WileOfTheTengu(BossModule module) : Components.CastGaze(module, AID.WileOfTheTengu);
class FlamesOfHate(BossModule module) : Components.StandardAOEs(module, AID.FlamesOfHate, 6);

class TenguEmber(BossModule module) : Components.GenericAOEs(module, AID.Conflagrate, "GTFO from ember!")
{
    private readonly List<(Actor Ember, DateTime Start)> _embers = [];
    private static readonly AOEShapeCircle _shape = new(Radius);

    private const float Radius = 1.5f;
    private const float Speed = 1.9f;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (ember, start) in _embers)
        {
            yield return new(_shape, ember.Position, default, default, ArenaColor.Danger);
            yield return Path(ember, start, 0);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);
        foreach (var (ember, start) in _embers)
        {
            for (var i = 1; i < 3; ++i)
            {
                var aoe = Path(ember, start, i);
                hints.AddForbiddenZone(aoe.Shape, aoe.Origin, aoe.Rotation, aoe.Activation);
            }
        }
    }

    private AOEInstance Path(Actor ember, DateTime start, int n)
    {
        var off = ember.Position - Arena.Center;
        var ring = off.Length();
        var dir = (int)MathF.Round((ring - 3) / 4) % 2 == 0 ? -1 : 1;
        var mid = (Radius + 3 * n + 1.5f) / ring;
        var moving = start > WorldState.CurrentTime ? start : WorldState.CurrentTime;
        return new(new AOEShapeDonutSector(ring - Radius, ring + Radius, (1.5f / ring).Radians()), Arena.Center, Angle.FromDirection(off) + (dir * mid).Radians(), moving.AddSeconds(3 * n / Speed));
    }

    public override void Update() => _embers.RemoveAll(e => e.Ember.IsDead || e.Ember.CastInfo != null);

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.TenguEmber)
            _embers.Add((actor, WorldState.FutureTime(5)));
    }

    public override void OnActorDestroyed(Actor actor) => _embers.RemoveAll(e => e.Ember == actor);
}

class D121OtenguStates : StateMachineBuilder
{
    public D121OtenguStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<MightOfTheTengu>()
            .ActivateOnEnter<CloutOfTheTengu>()
            .ActivateOnEnter<YamaKagura>()
            .ActivateOnEnter<WileOfTheTengu>()
            .ActivateOnEnter<FlamesOfHate>()
            .ActivateOnEnter<TenguEmber>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 536, NameID = 7200)]
public class D121Otengu(ModuleInit init) : BossModule(init, new(-240, 0), new ArenaBoundsCircle(19.5f));
