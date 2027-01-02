namespace BossMod.Shadowbringers.Ultimate.TEA;

class P4TemporalPrison : Components.GenericTowers
{
    public int NumPrisons { get; private set; }

    private static readonly uint[] PadsClockwise = [
        0x7C86C6,
        0x7C86C8,
        0x7C86C9,
        0x7C86CA,
        0x7C86CB,
        0x7C86CC,
        0x7C86CD,
    ];

    private readonly int[] _slotsBySoakOrder = Utils.MakeArray(PartyState.MaxPartySize, -1);

    public P4TemporalPrison(BossModule module) : base(module)
    {
        foreach (var (slot, group) in Service.Config.Get<TEAConfig>().P4TemporalPrison.Resolve(Raid))
            _slotsBySoakOrder[group] = slot;
    }

    public override void OnActorTimelineStateChange(Actor actor, uint state)
    {
        if (PadsClockwise.IndexOf(actor.LayoutID) is >= 0 and var index && (state & 0xFFFF) == 0x840)
        {
            var angle = 135 - 45 * index;
            var soaker = BitMask.Build(_slotsBySoakOrder[Towers.Count]);
            Towers.Add(new(Module.Center + angle.Degrees().ToDirection() * 12, 4, forbiddenSoakers: soaker.Any() ? ~soaker : default, activation: WorldState.FutureTime(8.1f)));
        }
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        if ((SID)status.ID == SID.TemporalPrison && actor.Type == ActorType.Player) // pet also gets the status LMAO
        {
            ++NumPrisons;
            if (Towers.Count > 0)
                Towers.RemoveAt(0);
        }
    }
}
