namespace BossMod.Shadowbringers.Ultimate.TEA;

class P1HandOfPain(BossModule module) : Components.CastCounter(module, AID.HandOfPain)
{
    public override void AddGlobalHints(GlobalHints hints)
    {
        var boss = Module.Enemies(OID.BossP1).FirstOrDefault();
        var hand = Module.Enemies(OID.LiquidHand).FirstOrDefault();
        if (boss != null && hand != null)
        {
            var diff = (int)(hand.HPMP.CurHP - boss.HPMP.CurHP) * 100.0f / boss.HPMP.MaxHP;
            hints.Add($"Hand HP: {(diff > 0 ? "+" : "")}{diff:f1}%");
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (actor.Role is not (Role.Melee or Role.Tank))
        {
            var boss = Module.PrimaryActor;
            if (Module.Enemies(OID.LiquidHand).FirstOrDefault() is not { } hand)
                return;

            var prio = boss.HPRatio > hand.HPRatio ? boss : hand;

            hints.FindEnemy(prio)?.ShouldBeTargeted = true;
        }
    }
}
