using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

namespace BossMod.Shadowbringers.Ultimate.TEA;

class P3TrueHeart(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (hints.FindEnemy(Module.Enemies(OID.TrueHeart).FirstOrDefault()) is { } th)
        {
            th.Priority = AIHints.Enemy.PriorityPointless;
            th.ShouldBeTargeted = true;
        }
    }
}

class P3AlexInvincibility(BossModule module) : Components.InvincibleStatus(module, (uint)SID.Invincibility);

class P3EnragePriority(BossModule module) : BossComponent(module)
{
    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        foreach (var target in hints.PotentialTargets)
        {
            switch ((OID)target.Actor.OID)
            {
                case OID.CruiseChaser:
                    target.Priority = 1;
                    target.ShouldBeTargeted = true; // kill CC first, but we should hit BJ with cleaves when possible
                    target.CanMove = false;
                    break;
                case OID.BruteJustice:
                    target.Priority = 1;
                    target.CanMove = false;
                    break;
            }
        }
    }
}

class P3JWave(BossModule module) : Components.CastCounter(module, AID.JWave)
{
    DateTime _nextActivation;
    public bool Ended { get; private set; }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_nextActivation != default)
            hints.Add("Raidwide");
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.JStorm:
                _nextActivation = WorldState.FutureTime(5);
                break;
            case AID.JWave:
                NumCasts++;
                if (!Ended)
                    _nextActivation = WorldState.FutureTime(3.1f);
                break;
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_nextActivation != default)
            hints.AddPredictedDamage(new(0xff), _nextActivation);
    }

    public override void Update()
    {
        if (((TEA)Module).BruteJustice()?.HPMP.CurHP == 1)
        {
            Ended = true;
            _nextActivation = default;
        }
    }
}
