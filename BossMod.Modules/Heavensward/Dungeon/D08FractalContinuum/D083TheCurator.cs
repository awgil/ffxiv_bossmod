namespace BossMod.Heavensward.Dungeon.D08FractalContinuum.D083TheCurator;

public enum OID : uint
{
    Boss = 0x1018, // R4.5
    AetherochemicalMine = 0x101A, // R1.0
    ClockworkAlarum = 0x1019, // R2.25
    Helper = 0xD25
}

public enum AID : uint
{
    AutoAttack = 872, // Boss->player, no cast, single-target

    Sanctification = 3977, // Boss->self, no cast, range 12+R 120-degree cone
    Unholy = 3978, // Boss->self, no cast, range 80+R circle
    AetherochemicalExplosive = 3979, // Boss->self, 3.0s cast, ???, apply Aetherochemical Bomb status (should be cleansed)
    AetherochemicalExplosionStatus = 3980, // Helper->location, no cast, ???
    BrokenGlass = 3982, // Helper->self, no cast, ???
    TheEducator = 3981, // Boss->self, 6.0s cast, ???
    AetherochemicalMine = 3983, // Helper->self, no cast, single-target
    AetherochemicalExplosionMine = 3984, // AetherochemicalMine->self, no cast, range 12 circle, knockback 10, away from source
    TheEducatorBootSequence = 3986, // ClockworkAlarum->self, 3.0s cast, single-target
    SeedOfTheRivers = 3985, // Helper->location, 3.0s cast, range 5 circle
}

public enum SID : uint
{
    AetherochemicalBomb = 723, // none->player, extra=0x0
}

class SeedOfTheRivers(BossModule module) : Components.StandardAOEs(module, AID.SeedOfTheRivers, 5f);
class Sanctification(BossModule module) : Components.Cleave(module, AID.Sanctification, new AOEShapeCone(16.5f, 60f.Degrees()), activeWhileCasting: false)
{
    private readonly List<(DateTime from, DateTime to)> _windows = [(module.WorldState.CurrentTime, module.WorldState.FutureTime(5.6f))];

    private bool Active => _windows.Any(w => WorldState.CurrentTime >= w.from && WorldState.CurrentTime < w.to);

    private void Expect(float from, float to) => _windows.Add((WorldState.FutureTime(from), WorldState.FutureTime(to)));

    public override void Update()
    {
        _windows.RemoveAll(w => w.to < WorldState.CurrentTime);
        NextExpected = _windows.Count > 0 ? _windows.Min(w => w.to).AddSeconds(-0.5f) : default;
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        switch ((AID)spell.Action.ID)
        {
            case AID.Unholy:
                Expect(0, 2.5f);
                Expect(7.5f, 9.6f);
                break;
            case AID.TheEducator:
                Expect(5.2f, 7.7f);
                break;
            case AID.Sanctification:
                _windows.Clear();
                break;
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Active)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Active)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Active)
            base.DrawArenaForeground(pcSlot, pc);
    }
}

class Educator(BossModule module) : Components.GenericAOEs(module)
{
    private readonly WPos center = new(0f, -350f);
    private readonly AOEShapeRect square = new(5.5f, 5.5f, 5.5f);
    private BitMask activeCells;
    private readonly List<AOEInstance> _aoes = [];

    public int CellIndex(WPos pos)
    {
        var off = pos - center;
        return (CoordinateIndex(off.Z) << 2) | CoordinateIndex(off.X);
    }

    private int CoordinateIndex(float coord) => coord switch
    {
        < -10f => 0,
        < 0f => 1,
        < 10f => 2,
        _ => 3
    };

    public WPos CellCenter(int index)
    {
        var x = -15f + 10f * (index & 3);
        var z = -15f + 10f * (index >> 2);
        return center + new WDir(x, z);
    }

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var a in _aoes)
            yield return a;
        if (activeCells.NumSetBits() == 16)
            yield break;
        for (var i = 0; i < 16; ++i)
            if (activeCells[i])
                yield return new(square, CellCenter(i));
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID is var id && id == (uint)AID.TheEducator)
        {
            var centerIndex = CellIndex(spell.LocXZ);
            var rowStart = centerIndex & 3;
            var columnStart = centerIndex >> 2;

            for (var i = 0; i < 4; ++i)
            {
                activeCells[(columnStart << 2) | i] = true;
                activeCells[(i << 2) | rowStart] = true;
            }
        }
        else if (id == (uint)AID.TheEducatorBootSequence)
        {
            _aoes.Add(new(square, CellCenter(CellIndex(spell.LocXZ)), default, Module.CastFinishAt(spell)));
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.TheEducatorBootSequence)
        {
            var center = CellCenter(CellIndex(spell.LocXZ));
            _aoes.RemoveAll(a => a.Origin == center);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.TheEducatorBootSequence)
        {
            var index = CellIndex(caster.Position);
            activeCells[index] = true;
        }
    }

    public override void OnEventDirectorUpdate(uint updateID, uint param1, uint param2, uint param3, uint param4)
    {
        if (updateID == 0x80000004 || activeCells == default)
        {
            return;
        }
        activeCells = default;
        Arena.Bounds = new ArenaBoundsSquare(19.5f);
        Arena.Center = center;
    }
}

class AetherochemicalMine(BossModule module) : Components.GenericAOEs(module)
{
    private static readonly AOEShapeCircle _shape = new(5f);
    private readonly List<AOEInstance> _aoes = [];

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor) => _aoes;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.AetherochemicalMine:
                _aoes.Add(new(_shape, caster.Position));
                break;
            case AID.AetherochemicalExplosionMine:
                _aoes.RemoveAll(a => a.Origin == caster.Position);
                break;
        }
    }

    public override void OnActorDestroyed(Actor actor)
    {
        if ((OID)actor.OID == OID.AetherochemicalMine)
            _aoes.RemoveAll(a => a.Origin == actor.Position);
    }
}

class AetherochemicalBomb(BossModule module) : Components.GenericStackSpread(module)
{
    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.AetherochemicalBomb)
        {
            Spreads.Add(new(actor, 8f, WorldState.FutureTime(6f)));
        }
    }

    public override void OnStatusLose(Actor actor, in ActorStatus status)
    {
        if (status.ID == (uint)SID.AetherochemicalBomb)
        {
            Spreads.Clear();
        }
    }
}

class AetherochemicalBombCleanse(BossModule module) : Components.CleanseHint(module, (uint)SID.AetherochemicalBomb);
class ClockworkAlarum(BossModule module) : Components.Adds(module, (uint)OID.ClockworkAlarum, 1);

class D083TheCuratorStates : StateMachineBuilder
{
    public D083TheCuratorStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<SeedOfTheRivers>()
            .ActivateOnEnter<Educator>()
            .ActivateOnEnter<Sanctification>()
            .ActivateOnEnter<AetherochemicalMine>()
            .ActivateOnEnter<AetherochemicalBomb>()
            .ActivateOnEnter<AetherochemicalBombCleanse>()
            .ActivateOnEnter<ClockworkAlarum>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 35, NameID = 3434)]
public class D083TheCurator(ModuleInit init) : BossModule(init, new(0f, -350f), new ArenaBoundsSquare(19.5f));
