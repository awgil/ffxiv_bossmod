namespace BossMod.Heavensward.Raid.A6NBlaster;

public enum OID : uint
{
    Boss = 0x15CB, // R2.250, x1
    Helper = 0x15D3, // R0.500, x16, mixed types
    Actor1e8536 = 0x1E8536, // R2.000, x1, EventObj type
    Actor1e8f2f = 0x1E8F2F, // R0.500, x2 (spawn during fight), EventObj type
    Actor1e8fb8 = 0x1E8FB8, // R2.000, x4 (spawn during fight), EventObj type
    Actor1e9fcd = 0x1E9FCD, // R2.000, x1, EventObj type
    SteamBomb = 0x15CD, // R1.000, x0 (spawn during fight)
    BlasterMirage = 0x15CC, // R2.250, x0 (spawn during fight)
}

public enum AID : uint
{
    AutoAttack = 5897, // Boss->player, no cast, single-target
    BruteForce = 5898, // Boss->player, no cast, single-target
    MindBlast = 5899, // Boss->self, no cast, range 80+R circle
    BallisticMissile = 5620, // Boss->self, no cast, single-target
    Minefield = 5901, // Helper->location, 3.0s cast, range 5 circle
    Mirage = 5906, // BlasterMirage->location, no cast, range 5 circle
    Supercharge = 5907, // BlasterMirage->self, 5.0s cast, range 70+R width 5 rect
    Mine = 5902, // SteamBomb->self, no cast, range 12 circle
}

public enum IconID : uint
{
    Mirage = 8, // player->self
}

class Minefield(BossModule module) : Components.StandardAOEs(module, AID.Minefield, 5f);
class Supercharge(BossModule module) : Components.StandardAOEs(module, AID.Supercharge, new AOEShapeRect(72.3f, 2.5f));

class SteamBomb(BossModule module) : Components.Voidzone(module, 5f, OID.SteamBomb, a => a.IsDead);

class MindBlast(BossModule module) : Components.CastCounter(module, AID.MindBlast)
{
    private DateTime _next;

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.MindBlast)
        {
            ++NumCasts;
            _next = WorldState.FutureTime(20.5f);
        }
    }

    public override void AddGlobalHints(GlobalHints hints)
    {
        if (_next != default && _next < WorldState.FutureTime(4))
            hints.Add("Raidwide (Mind Blast)");
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_next != default && _next < WorldState.FutureTime(4))
            hints.AddPredictedDamage(Raid.WithSlot().Mask(), _next > WorldState.CurrentTime ? _next : WorldState.FutureTime(0.5f));
    }
}

class Mirage(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.Mirage, AID.Mirage, 5f, 5.1f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID == (uint)AID.Mirage)
            Spreads.Clear();
    }
}

class A6NBlasterStates : StateMachineBuilder
{
    public A6NBlasterStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<Minefield>()
            .ActivateOnEnter<SteamBomb>()
            .ActivateOnEnter<MindBlast>()
            .ActivateOnEnter<Supercharge>()
            .ActivateOnEnter<Mirage>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 137, NameID = 4699)]
public class A6NBlaster(ModuleInit init) : BossModule(init, new(0f, -120f), new ArenaBoundsCircle(19.5f));
