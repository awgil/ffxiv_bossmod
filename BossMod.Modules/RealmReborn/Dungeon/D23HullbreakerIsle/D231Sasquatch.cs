namespace BossMod.RealmReborn.Dungeon.D23HullbreakerIsle.D231Sasquatch;

public enum OID : uint
{
    Boss = 0xB98, // R3.000, x1
    SmallfootSifaka = 0xB99, // R0.840, x2, spawn ~15s into the fight
    BananaTree1 = 0x1E945E, // R2.000, six Wild Banana Trees round the room's edge, targetable during the fight
    BananaTree2 = 0x1E945F,
    BananaTree3 = 0x1E9460,
    BananaTree4 = 0x1E9461,
    BananaTree5 = 0x1E9466,
    BananaTree6 = 0x1E9467,
    Banana1 = 0x1E9462, // R0.500, one under each tree: EAnim 00010002 when the tree is shaken (a banana on the ground), 00040008 once eaten
    Banana2 = 0x1E9463,
    Banana3 = 0x1E9464,
    Banana4 = 0x1E9465,
    Banana5 = 0x1E9468,
    Banana6 = 0x1E9469,
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    AutoAttack1 = 872, // SmallfootSifaka->player, no cast, single-target
    RipeBanana = 2204, // Boss->self, no cast, single-target, eats a banana: Damage Up (443) +1 stack
    Browbeat = 2205, // Boss->player, no cast, single-target, tankbuster
    StoolPelt = 2206, // Boss->location, 2.5s cast, range 5 circle
    ChestThump = 2207, // Boss->self, no cast, range 50+R circle, raidwide + Vulnerability Up (202), every ~6s until a banana drops
    Streak = 2208, // Boss->player, no cast, width 6 rect charge, 4.4s after icon 1
}

public enum SID : uint
{
    VulnerabilityDown = 350, // boss, while he beats his chest (Chest Thump phase)
    DamageUp = 443, // boss, a stack per banana eaten
}

public enum IconID : uint
{
    Streak = 1, // player
}

class StoolPelt(BossModule module) : Components.StandardAOEs(module, AID.StoolPelt, 5);

class Streak(BossModule module) : Components.GenericBaitAway(module, AID.Streak)
{
    private static readonly AOEShapeRect Shape = new(0, 3);

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Streak)
            CurrentBaits.Add(new(Module.PrimaryActor, actor, Shape, WorldState.FutureTime(4.4f)));
    }

    public override void Update()
    {
        foreach (ref var b in CurrentBaits.AsSpan())
            if (b.Shape is AOEShapeRect shape)
                b.Shape = shape with { LengthFront = (b.Target.Position - b.Source.Position).Length() };
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == WatchedAction)
        {
            ++NumCasts;
            CurrentBaits.Clear();
        }
    }
}

class Bananas(BossModule module) : BossComponent(module)
{
    private static readonly uint[] _trees = [(uint)OID.BananaTree1, (uint)OID.BananaTree2, (uint)OID.BananaTree3, (uint)OID.BananaTree4, (uint)OID.BananaTree5, (uint)OID.BananaTree6];
    private static readonly uint[] _bananas = [(uint)OID.Banana1, (uint)OID.Banana2, (uint)OID.Banana3, (uint)OID.Banana4, (uint)OID.Banana5, (uint)OID.Banana6];
    private readonly HashSet<ulong> _down = [];
    private DateTime _thumpStart;
    private DateTime _shakeSeen;
    private Actor? _shaker;

    private bool Thumping => Module.PrimaryActor.FindStatus(SID.VulnerabilityDown) != null;
    private IEnumerable<Actor> Trees => WorldState.Actors.Where(a => _trees.Contains(a.OID) && a.IsTargetable);
    private IEnumerable<Actor> BananasDown => WorldState.Actors.Where(a => _down.Contains(a.InstanceID));

    private Actor? Shaker()
    {
        var trees = Trees.ToList();
        return trees.Count == 0 ? null : Raid.WithoutSlot().MinBy(p => trees.Min(t => (t.Position - p.Position).LengthSq()));
    }

    public override void Update()
    {
        if (!Thumping)
            _thumpStart = default;
        else if (_thumpStart == default)
            _thumpStart = WorldState.CurrentTime;
        foreach (var p in Raid.WithoutSlot())
        {
            if (p.CastInfo is { } c && WorldState.Actors.Find(c.TargetID) is { } t && _trees.Contains(t.OID))
            {
                _shakeSeen = WorldState.CurrentTime;
                _shaker = p;
            }
        }
    }

