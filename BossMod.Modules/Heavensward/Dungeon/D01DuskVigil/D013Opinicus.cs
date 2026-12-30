namespace BossMod.Heavensward.Dungeon.D01DuskVigil.D013Opinicus;

public enum OID : uint
{
    Boss = 0xE8D, // R4.600, x1
    Rubble1 = 0xE8E, // R2.500, x0 (spawn during fight)
    WhirlingGaol = 0x10A3, // R1.000, x2
    Rubble2 = 0x12EE, // R2.500, x0 (spawn during fight)
    Rubble3 = 0x12EF, // R2.500, x0 (spawn during fight)
    Rubble4 = 0x13A7, // R2.500, x1-2
    Rubble5 = 0x13A8, // R2.500, x1-2
    Rubble6 = 0x13A9, // R2.500, x1-2
    Actor1E9993 = 0x1E9993, // R0.500, x2, EventObj type
}

public enum AID : uint
{
    AutoAttack = 871, // Boss->player, no cast, single-target
    GoldenTalons = 3692, // Boss->self/players, 5.0s cast, single-target
    Freefall = 3693, // Boss->players/3943/3944, 5.0s cast, range 8 circle
    AlpineDraft = 3694, // Boss->self, 2.5s cast, range 60+R width 5 rect
    WhirlingGaolVisual = 3695, // Boss->self, 6.0s cast, single-target
    WindsOfWinter = 3696, // Boss->self, 6.0s cast, range 60 line-of-sight
    WhirlingGaol = 3697, // WhirlingGaol->self, 6.0s cast, range 8 circle
    Imprison = 3698, // WhirlingGaol->self, no cast, range 60 line-of-sight, pull to center
    Whirligig = 3699, // WhirlingGaol->self, no cast, range 8 circle
    FallingRubble = 3700, // Rubble1/Rubble2/Rubble3->self, 2.5s cast, range 2+R circle
}

public enum IconID : uint
{
    GoldenTalons = 218, // player
    Freefall = 499, // 3943/3944
}

class GoldenTalons(BossModule module) : Components.SingleTargetCast(module, AID.GoldenTalons);
class AlpineDraft(BossModule module) : Components.StandardAOEs(module, AID.AlpineDraft, new AOEShapeRect(64.6f, 2.5f));
class FallingRubble(BossModule module) : Components.StandardAOEs(module, AID.FallingRubble, 4.5f);

class Freefall(BossModule module) : Components.SpreadFromCastTargets(module, AID.Freefall, 8)
{
    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        base.AddHints(slot, actor, hints);
        if (IsSpreadTarget(actor) && ((D013Opinicus)Module).Rubble.Any(r => actor.Position.InCircle(r.Position, SpreadRadius + r.HitboxRadius)))
            hints.Add("Bait away from rubble!");
    }
}

class WindsOfWinter(BossModule module) : Components.CastLineOfSightAOE(module, AID.WindsOfWinter, 60, false)
{
    public override IEnumerable<Actor> BlockerActors() => ((D013Opinicus)Module).Rubble;
}

class WhirlingGaol(BossModule module) : Components.SimpleGenericAOE(module, AID.Whirligig, new AOEShapeCircle(8))
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.WhirlingGaol)
            Predict(actor.Position, default, WorldState.FutureTime(5.7f));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID == AID.WhirlingGaol)
            Predict(caster.Position, default, WorldState.FutureTime(13.7f));
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.WhirlingGaol)
            Predicted = null;
    }
}

class Imprison(BossModule module) : Components.GenericLineOfSightAOE(module, AID.Imprison, 60, false)
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.WhirlingGaol)
        {
            NumCasts = 0;
            Refresh(actor.Position, WorldState.FutureTime(8.9f));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Imprison:
                ++NumCasts;
                if (NumCasts >= 5)
                    Modify(null, []);
                else
                    Refresh(caster.Position, WorldState.FutureTime(2.1f));
                break;
            case AID.Whirligig:
                Modify(null, []);
                break;
        }
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.WhirlingGaol)
            Modify(null, []);
    }

    private void Refresh(WPos origin, DateTime activation) => Modify(origin, ((D013Opinicus)Module).Rubble.Select(r => (r.Position, r.HitboxRadius)), activation);
}

class D013OpinicusStates : StateMachineBuilder
{
    public D013OpinicusStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Freefall>()
            .ActivateOnEnter<GoldenTalons>()
            .ActivateOnEnter<AlpineDraft>()
            .ActivateOnEnter<WindsOfWinter>()
            .ActivateOnEnter<WhirlingGaol>()
            .ActivateOnEnter<Imprison>()
            .ActivateOnEnter<FallingRubble>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 36, NameID = 3409)]
public class D013Opinicus(ModuleInit init) : BossModule(init, new(-69.6f, -388), new ArenaBoundsCircle(19.5f))
{
    public IEnumerable<Actor> Rubble => Enemies(OID.Rubble1).Concat(Enemies(OID.Rubble2)).Concat(Enemies(OID.Rubble3)).Concat(Enemies(OID.Rubble4)).Concat(Enemies(OID.Rubble5)).Concat(Enemies(OID.Rubble6)).Where(r => !r.IsDeadOrDestroyed);

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Rubble, ArenaColor.Object, true);
    }
}
