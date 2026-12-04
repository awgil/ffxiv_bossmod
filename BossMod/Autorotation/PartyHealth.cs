namespace BossMod.Autorotation;

public class TrackPartyHealth(WorldState World)
{
    public record struct PartyMemberState
    {
        public int Slot;
        public int PredictedHP;
        public int PredictedHPMissing;
        public float AttackerStrength;
        // predicted ratio including pending HP loss and current attacker strength
        public float PredictedHPRatio;
        // current ratio execluding pending HP loss
        public float CurrentHPRatio;
        // remaining time on cleansable status, to avoid casting it on a target that will lose the status by the time we finish
        public float EsunableStatusRemaining;
        // tank invulns go here, but also statuses like Excog that give burst heal below a certain HP threshold
        // no point in spam healing a tank in an area with high mob density (like Sirensong Sea pull after second boss) until their excog falls off
        public float NoHealStatusRemaining;
        // Doom (1769 and possibly other statuses) is only removed once a player reaches full HP, must be healed asap
        public float DoomRemaining;
        public Vector2 AveragePosition;
        public float MoveDelta;
        public DateTime LastCombat;
    }

    public record PartyHealthState
    {
        public int LowestHPSlotCurrent;
        public int LowestHPSlotPredicted;
        public int Count;
        public float AvgCurrent;
        public float StdDevCurrent;
        public float AvgPredicted;
        public float StdDevPredicted;
        public int LowestNPCSlotCurrent = -1;
        public int LowestNPCSlotPredicted = -1;
    }

    public const float AOEBreakpointHPVariance = 0.25f;

    public readonly PartyMemberState[] PartyMemberStates = new PartyMemberState[PartyState.MaxAllies];
    public PartyHealthState PartyHealth { get; private set; } = new();

    private bool _haveRealPartyMembers;
    private BitMask _trackedActors;

    public IEnumerable<(int, Actor)> TrackedMembers => World.Party.WithSlot().IncludedInMask(_trackedActors);

    private static readonly uint[] NoHealStatuses = [
        82, // Hallowed Ground
        409, // Holmgang
        810, // Living Dead
        811, // Walking Dead
        1220, // Excogitation
        1836, // Superbolide
        2685, // Catharsis of Corundum
        (uint)WAR.SID.BloodwhettingDefenseLong,
        3902, // Vigilant

        // everything called "HP Recovery Down"
        2852,
        2977,
        2978,
        3967,

        // Accretion, triggers earth raidwide when healing target to full, let players handle it manually
        1604
    ];

    private static readonly uint[] DoomStatuses = [
        1769
    ];

    private float StatusDuration(DateTime expireAt) => Math.Max((float)(expireAt - World.CurrentTime).TotalSeconds, 0.0f);

