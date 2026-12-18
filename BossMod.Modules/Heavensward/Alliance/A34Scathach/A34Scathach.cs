#pragma warning disable CA1707 // Identifiers should not contain underscores
namespace BossMod.Heavensward.Alliance.A34Scathach;

public enum OID : uint
{
    Boss = 0x194F, // R5.000, x1
    _Gen_Connla = 0x19A, // R0.500, x14 (spawn during fight), mixed types
    _Gen_ShadowLimb = 0x1950, // R2.000, x0 (spawn during fight)
    _Gen_Connla1 = 0x1952, // R2.700, x0 (spawn during fight)
    _Gen_ShadowcourtJester = 0x1953, // R0.600, x0 (spawn during fight)
    _Gen_ChimeraPoppet = 0x1954, // R2.250, x0 (spawn during fight)
    _Gen_ShadowcourtHound = 0x1955, // R4.440, x0 (spawn during fight)
}

public enum AID : uint
{
    _AutoAttack_Attack = 7760, // Boss->player, no cast, single-target
    _Weaponskill_ThirtyThorns = 7467, // Boss->self, no cast, range 7+R width 3 rect
    _Weaponskill_ThirtyThorns1 = 7468, // 19A->self, no cast, range 12+R width 3 rect
    _Weaponskill_ThirtyThorns2 = 7469, // 19A->self, no cast, range 12+R width 3 rect
    _Weaponskill_ThirtyThorns3 = 7470, // 19A->self, 1.5s cast, range 8 circle
    _Weaponskill_ThirtyArrows = 7471, // Boss->location, 3.0s cast, range 8 circle
    _Weaponskill_ThirtyArrows1 = 7472, // 19A->self, 2.5s cast, range 35+R width 8 rect
    _Ability_Manos = 7379, // Boss->self, no cast, single-target
    _Weaponskill_Shadespin = 7454, // Boss->self, 4.0s cast, single-target
    _Weaponskill_Shadespin1 = 7456, // 19A->self, 1.2s cast, range 30+R 90-degree cone
    _Weaponskill_ThirtySickles = 7473, // Boss->self, no cast, range 15 circle, instant cast after first shadespin, 10y knockback
    _Ability_Soar = 7451, // Boss->location, no cast, ???, dash, followed by 7453
    _Weaponskill_ = 7452, // Boss->self, no cast, range 15 circle, no hit
    _Weaponskill_Shadesmite = 7636, // 19A->self, 1.5s cast, range 3 circle
    _Weaponskill_Shadesmite1 = 7637, // 19A->self, 1.5s cast, range 3 circle
    _Weaponskill_Shadesmite2 = 7453, // 19A->self, 1.5s cast, range 15 circle
    _Ability_ShadowRelease = 7380, // Boss->self, no cast, single-target
    _Weaponskill_1 = 7376, // 1952->self, no cast, single-target
    _Weaponskill_Pitfall = 7377, // 19A->self, 5.0s cast, range 60 circle
    _AutoAttack_Attack1 = 871, // 1952->player, no cast, single-target
    _Weaponskill_Shadespin2 = 7455, // Boss->self, 4.0s cast, single-target
    _Ability_Nox = 7458, // 19A->location, 5.0s cast, range 10 circle
    _Ability_Nox1 = 7457, // 19A->location, no cast, range 10 circle
    _Weaponskill_Shadethrust = 7459, // Boss->location, 3.0s cast, range 40+R width 5 rect
    _Weaponskill_Shred = 7460, // 1950->player, no cast, single-target
    _Spell_Blizzard = 7777, // 1953->player, 1.0s cast, single-target
    _AutoAttack_Attack2 = 870, // 1954/1955->player, no cast, single-target
    _Weaponskill_Snuggle = 7630, // 1954->player, no cast, single-target
    _Ability_ParticleBeam = 7464, // 19A->location, no cast, range 5 circle
    _Spell_VoidBlizzard = 7778, // 1953->player, 2.5s cast, single-target
    _Ability_BlindingShadow = 7476, // Boss->self, 5.0s cast, range 60 circle
    _Ability_BlindingShadow1 = 7598, // 19A->self, no cast, range 30 circle
    _Weaponskill_ThirtySouls = 7474, // Boss->self, 4.0s cast, range 60 circle
    _Weaponskill_ThirtyCries = 7475, // Boss->players, no cast, range 12 circle
    _Ability_ParticleBeam1 = 7463, // 19A->location, no cast, range 60 circle
    _Ability_FullSwing = 7378, // 1952->self, 7.0s cast, range 60 circle
    _Spell_TheDragonsVoice = 3344, // 1955->self, 4.5s cast, range 30 circle
}

