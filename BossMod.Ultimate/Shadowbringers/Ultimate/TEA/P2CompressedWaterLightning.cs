namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2CompressedWaterLightning(BossModule module) : Components.StrictStackSpread(module)
{
    public bool ResolveImminent; // we want to show hints shortly before next resolve
    private BitMask _forbiddenWater;
    private BitMask _forbiddenLightning;
    int NumWaters;
    int NumLightnings;

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (ResolveImminent)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (ResolveImminent)
            base.AddAIHints(slot, actor, assignment, hints);
    }

    public override (WPos, float)? GetStackDestination(int order, Actor target)
    {
        if (target.FindStatus(SID.CompressedWater) != null && NumWaters == 0)
            return (Arena.Center - new WDir(10, 0), 0);

        if (target.FindStatus(SID.CompressedLightning) != null && NumLightnings == 0)
            return (Arena.Center + new WDir(5, -16), 0);

        return null;
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => ResolveImminent ? base.CalcPriority(pcSlot, pc, playerSlot, player, ref customColor) : PlayerPriority.Irrelevant;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (ResolveImminent)
            base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnStatusGain(Actor actor, in ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.CompressedWater:
                if (NumWaters == 0)
                {
                    _forbiddenWater = new(0xFF);
                    _forbiddenWater.Clear(Raid.FindSlot(actor.InstanceID));
                    foreach (var (slot, assignment) in AssignmentsPerSlot.Index())
                    {
                        if (assignment is PartyRolesConfig.Assignment.H1 or PartyRolesConfig.Assignment.H2 or PartyRolesConfig.Assignment.R1 or PartyRolesConfig.Assignment.R2)
                            _forbiddenWater.Clear(slot);
                    }
                }
                Stacks.Add(new(actor, 8, 3, 6, status.ExpireAt, _forbiddenWater));
                _forbiddenWater.Reset();
                break;
            case SID.CompressedLightning:
                if (NumLightnings == 0)
                {
                    _forbiddenLightning = new(0xFF);
                    _forbiddenLightning.Clear(Raid.FindSlot(actor.InstanceID));
                    _forbiddenLightning.Clear(Array.IndexOf(AssignmentsPerSlot, PartyRolesConfig.Assignment.MT));
                }
                Stacks.Add(new(actor, 8, 2, 2, status.ExpireAt, _forbiddenLightning));
                _forbiddenLightning.Reset();
                break;
        }
    }

    // note: typical sequence is 'compressed' status loss > 'crashing' spells > 'resistance down' status gain > 'compressed' status gain
    // because of that, cast is the best point to remove previous stacks
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.CrashingWave:
                Stacks.RemoveAll(s => CheckAndRecord(s, 6, ref _forbiddenWater));
                ResolveImminent = false; // auto disable on resolve
                NumWaters++;
                break;
            case AID.CrashingThunder:
                Stacks.RemoveAll(s => CheckAndRecord(s, 2, ref _forbiddenLightning));
                ResolveImminent = false; // auto disable on resolve
                NumLightnings++;
                break;
        }
    }

    private bool CheckAndRecord(Stack s, int maxSize, ref BitMask mask)
    {
        if (s.MaxSize != maxSize)
            return false;
        mask.Set(Raid.FindSlot(s.Target.InstanceID));
        return true;
    }
}
