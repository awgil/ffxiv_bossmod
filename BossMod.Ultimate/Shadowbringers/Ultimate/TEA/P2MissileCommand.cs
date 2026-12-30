namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2EarthMissileBaited(BossModule module) : Components.VoidzoneAtCastTarget(module, 5, AID.EarthMissileBaited, OID.VoidzoneEarthMissileBaited, 0.9f);

// spawn radius is 6
// voidzone applies heavy/frostbite at +2.7s
// large zone spawns (and probably activates immediately) at +4s
class P2EarthMissileIce(BossModule module) : Components.VoidzoneAtCastTarget(module, 9, AID.EarthMissileIce, OID.VoidzoneEarthMissileIceSmall, castEventToSpawn: 0.8f, activationDelay: 4)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var (src, spawn) in _sources)
        {
            if ((OID)src.OID == OID.VoidzoneEarthMissileIceSmall)
            {
                hints.AddForbiddenZone(ShapeDistance.Circle(src.Position, 6), spawn.AddSeconds(2.7f));
                hints.AddForbiddenZone(ShapeDistance.Circle(src.Position, 9), spawn.AddSeconds(ActivationDelay));
            }
            else
            {
                hints.AddForbiddenZone(ShapeDistance.Circle(src.Position, 9));
            }
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID is OID.VoidzoneEarthMissileIceLarge or OID.VoidzoneEarthMissileIceSmall)
            AddSource(actor);
    }
}

// note: we use a single spread/stack component for both enumerations and ice missile spreads, since they happen at the same time
// TODO: add hint for spread target to stay close to tornado...
class P2Enumeration(BossModule module) : Components.StrictUniformStackSpread(module, 5, 6, 3, 3, true, false) // TODO: verify enumeration radius
{
    public BitMask EnumTargets;
    public int IceTarget = -1;

    public override (WPos, float)? GetSpreadDestination(int order, Actor target)
    {
        if (Module.Enemies(OID.LiquidRage).FirstOrDefault() is not { } tornado)
            return null;

        if (Raid.TryFindSlot(target, out var slot) && AssignmentsPerSlot.BoundSafeAt(slot) == PartyRolesConfig.Assignment.MT)
            return (tornado.Position + new WDir(0, -8.6f), 0);

        return (tornado.Position + new WDir(0, 8.6f), 0);
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        switch ((IconID)iconID)
        {
            case IconID.Enumeration:
                // note: we assume tanks never share enumeration
                AddStack(actor, WorldState.FutureTime(5.1f), Raid.WithSlot(true).WhereActor(p => p.Role == Role.Tank).Mask());
                AssignStacks();
                break;
            case IconID.EarthMissileIce:
                AddSpread(actor, WorldState.FutureTime(5.1f));
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Enumeration:
                Stacks.Clear();
                break;
            case AID.EarthMissileIce:
                Spreads.Clear();
                IceTarget = Raid.FindSlot(spell.MainTargetID);
                break;
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.VoidzoneEarthMissileIceSmall)
            IceTarget = -1;
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (assignment is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT)
            foreach (var stack in Stacks)
                hints.AddForbiddenZone(ShapeDistance.Circle(stack.Target.Position, stack.Radius), stack.Activation);

        if (IceTarget == slot)
            // voidzone doesn't spawn for about half a second and its position is pretty important
            hints.ForcedMovement = new(0);
        else if (IceTarget >= 0)
            // set here in case people want to do some cleaving during enums
            hints.FindEnemy(((TEA)Module).CruiseChaser())?.PreferProvoking = true;
    }

    void AssignStacks()
    {
        if (Stacks.Count != 2)
            return;

        var stackOrder = Utils.MakeArray(8, -1);
        var haveOrder = false;
        foreach (var (slot, group) in Service.Config.Get<TEAConfig>().P2EnumerationPriority.Resolve(Raid))
        {
            stackOrder[slot] = group;
            haveOrder = true;
        }
        if (!haveOrder)
            return;

        var activation = Stacks[0].Activation;
        List<(int, Actor)> stacks = [];
        List<(int, Actor)> other = [];

        foreach (var (slot, player) in Raid.WithSlot(true).OrderBy(s => stackOrder[s.Item1]))
        {
            if (player.Role == Role.Tank)
                continue;

            if (IsStackTarget(player))
                stacks.Add((slot, player));
            else
                other.Add((slot, player));
        }

        Stacks.Clear();

        foreach (var (slot, stackTarget) in stacks)
        {
            EnumTargets.Set(slot);
            var allowed = BitMask.Build(slot) | other.Take(2).Mask();
            other.RemoveRange(0, 2);
            AddStack(stackTarget, activation, ~allowed);
        }
    }
}

class P2HiddenMinefield(BossModule module) : Components.StandardAOEs(module, AID.HiddenMinefield, new AOEShapeCircle(5))
{
    private readonly PartyRolesConfig.Assignment[] Assignments = Service.Config.Get<PartyRolesConfig>().AssignmentsPerSlot(module.WorldState.Party).OrUnassigned();
    private readonly PartyRolesConfig.Assignment Soaker = Service.Config.Get<TEAConfig>().P2MineSoaker;
    private readonly List<WPos> _mines = [];

    public bool EnableSoakHint;
    const float ExplosionRadius = 8;
    const float TriggerRadius = 3; // TODO
    DateTime Deadline;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Assignments[pcSlot] == Soaker)
            foreach (var m in _mines)
                Arena.AddCircleWithShadow(m, TriggerRadius, ArenaColor.Safe);
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        base.DrawArenaBackground(pcSlot, pc);

        if (Assignments[pcSlot] != Soaker)
            foreach (var m in _mines)
                Arena.ZoneCircle(m, ExplosionRadius, ArenaColor.AOE);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        if (_mines.Count == 0)
            return;

        if (Soaker != PartyRolesConfig.Assignment.Unassigned && Soaker == assignment)
        {
            var mineZone = ShapeDistance.Union([.. _mines.Select(m => ShapeDistance.Circle(m, TriggerRadius))]);
            if (EnableSoakHint)
                hints.AddForbiddenZone(mineZone.Inverted(), Deadline.AddSeconds(-1));
            else
                hints.AddForbiddenZone(mineZone);
        }
        else
        {
            foreach (var m in _mines)
                hints.AddForbiddenZone(ShapeDistance.Circle(m, ExplosionRadius), DateTime.MaxValue);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);
        if (spell.Action == WatchedAction)
        {
            _mines.Add(caster.Position);
            Deadline = Module.CastFinishAt(spell, 9.1f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);
        if ((AID)spell.Action.ID is AID.HiddenMine or AID.HiddenMineShrapnel)
            _mines.RemoveAll(m => m.AlmostEqual(caster.Position, 1));
    }
}