    private PartyHealthState CalculatePartyHealthState(Func<Actor, bool> filter)
    {
        var count = 0;
        var meanPred = 0f;
        var meanPred2 = 0f;
        var minPred = float.MaxValue;
        var minSlotPred = -1;
        var meanCur = 0f;
        var meanCur2 = 0f;
        var minCur = float.MaxValue;
        var minSlotCur = -1;
        var minNPCPred = float.MaxValue;
        var minNPCSlotPred = -1;
        var minNPCCur = float.MaxValue;
        var minNPCSlotCur = -1;

        foreach (var slot in _trackedActors.SetBits())
        {
            var p = PartyMemberStates[slot];
            var act = World.Party[p.Slot];
            if (act == null || !filter(act))
                continue;

            // player has tank invuln/excog/etc, skip them
            if (p.NoHealStatusRemaining > 1.5f && p.DoomRemaining == 0)
                continue;

            // no amount of healing can save player, skip them
            if (act.PendingHPDifferences.Any(p => -p.Value >= act.HPMP.MaxHP))
                continue;

            var valCurrent = CurrentRatio(p);
            var valPredicted = p.PredictedHPRatio;

            if (p.Slot >= PartyState.MaxPartySize)
            {
                Lowest(valCurrent, p.Slot, ref minNPCCur, ref minNPCSlotCur);
                Lowest(valPredicted, p.Slot, ref minNPCPred, ref minNPCSlotPred);
                continue;
            }

            count++;

            Lowest(valCurrent, p.Slot, ref minCur, ref minSlotCur);
            var deltaCur = valCurrent - meanCur;
            meanCur += deltaCur / count;
            var deltaCur2 = valCurrent - meanCur;
            meanCur2 += deltaCur * deltaCur2;

            Lowest(valPredicted, p.Slot, ref minPred, ref minSlotPred);
            var deltaPred = valPredicted - meanPred;
            meanPred += deltaPred / count;
            var deltaPred2 = valPredicted - meanPred;
            meanPred2 += deltaPred * deltaPred2;
        }

        var variancePred = meanPred2 / count;
        var varianceCur = meanCur2 / count;
        return new PartyHealthState()
        {
            LowestHPSlotCurrent = minSlotCur,
            LowestHPSlotPredicted = minSlotPred,
            AvgCurrent = meanCur,
            AvgPredicted = meanPred,
            StdDevCurrent = MathF.Sqrt(varianceCur),
            StdDevPredicted = MathF.Sqrt(variancePred),
            Count = count,
            LowestNPCSlotCurrent = minNPCSlotCur,
            LowestNPCSlotPredicted = minNPCSlotPred
        };

        static void Lowest(float val, int slot, ref float min, ref int minSlot)
        {
            if (val < min)
            {
                min = val;
                minSlot = slot;
            }
        }
    }

    private static float CurrentRatio(PartyMemberState p) => p.DoomRemaining > 0 ? 0.01f : p.CurrentHPRatio;

    private (Actor Target, PartyMemberState State)? BestSTTarget(bool partyQualifies, int partySlot, int npcSlot, Func<PartyMemberState, float> ratio)
    {
        var slot = partyQualifies ? partySlot : -1;
        if (npcSlot >= 0 && (slot < 0 || ratio(PartyMemberStates[npcSlot]) < ratio(PartyMemberStates[slot])))
            slot = npcSlot;
        return slot >= 0 ? (World.Party[slot]!, PartyMemberStates[slot]) : null;
    }

    private PartyHealthState CalcPartyHealthInArea(WPos center, float radius) => CalculatePartyHealthState(act => act.Position.InCircle(center, radius));

    public (Actor Target, PartyMemberState State)? BestSTHealTarget => BestSTTarget(PartyHealth.StdDevCurrent > AOEBreakpointHPVariance || PartyHealth.Count == 1, PartyHealth.LowestHPSlotCurrent, PartyHealth.LowestNPCSlotCurrent, CurrentRatio);

    public (Actor Target, PartyMemberState State)? BestSTHealTargetPredicted => BestSTTarget(PartyHealth.StdDevPredicted > AOEBreakpointHPVariance || PartyHealth.Count == 1, PartyHealth.LowestHPSlotPredicted, PartyHealth.LowestNPCSlotPredicted, p => p.PredictedHPRatio);

    public bool ShouldHealInArea(WPos center, float radius, float hpThreshold)
    {
        var st = CalcPartyHealthInArea(center, radius);
        return st.Count > 1 && st.StdDevCurrent <= AOEBreakpointHPVariance && st.AvgCurrent <= hpThreshold;
    }

    public bool PredictShouldHealInArea(WPos center, float radius, float hpThreshold)
    {
        var st = CalcPartyHealthInArea(center, radius);
        return st.Count > 1 && st.StdDevPredicted <= AOEBreakpointHPVariance && st.AvgPredicted <= hpThreshold;
    }

