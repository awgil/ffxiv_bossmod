namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2CompressedWaterLightning(BossModule module) : Components.StrictStackSpread(module)
{
    // we want to show hints shortly before next resolve
    public bool ResolveImminent
    {
        get;
        set
        {
            field = value;
            if (value)
                AssignStacks();
        }
    }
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
        if (target.FindStatus(SID.CompressedWater) != null)
        {
            // water 1: D marker
            if (NumWaters == 0)
                return (new(86.25f, 100), 0);

            // water 2: B marker
            if (NumWaters == 1)
                return (new(113.75f, 91.75f), 0);
        }

        if (target.FindStatus(SID.CompressedLightning) != null)
        {
            // lightning 1: west of MT (this makes melee positioning slightly easier)
            if (NumLightnings == 0)
                return (new(95, 87), 0);

            // lightning 2: MT on A
            if (NumLightnings == 1)
                return (new(100, 86.25f), 0);
        }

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
                Stacks.Add(new(actor, 8, 3, 6, status.ExpireAt));
                break;
            case SID.CompressedLightning:
                Stacks.Add(new(actor, 8, 2, 2, status.ExpireAt));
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
                Stacks.RemoveAll(s => s.MaxSize == 6);
                ResolveImminent = false; // auto disable on resolve
                NumWaters++;
                break;
            case AID.CrashingThunder:
                Stacks.RemoveAll(s => s.MaxSize == 2);
                ResolveImminent = false; // auto disable on resolve
                NumLightnings++;
                break;
        }
    }

    void AssignStacks()
    {
        foreach (ref var stack in Stacks.AsSpan())
        {
            var allowed = BitMask.Build(Raid.FindSlot(stack.Target.InstanceID));

            if (stack.Target.FindStatus(SID.CompressedLightning) != null)
            {
                if (NumLightnings == 0)
                {
                    allowed.Set(Array.IndexOf(AssignmentsPerSlot, PartyRolesConfig.Assignment.MT));
                }

                if (NumLightnings == 1)
                    allowed |= Raid.WithSlot(true).WhereSlot(s => AssignmentsPerSlot[s].GetRole() is Role.Healer).WhereActor(a => a.FindStatus(SID.WaterResistanceDownP2) != null).Mask();
            }
            else
                // TODO: on water 2, melees should be allowed to soak
                allowed |= Raid.WithSlot(true).WhereSlot(s => AssignmentsPerSlot[s].GetRole() is Role.Healer or Role.Ranged).Mask();

            stack.ForbiddenPlayers = ~allowed;
        }
    }
}