    private bool Busy(Actor actor) => _shakeSeen != default && (_shaker != actor || WorldState.CurrentTime > _shakeSeen.AddSeconds(0.2f)) && WorldState.CurrentTime < _shakeSeen.AddSeconds(2.5f);

    private bool ShouldShake(Actor actor) => Thumping && _down.Count == 0 && !Busy(actor) && (actor == Shaker() || WorldState.CurrentTime >= _thumpStart.AddSeconds(3));

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (!_bananas.Contains(actor.OID))
            return;
        if (state == 0x00010002)
            _down.Add(actor.InstanceID);
        else if (state == 0x00040008)
            _down.Remove(actor.InstanceID);
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (Thumping && _down.Count == 0)
            hints.Add("Shake a banana tree!");
        if (Module.PrimaryActor.FindStatus(SID.DamageUp) is { } up)
            hints.Add($"Sasquatch has eaten {up.Extra} banana{(up.Extra == 1 ? "" : "s")}");
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_down.Count > 0)
            hints.Add("Banana's down: don't shake another tree", false);
        else if (Thumping && Busy(actor))
            hints.Add($"{_shaker?.Name} is shaking a tree: leave the others", false);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!ShouldShake(actor))
            return;
        if (Trees.MinBy(t => (t.Position - actor.Position).LengthSq()) is { } tree)
        {
            hints.GoalZones.Add(AIHints.GoalSingleTarget(tree.Position, 3, 5));
            hints.InteractWithTarget = tree;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var mine = ShouldShake(pc);
        foreach (var t in Trees)
            Arena.AddCircle(t.Position, 2, mine ? ArenaColor.Safe : ArenaColor.Object);
        foreach (var b in BananasDown)
            Arena.AddCircle(b.Position, 1, ArenaColor.Danger);
    }
}

class SmallfootSifakaAdds(BossModule module) : Components.Adds(module, (uint)OID.SmallfootSifaka, 1);

class D231SasquatchStates : StateMachineBuilder
{
    public D231SasquatchStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<StoolPelt>()
            .ActivateOnEnter<Streak>()
            .ActivateOnEnter<Bananas>()
            .ActivateOnEnter<SmallfootSifakaAdds>();
    }
}

[ModuleInfo(Contributors = "Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 23, NameID = 2901)]
public class D231Sasquatch(ModuleInit init) : BossModule(init, ArenaCenter, ArenaShape)
{
    private static readonly WPos ArenaCenter = new(220, -12);
    private static readonly ArenaBoundsCustom ArenaShape = new(24, new([new RelPolygonWithHoles([new(2.25f, -22.89f), new(4.49f, -22.56f), new(6.68f, -22.01f), new(9.32f, -21.03f), new(11.75f, -19.77f), new(13.7f, -18.47f), new(15.45f, -17.04f), new(17.42f, -15.02f), new(18.8f, -13.24f), new(20.07f, -11.21f), new(21.75f, -4.06f), new(21.75f, 4.56f), new(20.09f, 11.17f), new(19.58f, 12.04f), new(19.03f, 12.42f), new(16.46f, 15f), new(15.25f, 15f), new(15.25f, 15.98f), new(11.65f, 19.06f), new(11.22f, 20.07f), new(9.32f, 21.03f), new(7.21f, 21.84f), new(4.49f, 22.56f), new(2.82f, 22.83f), new(0f, 23f), new(-2.25f, 22.89f), new(-4.49f, 22.56f), new(-7.75f, 21.66f), new(-12.44f, 19.33f), new(-14.5f, 17.46f), new(-14.5f, 16.42f), new(-15.75f, 16.22f), new(-19.43f, 12.3f), new(-20.21f, 10.96f), new(-22f, 3.81f), new(-22f, 0.64f), new(-21.25f, 0.39f), new(-21.25f, -0.14f), new(-22f, -0.39f), new(-22f, -3.81f), new(-20.1f, -11.16f), new(-19.53f, -12.13f), new(-17.75f, -13.7f), new(-14.34f, -14.67f), new(-12.99f, -17.14f), new(-12.85f, -19.06f), new(-9.32f, -21.03f), new(-7.21f, -21.84f), new(-4.49f, -22.56f), new(-2.82f, -22.83f), new(0f, -23f)])]));
}
