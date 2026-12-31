namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2Nisi : BossComponent
{
    public enum Nisi { None, Alpha, Beta, Gamma, Delta }

    public int ShowPassHint; // show hints for Nth pass
    public int NumActiveNisi { get; private set; }
    private int _numNisiApplications;
    private bool ErrorOnExpire = true;
    private readonly int[] _partners = Utils.MakeArray(PartyState.MaxPartySize, -1);
    public readonly int[] PairNumber = Utils.MakeArray(PartyState.MaxPartySize, -1);
    public readonly Nisi[] Current = new Nisi[PartyState.MaxPartySize];
    public readonly Nisi[] Judgment = new Nisi[PartyState.MaxPartySize];
    public readonly DateTime[] Expiration = new DateTime[PartyState.MaxPartySize];
    private readonly Nisi[] Expected = new Nisi[PartyState.MaxPartySize];

    public P2Nisi(BossModule module) : base(module)
    {
        int[] firstMembersOfGroup = [-1, -1, -1, -1];
        foreach (var p in Service.Config.Get<TEAConfig>().P2NisiPairs.Resolve(Raid))
        {
            ref var partner = ref firstMembersOfGroup[p.group];
            if (partner < 0)
            {
                partner = p.slot;
            }
            else
            {
                _partners[p.slot] = partner;
                _partners[partner] = p.slot;
                PairNumber[p.slot] = PairNumber[partner] = p.group;
            }
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (PassPartnerSlot(slot) >= 0)
        {
            hints.Add("Pass nisi!");
        }

#if DEBUG
        hints.Add($"Pair #{PairNumber[slot]}: {PassPartnerSlot(slot)}", false);
#endif
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var partner = Raid[PassPartnerSlot(pcSlot)];
        if (partner != null)
        {
            Arena.AddLine(pc.Position, partner.Position, ArenaColor.Danger);
        }
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        var nisi = NisiForSID((SID)status.ID);
        if (nisi != Nisi.None && Raid.TryFindSlot(actor.InstanceID, out var slot))
        {
#if DEBUG
            if (Expected[slot] != Nisi.None && Expected[slot] != nisi)
                Service.ChatError($"{actor} gains incorrect nisi {nisi}!");
#endif

            if (Current[slot] != nisi) // sometimes same nisi is reapplied, which is weird...
            {
                ++_numNisiApplications;

                if (Expected[slot] == Nisi.None)
                    Expected[slot] = nisi;
                if (Expected.BoundSafeAt(_partners[slot], Nisi.Alpha) == Nisi.None)
                    Expected[_partners[slot]] = nisi;
            }
            if (Current[slot] == Nisi.None) // sometimes same nisi is reapplied, which is weird... - also i guess nisi could change in a single frame...
                ++NumActiveNisi;
            Current[slot] = nisi;
            Expiration[slot] = status.ExpireAt;
        }

        var judgment = (SID)status.ID switch
        {
            SID.FinalJudgmentNisiAlpha => Nisi.Alpha,
            SID.FinalJudgmentNisiBeta => Nisi.Beta,
            SID.FinalJudgmentNisiGamma => Nisi.Gamma,
            SID.FinalJudgmentNisiDelta => Nisi.Delta,
            _ => Nisi.None
        };
        if (judgment != Nisi.None && Raid.TryFindSlot(actor.InstanceID, out var judgmentSlot))
        {
            Judgment[judgmentSlot] = judgment;
            Expected[judgmentSlot] = judgment;
        }
    }

    public override void OnStatusLose(Actor actor, ActorStatus status)
    {
        var nisi = NisiForSID((SID)status.ID);
        if (nisi != Nisi.None && Raid.TryFindSlot(actor.InstanceID, out var slot) && nisi == Current[slot])
        {
            Current[slot] = Nisi.None;
            Expiration[slot] = default;
            --NumActiveNisi;

#if DEBUG
            if (!Current.Contains(nisi) && ErrorOnExpire)
                Service.ChatError($"{actor} loses {nisi} without passing!");
#endif
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        base.OnEventCast(caster, spell);

        if ((AID)spell.Action.ID == AID.Gavel)
            ErrorOnExpire = false;
    }

    public bool IsSameAndNotExpiring(int slot1, int slot2) => Current[slot1] == Current[slot2] && (Expiration[slot1] > WorldState.FutureTime(1) && Expiration[slot2] > WorldState.FutureTime(1) || Judgment[slot1] != Nisi.None && Judgment[slot1] == Judgment[slot2]);
    public bool PassesPending => _numNisiApplications < 4 + 4 * ShowPassHint;

    private Nisi NisiForSID(SID sid) => sid switch
    {
        SID.FinalDecreeNisiAlpha => Nisi.Alpha,
        SID.FinalDecreeNisiBeta => Nisi.Beta,
        SID.FinalDecreeNisiGamma => Nisi.Gamma,
        SID.FinalDecreeNisiDelta => Nisi.Delta,
        _ => Nisi.None
    };

    public int PassPartnerSlot(int slot, int passNumber = -1)
    {
        if (passNumber < 0)
            passNumber = ShowPassHint;

        if (_numNisiApplications < 4)
            return -1; // initial nisi not applied yet
        if (_numNisiApplications >= 4 + 4 * passNumber)
            return -1; // expected nisi passes are done

        var partner = _partners[slot]; // by default use assigned partner (first two passes before judgments)
        if (Judgment[slot] != Nisi.None)
        {
            if (Current[slot] == Nisi.None)
            {
                // we need to grab correct nisi to match our judgment
                partner = Array.IndexOf(Current, Judgment[slot]);
            }
            else
            {
                // we need to pass nisi to whoever has correct judgment and no nisi
                partner = Array.IndexOf(Judgment, Current[slot]);
                if (partner >= 0 && Current[partner] != Nisi.None && partner < Judgment.Length - 1)
                    partner = Array.IndexOf(Judgment, Current[slot], partner + 1);
            }
        }

        if (partner < 0)
            return -1; // partner not assigned correctly
        if (Current[slot] != Nisi.None && Current[partner] != Nisi.None)
            return -1; // both partners have nisi already
        return partner;
    }

    public int MatchingSlot(int slot)
    {
        if (Current[slot] == Nisi.None)
            return -1;

        foreach (var (i, n) in Current.Index())
            if (n == Current[slot] && i != slot)
                return i;

        return -1;
    }
}
