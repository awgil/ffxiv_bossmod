#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A32FerdiadHollow;

public enum OID : uint
{
    Boss = 0x1928, // R3.400, x1
    _Gen_FerdiadHollow = 0x192E, // R0.500, x0 (spawn during fight)
    _Gen_AbyssalScythe = 0x194E, // R1.000, x0 (spawn during fight)
    _Gen_Aether = 0x192B, // R2.500, x0 (spawn during fight)
    _Gen_CursingAtomos = 0x192A, // R3.000, x0 (spawn during fight)
    _Gen_WailingAtomos = 0x1929, // R3.000, x0 (spawn during fight)
    _Gen_AetherialChakram = 0x192C, // R2.500, x0 (spawn during fight)
    _Gen_FerdiadsFool = 0x192D, // R0.750, x0 (spawn during fight)
    _Gen_ = 0x19AE, // R5.000, x0 (spawn during fight)
}

public enum AID : uint
{
    _AutoAttack_ = 7319, // Boss->player, no cast, single-target
    _Weaponskill_BlackWind = 7340, // Boss->player, no cast, range 5 circle
    _Weaponskill_DeathScythe = 7345, // 194E->self, no cast, range 4 circle
    _Weaponskill_Sleight = 7321, // Boss->location, no cast, ???
    _Weaponskill_Wormhole = 7322, // Boss->self, 6.5s cast, single-target
    _Weaponskill_ = 7241, // 1929/192A->self, 6.8s cast, single-target
    _Weaponskill_JugglingSphere = 7327, // 192B->1929, 7.0s cast, width 6 rect charge
    _Weaponskill_1 = 7324, // 1929->self, 8.5s cast, single-target
    _Weaponskill_Explosion = 7329, // 192B->self, 1.0s cast, range 20 circle
    _Weaponskill_JestersReap = 7745, // Boss->self, 3.0s cast, range 10+R 120-degree cone
    _Weaponskill_JongleursX = 7320, // Boss->player, 5.0s cast, single-target
    _Weaponskill_JugglingSphere1 = 7328, // 192C->1929/192A, 7.0s cast, width 6 rect charge
    _Weaponskill_2 = 7325, // 1929/192A->self, 8.5s cast, single-target
    _Weaponskill_Explosion1 = 7330, // 192C->self, 1.0s cast, range 10-25.5 donut
    _Weaponskill_Debilitator = 7334, // Boss->self, 3.0s cast, single-target
    _Weaponskill_Flameflow = 7335, // Boss->location, 3.0s cast, range 30 circle
    _Weaponskill_Flameflow1 = 7337, // 192E->self, no cast, range 60 circle
    _Weaponskill_Flameflow2 = 7336, // 192E->self, no cast, range 60 circle
    _Weaponskill_3 = 7326, // 1929->location, 3.0s cast, width 6 rect charge
    _Weaponskill_LuckyPierrot = 7342, // 192D->location, no cast, width 6 rect charge
    _Spell_Fire = 7212, // 192D->player, no cast, single-target
    _Weaponskill_PetrifyingEye = 7779, // 192D->self, 5.0s cast, range 40 circle
    _Weaponskill_4 = 7323, // 1929->self, 4.8s cast, single-target
    _Weaponskill_Icefall = 7344, // 192D->location, 3.0s cast, range 5 circle
    _Weaponskill_LuckyPierrot1 = 7343, // 192D->1929, 5.0s cast, width 6 rect charge
    _Weaponskill_5 = 7766, // 1929->location, 6.5s cast, width 6 rect charge
    _Weaponskill_JestersReward = 7331, // Boss->self, 8.0s cast, range 28+R 180-degree cone
    _Weaponskill_JestersJig = 7332, // Boss->self, 5.0s cast, range 30 circle
    _Weaponskill_JestersJig1 = 7333, // 192E->self, no cast, range 30 circle
    _Weaponskill_Blackfire = 7338, // Boss->self, 8.2s cast, single-target
    _Weaponskill_Blackfire1 = 7339, // 192E->location, 9.0s cast, range 7 circle
    _Weaponskill_Blackbolt = 7341, // Boss->players, 5.0s cast, range 6 circle
}

public enum SID : uint
{
    _Gen_VulnerabilityUp = 202, // 192B/192C/192D->player, extra=0x1/0x2/0x3
    _Gen_FireResistanceDownII = 1137, // Boss->player, extra=0x0
    _Gen_WaterResistanceDownII = 1157, // Boss->player, extra=0x0
    _Gen_Petrification = 610, // 192D->player, extra=0x0
    _Gen_AreaOfInfluenceUp = 618, // none->192E/Boss, extra=0x1/0x2/0x3/0x4/0x5/0x6
    _Gen_FleshWound = 264, // 194E->player, extra=0x0
}

public enum IconID : uint
{
    _Gen_Icon_lockon5_t0h = 23, // player->self
    _Gen_Icon_com_share0c = 62, // player->self
}

public enum TetherID : uint
{
    _Gen_Tether_chn_dark001f = 1, // 192B/192C->1929/192A
}

class BlackWind(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID._Gen_Icon_lockon5_t0h, AID._Weaponskill_BlackWind, 5, 5.3f);
class DeathScythe(BossModule module) : Components.VoidzoneAtCastTarget(module, 4, AID._Weaponskill_BlackWind, OID._Gen_AbyssalScythe, 1.2f, activationDelay: 3.9f);

class JugglingSphere1(BossModule module) : Components.ChargeAOEs(module, AID._Weaponskill_JugglingSphere, 3);
class JugglingSphere2(BossModule module) : Components.ChargeAOEs(module, AID._Weaponskill_JugglingSphere1, 3);

