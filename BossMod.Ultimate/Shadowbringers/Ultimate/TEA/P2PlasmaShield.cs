namespace BossMod.Shadowbringers.Ultimate.TEA;

class P2PlasmaShield(BossModule module) : Components.DirectionalParry(module, (uint)OID.PlasmaShield, AIHints.Enemy.PriorityInvincible)
{
    public override void OnActorCreated(Actor actor)
    {
        if ((OID)actor.OID == OID.PlasmaShield)
            PredictParrySide(actor.InstanceID, Side.Left | Side.Right | Side.Back);
    }

    protected override int GetNormalPriority(int slot, Actor player, Actor target) => player.Class.GetRole() is Role.Ranged or Role.Healer || ((TEA)Module).CruiseChaser()?.TargetID == player.InstanceID ? 1 : 0;

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        base.AddAIHints(slot, actor, assignment, hints);

        foreach (var a in hints.Enemies.Where(e => e?.Actor.OID == (uint)OID.PlasmaShield))
            a!.ForbidDOTs = true;
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        base.DrawArenaForeground(pcSlot, pc);

        Arena.Actors(Module.Enemies(OID.PlasmaShield), ArenaColor.Enemy);
    }
}

class P2CCInvincible(BossModule module) : Components.InvincibleStatus(module, (uint)SID.Invincibility);
