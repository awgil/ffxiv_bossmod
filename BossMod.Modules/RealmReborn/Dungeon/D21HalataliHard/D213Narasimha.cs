namespace BossMod.RealmReborn.Dungeon.D21HalataliHard.D213Narasimha;

public enum OID : uint
{
    Boss = 0xACC, // R3.000, x1
    MumuepoTheBeholden = 0xAA4, // R0.500, x1
    Helper = 0x1B2, // R0.500, Helper type, four named Langloisiert the Lionheart cast his Cross Lance arms
    FranzTheFair = 0xAA1, // R0.500, x1, the four adventurers are fought first, Narasimha and Mumuepo wait untargetable
    LangloisiertTheLionheart = 0xAA2, // R0.500, x1
    UlinbhoTheSandDevil = 0xAA3, // R0.500, x1
    SilentMossTheSolemn = 0xAA5, // R0.500, x1
    SacredGarden = 0x1E91F7, // R0.500, EventObj type, left where Silent Moss dies, ~23s
    ThalsScepter1 = 0x1E92BE, // R0.500, EventObj type, four spots on the platform edge, one manifests per Standstill
    ThalsScepter2 = 0x1E92DA, // R0.500, EventObj type
    ThalsScepter3 = 0x1E92DB, // R0.500, EventObj type
    ThalsScepter4 = 0x1E92DC, // R0.500, EventObj type
}

public enum AID : uint
{
    AutoAttack = 870, // Boss/Franz->player, no cast, single-target
    AutoAttackLangloisiert = 871, // LangloisiertTheLionheart->player, no cast, single-target
    AutoAttackUlinbho = 873, // UlinbhoTheSandDevil->player, no cast, single-target
    Stone = 970, // SilentMossTheSolemn->player, 0.7s cast, single-target
    Inspirit = 1056, // FranzTheFair->self, 3.7s cast, buffs himself (Skill Speed Up 293, Spell Speed Up 294)
    DivineEmbrace = 2123, // SilentMossTheSolemn->ally, 1.7s cast, heal
    SacredGarden = 2124, // SilentMossTheSolemn->self, 0.7s cast, on death; Narasimha and Mumuepo then got Damage Up (290)
    CrossLance = 2125, // LangloisiertTheLionheart->self, 0.7s cast, visual
    CrossLanceArm = 2126, // Helper->self, 2.2s cast, range 20 width 5 rect, one per direction (a plus around Langloisiert)
    Fire = 966, // MumuepoTheBeholden->player, 1.0s cast, single-target, his ordinary spell
    Standstill = 2127, // MumuepoTheBeholden->self, 4.0s cast, gaze: binds whoever looks (Absolute Bind 434, tethered) before Thal's Fury
    ThalsFury = 2128, // MumuepoTheBeholden->location, 12.0s cast, range 18 circle
    Fireball = 2130, // Boss->location, 2.5s cast, range 6 circle
    HeatBreath = 2131, // Boss->self, 2.0s cast, range 60+R 90-degree cone
    TailSmash = 2132, // Boss->self, 2.4s cast, range 12+R 90-degree cone
    DeadlyHold = 2133, // Boss->player, no cast, single-target
    WildCharge = 2134, // Boss->player, no cast, single-target
}

public enum TetherID : uint
{
    AbsoluteBind = 1, // player->1B2, whoever Standstill caught
}

class ThalsScepter(BossModule module) : BossComponent(module)
{
    private static readonly OID[] _scepters = [OID.ThalsScepter1, OID.ThalsScepter2, OID.ThalsScepter3, OID.ThalsScepter4];
    private BitMask _bound;