public enum SID : uint
{
    _Gen_VulnerabilityUp = 202, // 19A/Boss->player, extra=0x1/0x2/0x3/0x4
    _Gen_Weakness = 43, // none->player, extra=0x0
    _Gen_Transcendent = 418, // none->player, extra=0x0
    _Gen_ShadowLimb = 1148, // Boss->Boss, extra=0x0
}

public enum IconID : uint
{
    _Gen_Icon_tracking_lockon01i = 197, // player->self
    _Gen_Icon_com_share0c = 62, // player->self
}

public enum TetherID : uint
{
    _Gen_Tether_chn_dark001f = 1, // _Gen_ShadowLimb->player
    _Gen_Tether_chn_light01f = 2, // _Gen_ShadowLimb->player
}

class ThirtyThornsRect(BossModule module) : Components.GenericAOEs(module)
{
    AOEInstance? _predicted;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_predicted);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID._Weaponskill_ThirtyThorns)
        {
            _predicted = new(new AOEShapeRect(12.5f, 1.5f), caster.Position, spell.Rotation, WorldState.FutureTime(0.5f));
        }

        if ((AID)spell.Action.ID == AID._Weaponskill_ThirtyThorns2)
            _predicted = null;
    }
}

class ThirtyThornsCircle(BossModule module) : Components.GenericAOEs(module, AID._Weaponskill_ThirtyThorns3)
{
    AOEInstance? _predicted;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_predicted);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID._Weaponskill_ThirtyThorns)
            _predicted = new(new AOEShapeCircle(8), caster.Position, default, WorldState.FutureTime(4.5f));

        if ((AID)spell.Action.ID == AID._Weaponskill_ThirtyThorns3)
            _predicted = null;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (_predicted != null)
            hints.FindEnemy(Module.PrimaryActor)?.CanMove = false;
    }
}

class ThirtyArrowsSpawn(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_ThirtyArrows, 8);
class ThirtyArrowsCross(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_ThirtyArrows1, new AOEShapeRect(35.5f, 4));

class Shadespin(BossModule module) : Components.GenericAOEs(module, AID._Weaponskill_Shadespin1)
{
    readonly List<AOEInstance> _predicted = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _predicted;

    public static readonly AOEShape Shape = new AOEShapeCone(30.5f, 45.Degrees());

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID._Weaponskill_Shadespin:
                _predicted.Add(new(Shape, spell.LocXZ, spell.Rotation - 45.Degrees(), Module.CastFinishAt(spell, 1.1f)));
                _predicted.Add(new(Shape, spell.LocXZ, spell.Rotation - 225.Degrees(), Module.CastFinishAt(spell, 1.1f)));
                break;
            case AID._Weaponskill_Shadespin2:
                _predicted.Add(new(Shape, spell.LocXZ, spell.Rotation + 45.Degrees(), Module.CastFinishAt(spell, 1.1f)));
                _predicted.Add(new(Shape, spell.LocXZ, spell.Rotation + 225.Degrees(), Module.CastFinishAt(spell, 1.1f)));
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            NumCasts++;
            _predicted.Clear();
        }
    }
}

class ShadesmiteBoss(BossModule module) : Components.GenericAOEs(module, AID._Weaponskill_Shadesmite2)
{
    AOEInstance? _predicted;

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => Utils.ZeroOrOne(_predicted);

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID == AID._Ability_Soar)
            _predicted = new(new AOEShapeCircle(15), spell.TargetXZ, default, WorldState.FutureTime(5));

        if (spell.Action == WatchedAction)
            _predicted = null;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (_predicted != null)
            hints.FindEnemy(Module.PrimaryActor)?.CanMove = false;
    }
}
class ShadesmiteExtra(BossModule module) : Components.GroupedAOEs(module, [AID._Weaponskill_Shadesmite, AID._Weaponskill_Shadesmite1], new AOEShapeCircle(3));

