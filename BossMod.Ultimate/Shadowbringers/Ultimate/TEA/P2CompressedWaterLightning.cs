namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2CompressedWaterLightning : Components.GenericStackSpread
{
    public bool ResolveImminent; // we want to show hints shortly before next resolve

    private readonly DateTime[] _waterVuln = new DateTime[PartyState.MaxPartySize];
    private readonly int[] SlotsPerAssignment;

    public Actor? WaterTarget { get; private set; }
    public Actor? LightningTarget { get; private set; }

    int NumLightnings;
    bool TornadoSpawnPending;

    public P2CompressedWaterLightning(BossModule module) : base(module)
    {
        SlotsPerAssignment = [.. Service.Config.Get<PartyRolesConfig>().SlotsPerAssignment(Raid)];
        if (SlotsPerAssignment.Length == 0)
            SlotsPerAssignment = Utils.MakeArray(PartyState.MaxPartySize, -1);
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (ResolveImminent)
            base.AddHints(slot, actor, hints);
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (ResolveImminent)
            foreach (var stack in Stacks.Where(s => s.ForbiddenPlayers[slot] && s.Activation < WorldState.FutureTime(4)))
                hints.AddForbiddenZone(ShapeDistance.Circle(stack.Target.Position, stack.Radius), stack.Activation);

        if (actor == WaterTarget && TornadoSpawnPending)
            hints.ForcedMovement = new(0);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => ResolveImminent ? base.CalcPriority(pcSlot, pc, playerSlot, player, ref customColor) : PlayerPriority.Irrelevant;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (ResolveImminent)
            base.DrawArenaForeground(pcSlot, pc);
    }

    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.LiquidRage)
            TornadoSpawnPending = false;
    }

    public override void OnStatusGain(Actor actor, ActorStatus status)
    {
        switch ((SID)status.ID)
        {
            case SID.WaterResistanceDownP2:
                SetSlot(_waterVuln, actor, status.ExpireAt);
                UpdateMasks();
                break;
            case SID.CompressedWater:
                WaterTarget = actor;
                Stacks.Add(new(actor, 8, 3, 6, status.ExpireAt));
                UpdateMasks();
                break;
            case SID.CompressedLightning:
                LightningTarget = actor;
                Stacks.Add(new(actor, 8, 2, 2, status.ExpireAt));
                UpdateMasks();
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
                TornadoSpawnPending = true;
                Stacks.RemoveAll(s => s.MaxSize == 6);
                ResolveImminent = false; // auto disable on resolve
                break;
            case AID.CrashingThunder:
                NumLightnings++;
                Stacks.RemoveAll(s => s.MaxSize == 2);
                ResolveImminent = false; // auto disable on resolve
                break;
        }
    }

    void UpdateMasks()
    {
        foreach (ref var s in Stacks.AsSpan())
        {
            var activation = s.Activation;
            s.ForbiddenPlayers = ~BitMask.Build(Raid.FindSlot(s.Target.InstanceID));
            if (s.MaxSize == 2)
            {
                switch (NumLightnings)
                {
                    case 0:
                        s.ForbiddenPlayers.Clear(SlotsPerAssignment[(int)PartyRolesConfig.Assignment.MT]);
                        break;
                    case 1:
                        s.ForbiddenPlayers ^= _waterVuln.Index().Where(v => v.Item != default).Mask();
                        break;
                }
            }
            else
            {
                s.ForbiddenPlayers = _waterVuln.Index().Where(v => v.Item > activation).Mask();
                s.ForbiddenPlayers.Set(SlotsPerAssignment[(int)PartyRolesConfig.Assignment.MT]);
                s.ForbiddenPlayers.Set(SlotsPerAssignment[(int)PartyRolesConfig.Assignment.OT]);
                if (NumLightnings < 2)
                {
                    s.ForbiddenPlayers.Set(SlotsPerAssignment[(int)PartyRolesConfig.Assignment.M1]);
                    s.ForbiddenPlayers.Set(SlotsPerAssignment[(int)PartyRolesConfig.Assignment.M2]);
                }
            }
        }
    }
}
