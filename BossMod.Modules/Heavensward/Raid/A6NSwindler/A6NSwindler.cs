namespace BossMod.Heavensward.Raid.A6NSwindler;

public enum OID : uint
{
    Boss = 0x15CF, // R2.250, x1
    Helper = 0x15D3, // R0.500, x10, Helper type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x6, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x3, EventObj type
    Actor1e9fcd = 0x1E9FCD, // R2.000, x1, EventObj type
    Brawler = 0x15CE, // R2.250, x1
    Floor = 0x1E9FC8, // R2.000, x1, EventObj type, the panel controller at the centre
    Exit = 0x1E850B, // R0.500, x1, EventObj type
    Exit1 = 0x1E9941, // R2.000, x1, EventObj type
}

public enum AID : uint
{
    AutoAttack = 5914, // Boss->player, no cast, single-target
    MagickedMark = 5915, // Boss->player, no cast, single-target
    Height = 5916, // Boss->self, 5.0s cast, single-target
    HeightError = 5917, // Helper->player, no cast, single-target
    BioArithmeticks = 5919, // Boss->self, 3.0s cast, range 80+R circle
    Enumeration = 5918, // Helper->self, no cast, range 5 ???
}

public enum SID : uint
{
    MagneticLevitation = 1044, // none->player, extra=0x1E
    LowArithmeticks = 1021, // none->player, extra=0x0
    HighArithmeticks = 1022, // none->player, extra=0x0
    VulnerabilityUp = 202, // Helper->player, extra=0x1/0x2
}

public enum IconID : uint
{
    Height = 37, // player->self
    Enumeration2 = 64, // player->self
    Enumeration3 = 65, // player->self
    Enumeration4 = 66, // player->self
}

class BioArithmeticks(BossModule module) : Components.RaidwideCast(module, AID.BioArithmeticks);
class Enumeration(BossModule module) : Components.GenericStackSpread(module)
{
    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID is < (uint)IconID.Enumeration2 or > (uint)IconID.Enumeration4)
            return;
        var count = (int)(iconID - (uint)IconID.Enumeration2) + 2;
        Stacks.Add(new(actor, 5f, count, count, WorldState.FutureTime(5.1f)));
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Enumeration)
            Stacks.Clear();
    }

    private int OthersInside(Stack s, Actor actor) => Raid.WithoutSlot().Exclude(actor).InRadius(s.Target.Position, s.Radius).Count();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var s in Stacks)
        {
            if (s.Target == actor)
                continue;
            if (OthersInside(s, actor) < s.MinSize)
                hints.AddForbiddenZone(ShapeDistance.InvertedCircle(s.Target.Position, s.Radius - 1.5f), s.Activation);
            else
                hints.AddForbiddenZone(ShapeDistance.Circle(s.Target.Position, s.Radius + 1f), s.Activation);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        foreach (var s in ActiveStacks)
        {
            var others = OthersInside(s, actor);
            if (s.Target == actor)
            {
                hints.Add($"Stack on you {others + 1}/{s.MinSize}", others + 1 != s.MinSize);
                continue;
            }
            var inside = actor.Position.InCircle(s.Target.Position, s.Radius);
            if (others < s.MinSize)
                hints.Add($"Stack with {s.Target.Name} {others + (inside ? 1 : 0)}/{s.MinSize}", !inside);
            else
                hints.Add($"Stay away from {s.Target.Name} {others + (inside ? 1 : 0)}/{s.MinSize}", inside);
        }
    }
}

class Height(BossModule module) : Components.CastCounter(module, AID.Height)
{
    private const float Tile = 9.5f;
    private const float Pad = 1f;
    private int _raised = -1;
    private DateTime _resolve;

    private bool? NeedHigh(Actor actor) => actor.FindStatus((uint)SID.LowArithmeticks) != null ? true : actor.FindStatus((uint)SID.HighArithmeticks) != null ? false : null;

    private WPos TileCenter(int r, int c) => Module.Center + new WDir(-2 * Tile + (c + 0.5f) * Tile, -2 * Tile + (r + 0.5f) * Tile);

    private bool IsHigh(WPos p)
    {
        var off = p - Module.Center;
        var c = Math.Clamp((int)MathF.Floor((off.X + 2 * Tile) / Tile), 0, 3);
        var r = Math.Clamp((int)MathF.Floor((off.Z + 2 * Tile) / Tile), 0, 3);
        return _raised >= 0 && (r + c) % 2 == _raised;
    }

    private static bool InsidePadded(WPos p)
    {
        var off = p - new WPos(0f, -248f);
        var fx = ((off.X + 2 * Tile) % Tile + Tile) % Tile;
        var fz = ((off.Z + 2 * Tile) % Tile + Tile) % Tile;
        return fx >= Pad && fx <= Tile - Pad && fz >= Pad && fz <= Tile - Pad;
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (actor.OID == (uint)OID.Floor)
            _raised = (state >> 16) switch { 0x10 => 0, 0x04 => 1, _ => -1 };
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == (uint)AID.Height)
            _resolve = Module.CastFinishAt(spell);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (NeedHigh(actor) is not bool high)
            return;
        var right = _raised >= 0 && IsHigh(actor.Position) == high;
        var ground = high ? "high" : "low";
        if (!right)
            hints.Add($"Go to {ground} ground!");
        else if (!InsidePadded(actor.Position))
            hints.Add("Too close to the tile's edge!");
        else
            hints.Add($"Stay on {ground} ground", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_raised < 0 || NeedHigh(actor) is not bool high)
            return;
        var activation = _resolve > WorldState.CurrentTime ? _resolve : WorldState.FutureTime(1);
        for (var r = 0; r < 4; ++r)
            for (var c = 0; c < 4; ++c)
                if (((r + c) % 2 == _raised) != high)
                    hints.AddForbiddenZone(ShapeDistance.Rect(TileCenter(r, c), new WDir(0, 1), Tile / 2 + Pad, Tile / 2 + Pad, Tile / 2 + Pad), activation);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (_raised < 0 || NeedHigh(pc) is not bool high)
            return;
        for (var r = 0; r < 4; ++r)
            for (var c = 0; c < 4; ++c)
            {
                var good = ((r + c) % 2 == _raised) == high;
                Arena.ZoneRect(TileCenter(r, c), new WDir(0, 1), Tile / 2, Tile / 2, Tile / 2, good ? ArenaColor.SafeFromAOE : ArenaColor.AOE);
            }
    }
}

class A6NSwindlerStates : StateMachineBuilder
{
    public A6NSwindlerStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<BioArithmeticks>()
            .ActivateOnEnter<Enumeration>()
            .ActivateOnEnter<Height>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 137, NameID = 4705)]
public class A6NSwindler(ModuleInit init) : BossModule(init, new(0f, -248f), new ArenaBoundsSquare(19f));