    public void Update(AIHints Hints)
    {
        // copied from veyn's HealerActions in EW bossmod - i am a thief
        BitMask esunas = new();
        foreach (var caster in World.Party.WithoutSlot(excludeAlliance: true).Where(a => a.CastInfo?.IsSpell(WHM.AID.Esuna) == true))
            esunas.Set(World.Party.FindSlot(caster.CastInfo!.TargetID));

        _haveRealPartyMembers = false;

        _trackedActors.Reset();

        for (var i = 0; i < PartyState.MaxAllies; i++)
        {
            var shouldSkip = false;
            if (i >= PartyState.MaxPartySize)
            {
                // if we are running content with normal party, either duty support or human players, NPC allies should be ignored entirely
                if (_haveRealPartyMembers)
                    shouldSkip = true;

                // otherwise alliance should be skipped since healing actions generally can't target them
                if (i < PartyState.MaxAllianceSize)
                    shouldSkip = true;
            }

            var actor = World.Party[i];
            if (i > 0)
                _haveRealPartyMembers |= actor?.Type == ActorType.Player;

            if (actor == null || actor.IsDead || actor.HPMP.MaxHP == 0 || actor.FateID > 0 || shouldSkip)
            {
                PartyMemberStates[i] = new() { Slot = i };
                continue;
            }

            _trackedActors[i] = true;

            ref var state = ref PartyMemberStates[i];
            state.Slot = i;
            state.PredictedHP = actor.PendingHPRaw;
            state.PredictedHPMissing = (int)actor.HPMP.MaxHP - actor.PendingHPRaw;
            state.PredictedHPRatio = actor.PendingHPRatio;
            // include pending heals, but not pending damage - used for stuff like essential dignity, where the actor's actual HP ratio is important
            state.CurrentHPRatio = MathF.Max(actor.HPRatio, actor.PendingHPRatio);
            state.AttackerStrength = 0;
            state.EsunableStatusRemaining = 0;
            state.DoomRemaining = 0;
            var dl = Hints.DoomDeadline(i);
            if (dl < DateTime.MaxValue)
                state.DoomRemaining = (float)(dl - World.CurrentTime).TotalSeconds;
            state.NoHealStatusRemaining = 0;
            var canEsuna = actor.IsTargetable && !esunas[i];
            foreach (var s in actor.Statuses)
            {
                if (canEsuna && Utils.StatusIsRemovable(s.ID))
                    state.EsunableStatusRemaining = Math.Min(StatusDuration(s.ExpireAt), state.EsunableStatusRemaining);

                if (NoHealStatuses.Contains(s.ID))
                    state.NoHealStatusRemaining = StatusDuration(s.ExpireAt);

                if (DoomStatuses.Contains(s.ID))
                    state.DoomRemaining = Math.Min(state.DoomRemaining, StatusDuration(s.ExpireAt));
            }

            if (actor.InCombat)
                state.LastCombat = World.CurrentTime;

            var pos = actor.Position.ToVec2();
            if (state.AveragePosition == default)
                state.AveragePosition = pos;
            else
            {
                state.AveragePosition -= state.AveragePosition * World.Frame.Duration;
                state.AveragePosition += pos * World.Frame.Duration;
            }
            state.MoveDelta = (state.AveragePosition - pos).Length();
        }

        foreach (var enemy in Hints.PotentialTargets)
        {
            var targetSlot = World.Party.FindSlot(enemy.Actor.TargetID);
            if (_trackedActors[targetSlot])
            {
                ref var state = ref PartyMemberStates[targetSlot];
                state.AttackerStrength += enemy.AttackStrength;
                if (state.PredictedHPRatio < 0.99f)
                    state.PredictedHPRatio -= enemy.AttackStrength;
            }
        }

        foreach (var predicted in Hints.PredictedDamage)
            foreach (var bit in predicted.Players.SetBits())
                PartyMemberStates[bit].PredictedHPRatio -= 0.30f;

        PartyHealth = CalculatePartyHealthState(_ => true);
    }
}
