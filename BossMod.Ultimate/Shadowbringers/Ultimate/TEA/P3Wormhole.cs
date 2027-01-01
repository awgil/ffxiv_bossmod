using Lumina.Data.Parsing.Scd;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P3WormholeLimitCut(BossModule module) : LimitCut(module, 2.7f, true);
class P3WormholeSacrament(BossModule module) : Components.StandardAOEs(module, AID.SacramentWormhole, new AOEShapeCross(100, 8));

class P3WormholeRepentance(BossModule module) : BossComponent(module)
{
    public int NumSoaks { get; private set; }
    private bool _chakramsStarted;
    private bool _chakramsDone;
    private readonly LimitCut? _limitCut = module.FindComponent<LimitCut>();
    private readonly List<WPos> _wormholes = [];
    DateTime _nextActivation;

    private static readonly float[] _radiuses = [8, 6, 3];

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var alex = ((TEA)Module).AlexPrime();
        if (alex == null || NumSoaks >= 3)
            return;

        var order = _limitCut?.PlayerOrder[slot] ?? 0;
        if (order == 0)
            return;

        var dirToAlex = (alex.Position - Module.Center).Normalized();
        var dirToSide = SelectSide(order, dirToAlex);
        var shouldSoak = ShouldSoakWormhole(order);

        if (_chakramsDone)
        {
            // show hints for soaking or avoiding wormhole
            var soakingWormhole = _wormholes.Any(w => actor.Position.InCircle(w, _radiuses[NumSoaks]));
            if (soakingWormhole != shouldSoak)
                hints.Add(shouldSoak ? "Soak the wormhole!" : "GTFO from wormhole!");
        }
    }

    public override void AddMovementHints(int slot, Actor actor, MovementHints movementHints)
    {
        var alex = ((TEA)Module).AlexPrime();
        if (alex == null || NumSoaks >= 3)
            return;

        var order = _limitCut?.PlayerOrder[slot] ?? 0;
        if (order == 0)
            return;

        if (!ShouldSoakWormhole(order) || !_chakramsDone)
        {
            var dirToAlex = (alex.Position - Module.Center).Normalized();
            var dirToSide = SelectSide(order, dirToAlex);
            movementHints.Add(actor.Position, Module.Center + SafeSpotOffset(order, dirToAlex, dirToSide), ArenaColor.Safe);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!_chakramsStarted)
            return;

        var alex = ((TEA)Module).AlexPrime();
        if (alex == null || NumSoaks >= 3)
            return;

        var order = _limitCut?.PlayerOrder[slot] ?? 0;
        if (order == 0)
            return;

        // var shouldSoak = ShouldSoakWormhole(order);

        var dirToAlex = (alex.Position - Module.Center).Normalized();
        var dirToSide = SelectSide(order, dirToAlex);

        var wormholeShape = ShapeDistance.Union([.. _wormholes.Select(w => ShapeDistance.Circle(w, _radiuses[NumSoaks]))]);

        if (_chakramsDone)
            hints.AddForbiddenZone(wormholeShape.Inverted(ShouldSoakWormhole(order)), _nextActivation);

        hints.AddDestinationForced(Module.Center + SafeSpotOffset(order, dirToAlex, dirToSide), actor.Position, DateTime.MaxValue);
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var alex = ((TEA)Module).AlexPrime();
        if (alex == null || NumSoaks >= 3)
            return;

        var pcOrder = _limitCut?.PlayerOrder[pcSlot] ?? 0;
        if (pcOrder == 0)
            return;

        var dirToAlex = (alex.Position - Module.Center).Normalized();
        var dirToSide = SelectSide(pcOrder, dirToAlex);
        var shouldSoak = ShouldSoakWormhole(pcOrder);

        foreach (var w in _wormholes)
            Arena.AddCircle(w, _radiuses[NumSoaks], shouldSoak && dirToSide.Dot(w - Module.Center) > 0 ? ArenaColor.Safe : ArenaColor.Danger);

        if (!shouldSoak || !_chakramsDone)
            Arena.AddCircle(Module.Center + SafeSpotOffset(pcOrder, dirToAlex, dirToSide), 1, ArenaColor.Safe);
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.Wormhole1)
        {
            _wormholes.Add(actor.Position);
            if (_nextActivation == default)
                _nextActivation = WorldState.FutureTime(10); // TODO: figure it out
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.EyeOfTheChakram:
                _chakramsDone = true;
                break;
            case AID.Repentance1:
                NumSoaks = 1;
                break;
            case AID.Repentance2:
                NumSoaks = 2;
                break;
            case AID.Repentance3:
                NumSoaks = 3;
                break;
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if ((AID)spell.Action.ID == AID.EyeOfTheChakram)
            _chakramsStarted = true;
    }

    private bool ShouldSoakWormhole(int order) => order switch
    {
        5 or 6 => NumSoaks == 0,
        7 or 8 => NumSoaks == 1,
        1 or 2 => NumSoaks == 2,
        _ => false
    };

    // assume LPDU strats: looking away from alex, odd go left, even go right
    private WDir SelectSide(int order, WDir dirToAlex) => (order & 1) != 0 ? dirToAlex.OrthoR() : dirToAlex.OrthoL();

    private WDir SafeSpotOffset(int order, WDir dirToAlex, WDir dirToSide)
    {
        var ordersDone = _limitCut?.NumCasts ?? 0;
        if (order > ordersDone && order <= ordersDone + 4) // next jump at player, so go to assigned spot
        {
            // assume LPDU assignments: 1/2/5/6 go opposite alex, rest go towards
            var towardsAlex = order is 3 or 4 or 7 or 8;
            // distance = 19, divided by sqrt(2)
            return 13.435f * (towardsAlex ? dirToSide + dirToAlex : dirToSide - dirToAlex);
        }
        else if (_chakramsDone)
        {
            // after chakrams are done, assume inactive chill at sides, this avoids sacrament
            return 19 * dirToSide;
        }
        else
        {
            // before chakrams, move slightly away from alex, to guarantee not being clipped by jump
            // ~20 degrees => 6.5 away from alex => 17.8 to the side
            return 17.8f * dirToSide - 6.5f * dirToAlex;
        }
    }
}

