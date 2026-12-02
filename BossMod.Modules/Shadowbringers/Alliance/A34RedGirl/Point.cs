namespace BossMod.Shadowbringers.Alliance.A34RedGirl;

class Point(BossModule module) : Components.GenericAOEs(module)
{
    private readonly Barrier _barriers = module.FindComponent<Barrier>()!;
    private readonly List<(Actor, bool)> Casters = [];
    private DateTime NextActivation;

    public bool Active { get; private set; }

    public override IEnumerable<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        foreach (var (caster, blocked) in Casters)
            yield return new(new AOEShapeRect(blocked ? 24 : 50, 3), caster.Position, caster.Rotation, NextActivation);
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID is OID.BlackLance or OID.WhiteLance)
        {
            Active = true;
            NextActivation = WorldState.FutureTime(7.2f);
        }
    }

    public override void OnActorPlayActionTimelineEvent(Actor actor, ushort id)
    {
        if ((OID)actor.OID is OID.WhiteLance or OID.BlackLance && id is 0x11D1 or 0x11D2)
        {
            Active = true;
            NextActivation = WorldState.FutureTime(8);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.PointBlackLong or AID.PointBlackShort or AID.PointWhiteShort or AID.PointWhiteLong)
        {
            NumCasts++;
            Casters.RemoveAll(c => c.Item1 == caster);
            if (Casters.Count == 0)
                Active = false;
        }
    }

    public override void Update()
    {
        Casters.Clear();

        if (!Active)
            return;

        foreach (var c in Module.Enemies(OID.BlackLance).Concat(Module.Enemies(OID.WhiteLance)))
        {
            if ((c.RenderFlags & 0x4000) != 0)
                continue;

            var shade = c.OID == (uint)OID.BlackLance ? Shade.Black : Shade.White;

            var isBlocked = _barriers.BarrierPositions.Any(b => b.Center.InRect(c.Position, c.Rotation, 50, 0, 3) && b.Shade == shade);
            Casters.Add((c, isBlocked));
        }
    }
}