class Pitfall(BossModule module) : Components.ProximityAOEs(module, AID._Weaponskill_Pitfall, 20); // radius ???
class Connla(BossModule module) : Components.Adds(module, (uint)OID._Gen_Connla1, 1);

class Nox(BossModule module) : Components.StandardChasingAOEs(module, new AOEShapeCircle(10), AID._Ability_Nox, AID._Ability_Nox1, 4.5f, 1.1f, 6);

class Shadethrust(BossModule module) : Components.StandardAOEs(module, AID._Weaponskill_Shadethrust, new AOEShapeRect(45, 2.5f));

class ShadowLimb(BossModule module) : Components.Adds(module, (uint)OID._Gen_ShadowLimb, 1, true);
class ShadowLimbTether(BossModule module) : BossComponent(module)
{
    readonly List<(Actor Hand, Actor Player)> Tethers = [];

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if ((TetherID)tether.ID == TetherID._Gen_Tether_chn_dark001f)
        {
            Tethers.RemoveAll(t => t.Hand == source);
            Tethers.Add((source, WorldState.Actors.Find(tether.Target)!));
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var (from, to) in Tethers)
            Arena.AddLine(from.Position, to.Position, ArenaColor.Danger);
    }
}

class ShadowcourtJester(BossModule module) : Components.Adds(module, (uint)OID._Gen_ShadowcourtJester, forbidDots: true);
class ChimeraPoppet(BossModule module) : Components.Adds(module, (uint)OID._Gen_ChimeraPoppet, forbidDots: true);
class ShadowcourtHound(BossModule module) : Components.Adds(module, (uint)OID._Gen_ShadowcourtHound, forbidDots: true);

class ParticleBeam(BossModule module) : Components.GenericTowers(module, AID._Ability_ParticleBeam)
{
    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == 0x1EA24E)
            Towers.Add(new(actor.Position, 5, maxSoakers: 8, activation: WorldState.FutureTime(9.8f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID._Ability_ParticleBeam or AID._Ability_ParticleBeam1)
            Towers.RemoveAll(p => p.Position.AlmostEqual(caster.Position, 1));
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if (actor.OID == 0x1EA24E)
            Towers.RemoveAll(p => p.Position.AlmostEqual(actor.Position, 1));
    }
}

class BlindingShadow(BossModule module) : Components.RaidwideCastDelay(module, AID._Ability_BlindingShadow, AID._Ability_BlindingShadow1, 4);
class ThirtySouls(BossModule module) : Components.RaidwideCast(module, AID._Weaponskill_ThirtySouls);

// TODO: dragon's voice

class A34ScathachStates : StateMachineBuilder
{
    public A34ScathachStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<ThirtyThornsRect>()
            .ActivateOnEnter<ThirtyThornsCircle>()
            .ActivateOnEnter<ThirtyArrowsSpawn>()
            .ActivateOnEnter<ThirtyArrowsCross>()
            .ActivateOnEnter<Shadespin>()
            .ActivateOnEnter<ShadesmiteBoss>()
            .ActivateOnEnter<ShadesmiteExtra>()
            .ActivateOnEnter<Pitfall>()
            .ActivateOnEnter<Connla>()
            .ActivateOnEnter<Nox>()
            .ActivateOnEnter<Shadethrust>()
            .ActivateOnEnter<ShadowLimb>()
            .ActivateOnEnter<ShadowLimbTether>()
            .ActivateOnEnter<ShadowcourtJester>()
            .ActivateOnEnter<ChimeraPoppet>()
            .ActivateOnEnter<ShadowcourtHound>()
            .ActivateOnEnter<ParticleBeam>()
            .ActivateOnEnter<BlindingShadow>()
            .ActivateOnEnter<ThirtySouls>();
    }
}

[ModuleInfo(Incomplete = true, GroupType = BossModuleInfo.GroupType.CFC, GroupID = 220, NameID = 5515)]
public class A34Scathach(ModuleInit init) : BossModule(init, new(0, -50), new ArenaBoundsCircle(29.5f));