class P3WormholeIncineratingHeat(BossModule module) : Components.StrictStackWithCastTargets(module, AID.IncineratingHeat, 5, 8)
{
    public override (WPos, float)? GetStackDestination(int order, Actor target) => (Arena.Center, 1);
}

class P3WormholeEnumeration(BossModule module) : Components.StrictUniformStackSpread(module, 5, 0, 3, 3, raidwideOnResolve: false) // TODO: verify enumeration radius
{
    private BitMask _targets; // we start showing stacks only after incinerating heat is resolved
    private DateTime _activation;

    public override (WPos, float)? GetStackDestination(int order, Actor target) => (new(order == 0 ? 94.5f : 105.5f, 100), 0);

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.Enumeration)
        {
            _targets.Set(Raid.FindSlot(actor.InstanceID));
            _activation = WorldState.FutureTime(5.1f);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.Enumeration:
                Stacks.Clear();
                break;
            case AID.IncineratingHeat:
                var fill = Raid.WithSlot(true).ExcludedFromMask(_targets).WhereActor(a => a.Role is Role.Healer or Role.Tank).OrderBy(a => a.Item2.Role).ToList();

                foreach (var (slot, target) in Raid.WithSlot(true).IncludedInMask(_targets).OrderBy(s => s.Item2.InstanceID))
                {
                    var fills = fill.Take(2).Mask();
                    fills.Set(slot);
                    AddStack(target, _activation, ~fills);
                    fill.RemoveRange(0, 2);
                }
                break;
        }
    }
}
