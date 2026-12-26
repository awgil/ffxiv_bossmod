namespace BossMod.Heavensward.Raid.A6NBrawler;

public enum OID : uint
{
    Boss = 0x15CE, // R2.250, x1
    Helper = 0x15D3, // R0.500, x3, mixed types
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x3 (spawn during fight), EventObj type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x6 (spawn during fight), EventObj type
    Blaster = 0x15CB, // R2.250, x1
    Actor1e9fcd = 0x1E9FCD, // R2.000, x1, EventObj type
    Actor1e9fc8 = 0x1E9FC8, // R2.000, x1, EventObj type
}

public enum AID : uint
{
    AutoAttack = 5908, // Boss->player, no cast, single-target
    MagickedMark = 5909, // Boss->player, no cast, single-target
    Attachment = 5633, // Boss->self, no cast, single-target
    SingleBuster = 5911, // Boss->self, no cast, range 70+R width 8 rect
    DoubleBuster = 5912, // Boss->self, no cast, range 70+R width 16 rect
    RocketDrill = 5913, // Boss->player, no cast, single-target
}

public enum SID : uint
{
    MagicVulnerabilityUp = 658, // Boss->player, extra=0x1/0x2/0x3
}

class Attachment(BossModule module) : Components.CastCounterMulti(module, [AID.SingleBuster, AID.DoubleBuster, AID.RocketDrill])
{
    private enum Arms { Unknown, Single, Double, Drill }

    private static readonly AOEShapeRect _single = new(72.3f, 4f);
    private static readonly AOEShapeRect _double = new(72.3f, 8f);
    private const float StackHalfWidth = 2.5f;
    private bool _active;
    private DateTime _activation;
    private Arms _arms;

    private Actor? Target => _active && (_arms != Arms.Unknown || _activation < WorldState.FutureTime(4.6f)) ? WorldState.Actors.Find(Module.PrimaryActor.TargetID) : null;

    private WDir Dir(Actor tank) => (tank.Position - Module.PrimaryActor.Position).Normalized();

    public override void OnActorModeAttributeFlags(Actor actor, uint flags)
    {
        if (actor != Module.PrimaryActor || !_active)
            return;
        _arms = flags switch
        {
            0xF8 => Arms.Single,
            0xFC => Arms.Double,
            0xF1 => Arms.Drill,
            _ => _arms
        };
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if (caster != Module.PrimaryActor)
            return;
        if (spell.Action.ID == (uint)AID.Attachment)
        {
            _active = true;
            _activation = WorldState.FutureTime(6.1f);
            _arms = Arms.Unknown;
        }
        else if (spell.Action.ID is (uint)AID.SingleBuster or (uint)AID.DoubleBuster or (uint)AID.RocketDrill)
        {
            _active = false;
            _arms = Arms.Unknown;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Target is not { } tank)
            return;
        switch (_arms)
        {
            case Arms.Single:
                if (actor == tank)
                    hints.Add("One arm: Single Buster on you, face him away from the party", false);
                else
                    hints.Add("One arm: get out of the laser line!", _single.Check(actor.Position, Module.PrimaryActor.Position, Angle.FromDirection(Dir(tank))));
                break;
            case Arms.Drill:
                hints.Add("Drill: hits one random player", false);
                break;
            default:
                var both = _arms == Arms.Double ? "Both arms: " : "";
                if (actor == tank)
                    hints.Add($"{both}Laser on you: face him away from the party, the other tank stacks behind you", false);
                else if (actor.Role == Role.Tank)
                    hints.Add($"{both}Stack behind the tank in the laser line!", !actor.Position.InRect(tank.Position, Dir(tank), 8f, 1f, StackHalfWidth));
                else
                    hints.Add($"{both}Tanks only: get out of the laser line!", _double.Check(actor.Position, Module.PrimaryActor.Position, Angle.FromDirection(Dir(tank))));
                break;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Target is not { } tank)
            return;
        switch (_arms)
        {
            case Arms.Single:
                if (actor == tank)
                    hints.AddPredictedDamage(new BitMask().WithBit(Raid.FindSlot(tank.InstanceID)), _activation, AIHints.PredictedDamageType.Tankbuster);
                else
                    hints.AddForbiddenZone(_single.Distance(Module.PrimaryActor.Position, Angle.FromDirection(Dir(tank))), _activation);
                break;
            case Arms.Drill:
                break;
            default:
                if (actor == tank || actor.Role == Role.Tank)
                {
                    hints.AddPredictedDamage(new BitMask().WithBit(slot), _activation, AIHints.PredictedDamageType.Tankbuster);
                    if (actor != tank)
                        hints.AddForbiddenZone(ShapeDistance.InvertedRect(tank.Position, Dir(tank), 7f, 0.5f, StackHalfWidth), _activation);
                }
                else
                {
                    hints.AddForbiddenZone(_double.Distance(Module.PrimaryActor.Position, Angle.FromDirection(Dir(tank))), _activation);
                }
                break;
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (Target is not { } tank)
            return;
        if (_arms == Arms.Single)
        {
            if (pc != tank)
                _single.Draw(Arena, Module.PrimaryActor.Position, Angle.FromDirection(Dir(tank)));
        }
        else if (_arms != Arms.Drill && pc != tank)
        {
            if (pc.Role == Role.Tank)
                Arena.ZoneRect(tank.Position, Dir(tank), 7f, 0.5f, StackHalfWidth, ArenaColor.SafeFromAOE);
            else
                _double.Draw(Arena, Module.PrimaryActor.Position, Angle.FromDirection(Dir(tank)));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Target is not { } tank)
            return;
        var dir = Angle.FromDirection(Dir(tank));
        switch (_arms)
        {
            case Arms.Single:
                _single.Outline(Arena, Module.PrimaryActor.Position, dir);
                break;
            case Arms.Drill:
                break;
            default:
                _double.Outline(Arena, Module.PrimaryActor.Position, dir);
                break;
        }
    }
}

class A6NBrawlerStates : StateMachineBuilder
{
    public A6NBrawlerStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Attachment>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 137, NameID = 4703)]
public class A6NBrawler(ModuleInit init) : BossModule(init, new(0f, -184f), new ArenaBoundsCircle(19.5f));