class AtomosSphere(BossModule module) : Components.GenericAOEs(module)
{
    readonly List<AOEInstance> _predicted = [];

    private readonly List<(AOEShape Shape, ulong TargetID)> _pending = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID is AID._Weaponskill_JugglingSphere or AID._Weaponskill_JugglingSphere1)
        {
            AOEShape? shape = (OID)caster.OID switch
            {
                OID._Gen_Aether => new AOEShapeCircle(20),
                OID._Gen_AetherialChakram => new AOEShapeDonut(10, 25.5f),
                _ => null
            };
            if (shape != null)
                _pending.Add((shape, spell.TargetID));
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID._Weaponskill_Explosion or AID._Weaponskill_Explosion1)
        {
            NumCasts++;
            _predicted.RemoveAll(p => p.Origin.AlmostEqual(caster.Position, 1));
        }
    }

    public override void Update()
    {
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            if (WorldState.Actors.Find(_pending[i].TargetID) is { } target)
            {
                var otherTarget = Module.Enemies(target.OID).Exclude(target).FirstOrDefault();
                if (otherTarget != null)
                {
                    _predicted.Add(new(_pending[i].Shape, otherTarget.Position + otherTarget.Rotation.ToDirection() * 3.75f, default, WorldState.FutureTime(11.9f)));
                    _pending.RemoveAt(i);
                }
            }
        }
    }
}

class JestersReap(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_JestersReap, new AOEShapeCone(13.4f, 60.Degrees()));
class JongleursX(BossModule module) : Components.SingleTargetCast(module, AID._Weaponskill_JongleursX);

class Debilitator(BossModule module) : Components.GenericTowers(module, damageType: AIHints.PredictedDamageType.None)
{
    enum Element
    {
        None,
        Water,
        Fire
    }

    Element SafeElement;
    DateTime Activation;

    private readonly Dictionary<ulong, (Actor, Element)> Puddles = [];

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID._Gen_FireResistanceDownII:
                SafeElement = Element.Water;
                Activation = WorldState.FutureTime(17.6f);
                break;
            case SID._Gen_WaterResistanceDownII:
                SafeElement = Element.Fire;
                Activation = WorldState.FutureTime(17.6f);
                break;
        }
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID == 0x1EA245)
        {
            switch (actor.TimelineState)
            {
                case 0x0010:
                case 0x0400:
                    Puddles[actor.InstanceID] = (actor, Element.Water);
                    break;
                case 0x0040:
                case 0x0100:
                    Puddles[actor.InstanceID] = (actor, Element.Fire);
                    break;
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID._Weaponskill_Flameflow1)
        {
            Puddles.Clear();
            SafeElement = default;
            Activation = default;
        }
    }

    public override void Update()
    {
        Towers.Clear();

        if (SafeElement == default)
            return;

        foreach (var (a, e) in Puddles.Values)
            Towers.Add(new(a.Position, 2, 1, 1, e == SafeElement ? new(~0ul) : default, Activation));
    }
}

class Flameflow(BossModule module) : Components.RaidwideCastDelay(module, AID._Weaponskill_Flameflow, AID._Weaponskill_Flameflow1, 0.7f);

class LuckyPierrot(BossModule module) : Components.ChargeAOEs(module, AID._Weaponskill_3, 3);
class FerdiadsFool(BossModule module) : Components.Adds(module, (uint)OID._Gen_FerdiadsFool);
class PetrifyingEye(BossModule module) : Components.CastGaze(module, AID._Weaponskill_PetrifyingEye, range: 40);
class Icefall(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Icefall, 5);
class LuckyPierrot2(BossModule module) : Components.ChargeAOEs(module, AID._Weaponskill_LuckyPierrot1, 3);
class LuckyPierrot3(BossModule module) : Components.ChargeAOEs(module, AID._Weaponskill_5, 3);

class JestersReward(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_JestersReward, new AOEShapeCone(31.4f, 90.Degrees()));
class JestersJig(BossModule module) : Components.RaidwideCastDelay(module, AID._Weaponskill_JestersJig, AID._Weaponskill_JestersJig1, 2.1f);

class Blackfire(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Blackfire1, 13);
class Blackbolt(BossModule module) : Components.StackWithCastTargets(module, AID._Weaponskill_Blackbolt, 6);

class A32FerdiadHollowStates : StateMachineBuilder
{
    public A32FerdiadHollowStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BlackWind>()
            .ActivateOnEnter<DeathScythe>()
            .ActivateOnEnter<JugglingSphere1>()
            .ActivateOnEnter<JugglingSphere2>()
            .ActivateOnEnter<AtomosSphere>()
            .ActivateOnEnter<JestersReap>()
            .ActivateOnEnter<JongleursX>()
            .ActivateOnEnter<Debilitator>()
            .ActivateOnEnter<Flameflow>()
            .ActivateOnEnter<LuckyPierrot>()
            .ActivateOnEnter<FerdiadsFool>()
            .ActivateOnEnter<PetrifyingEye>()
            .ActivateOnEnter<Icefall>()
            .ActivateOnEnter<LuckyPierrot2>()
            .ActivateOnEnter<LuckyPierrot3>()
            .ActivateOnEnter<JestersReward>()
            .ActivateOnEnter<JestersJig>()
            .ActivateOnEnter<Blackfire>()
            .ActivateOnEnter<Blackbolt>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 5509)]
public class A32FerdiadHollow(ModuleInit init) : BossModule(init, new(-350, 225), new ArenaBoundsCircle(29.5f));