    private Actor? Scepter => _scepters.SelectMany(o => Module.Enemies(o)).FirstOrDefault(s => s.IsTargetable);
    public bool ShouldTouch(int slot, Actor actor) => _bound.Any() && !_bound[slot] && !actor.IsDead && Scepter != null;

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.AbsoluteBind && Raid.TryFindSlot(source, out var slot))
            _bound.Set(slot);
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.AbsoluteBind && Raid.TryFindSlot(source, out var slot))
            _bound.Clear(slot);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_bound[slot])
            hints.Add("Bound: run out of Thal's Fury once freed");
        else if (ShouldTouch(slot, actor))
            hints.Add("Touch Thal's Scepter to free the bound!");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (ShouldTouch(slot, actor) && Scepter is var scepter && scepter != null)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(scepter.Position, 2, 5));
            hints.InteractWithTarget = scepter;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (ShouldTouch(pcSlot, pc) && Scepter is var scepter && scepter != null)
            Arena.AddCircle(scepter.Position, 1, ArenaColor.Safe);
    }
}

class Standstill(BossModule module) : Components.CastHint(module, AID.Standstill, "Standstill: binds two players, can't be avoided");

class CrossLance(BossModule module) : Components.StandardAOEs(module, AID.CrossLanceArm, new AOEShapeRect(20, 2.5f));
class Inspirit(BossModule module) : Components.CastHint(module, AID.Inspirit, "Franz: Inspirit (haste buff)");
class DivineEmbrace(BossModule module) : Components.CastHint(module, AID.DivineEmbrace, "Silent Moss: heals an ally");
class Adventurers(BossModule module) : BossComponent(module)
{
    private static readonly OID[] _oids = [OID.FranzTheFair, OID.LangloisiertTheLionheart, OID.UlinbhoTheSandDevil, OID.SilentMossTheSolemn];

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        foreach (var oid in _oids)
            Arena.Actors(Module.Enemies(oid), ArenaColor.Enemy);
    }
}

class ThalsFury(BossModule module) : Components.StandardAOEs(module, AID.ThalsFury, 18)
{
    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
        => Module.FindComponent<ThalsScepter>()?.ShouldTouch(slot, actor) == true ? [] : base.ActiveAOEs(slot, actor);
}
class Fireball(BossModule module) : Components.StandardAOEs(module, AID.Fireball, 6);
class HeatBreath(BossModule module) : Components.StandardAOEs(module, AID.HeatBreath, new AOEShapeCone(63, 45.Degrees()));
class TailSmash(BossModule module) : Components.StandardAOEs(module, AID.TailSmash, new AOEShapeCone(15, 45.Degrees()));

class D213NarasimhaStates : StateMachineBuilder
{
    public D213NarasimhaStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Adventurers>()
            .ActivateOnEnter<CrossLance>()
            .ActivateOnEnter<Inspirit>()
            .ActivateOnEnter<DivineEmbrace>()
            .ActivateOnEnter<Standstill>()
            .ActivateOnEnter<ThalsScepter>()
            .ActivateOnEnter<ThalsFury>()
            .ActivateOnEnter<Fireball>()
            .ActivateOnEnter<HeatBreath>()
            .ActivateOnEnter<TailSmash>()
            .Raw.Update = () => module.PrimaryActor.IsDeadOrDestroyed && module.Enemies(OID.MumuepoTheBeholden).All(e => e.IsDeadOrDestroyed);
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 21, NameID = 2603)]
public class D213Narasimha(ModuleInit init) : BossModule(init, new(-258, 18.2f), new ArenaBoundsCircle(21))
{
    private static readonly OID[] _adventurers = [OID.FranzTheFair, OID.LangloisiertTheLionheart, OID.UlinbhoTheSandDevil, OID.SilentMossTheSolemn];

    protected override bool CheckPull() => base.CheckPull() || _adventurers.Any(o => Enemies(o).Any(e => e.IsTargetable && e.InCombat));

    protected override void DrawEnemies(int pcSlot, Actor pc)
    {
        Arena.Actor(PrimaryActor, ArenaColor.Enemy);
        Arena.Actors(Enemies(OID.MumuepoTheBeholden), ArenaColor.Enemy);
    }
}
