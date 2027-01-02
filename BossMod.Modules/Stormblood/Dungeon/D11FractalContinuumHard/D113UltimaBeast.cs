namespace BossMod.Stormblood.Dungeon.D11FractalContinuumHard.D113UltimaBeast;

public enum OID : uint
{
    Boss = 0x20C8, // R8.120, x1
    FlareStar = 0x20C9, // R0.500, x0 (spawn during fight)
    MagmaPuddle = 0x1EA8BB, // R0.500, x0 (spawn during fight), EventObj type
    Helper = 0x18D6 // R0.500, x42, Helper type
}

public enum AID : uint
{
    AutoAttack = 870, // Boss->player, no cast, single-target
    DeathSpin1 = 10157, // Boss->self, 6.0s cast, range 13 circle
    DeathSpin2 = 10158, // Boss->self, 6.0s cast, range 13 circle
    AetherBend1 = 10159, // Boss->self, 6.0s cast, range 8-30 donut
    AetherBend2 = 10160, // Boss->self, 6.0s cast, range 8-30 donut
    ForbornBeast = 10161, // Boss->self, 3.0s cast, single-target
    DemiUltima = 10162, // Boss->self, 6.0s cast, range 40 circle
    DemiUltimaEnrage = 10163, // Boss->self, 40.0s cast, range 40 circle
    AllaganFlareVisual = 10164, // Boss->self, 3.0s cast, single-target
    AllaganGravityVisual = 10165, // Boss->self, 5.5s cast, single-target
    FlareStarVisual = 10166, // Boss->self, 2.0s cast, single-target
    LightPillarVisual = 10167, // Boss->self, 3.0s cast, single-target
    AllaganFlare = 10168, // Helper->players, 5.0s cast, range 80 circle, falloff
    AllaganGravity = 10169, // Helper->location, no cast, range 6 circle
    LightPillarFirst = 10170, // Helper->self, 2.2s cast, range 3 circle
    LightPillarSpoke = 10171, // Helper->self, 2.2s cast, range 3 circle
    LightPillarRest = 10172, // Helper->self, no cast, range 3 circle
    FlareStar = 10173 // FlareStar->self, 7.0s cast, range 40+R circle, falloff
}

public enum IconID : uint
{
    AllaganGravity = 28, // player
    AllaganFlare = 87 // player
}

class DeathSpin(BossModule module) : Components.GroupedAOEs(module, [AID.DeathSpin1, AID.DeathSpin2], new AOEShapeCircle(13));
class AetherBend(BossModule module) : Components.GroupedAOEs(module, [AID.AetherBend1, AID.AetherBend2], new AOEShapeDonut(8, 30));
class DemiUltima(BossModule module) : Components.RaidwideCast(module, AID.DemiUltima);
class DemiUltimaEnrage(BossModule module) : Components.CastHint(module, AID.DemiUltimaEnrage, "Enrage!", true);

class AllaganGravity(BossModule module) : Components.SpreadFromIcon(module, (uint)IconID.AllaganGravity, AID.AllaganGravity, 6, 6.4f)
{
    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action == SpreadAction)
        {
            Spreads.Clear();
            ++NumFinishedSpreads;
        }
    }
}

class AllaganFlare(BossModule module) : Components.BaitAwayCast(module, AID.AllaganFlare, new AOEShapeCircle(15), true);
class FlareStar(BossModule module) : Components.ProximityAOEs(module, AID.FlareStar, 20);
class MagmaPuddle(BossModule module) : Components.Voidzone(module, 10.5f, OID.MagmaPuddle);

// TODO: unverified, taken from Reborn
class LightPillar(BossModule module) : Components.Exaflare(module, 3)
{
    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        switch ((AID)spell.Action.ID)
        {
            case AID.LightPillarFirst:
                Lines.Add(new() { Next = caster.Position, NextExplosion = Module.CastFinishAt(spell), ExplosionsLeft = 1, MaxShownExplosions = 1 });
                break;
            case AID.LightPillarSpoke:
                var step = 4.5f * spell.Rotation.ToDirection();
                var explosions = 1;
                while ((caster.Position + explosions * step).InCircle(Module.Center, 18.2f))
                    ++explosions;
                Lines.Add(new() { Next = caster.Position, Advance = step, NextExplosion = Module.CastFinishAt(spell), TimeToMove = 1.03f, ExplosionsLeft = explosions, MaxShownExplosions = 3 });
                break;
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if ((AID)spell.Action.ID is AID.LightPillarFirst or AID.LightPillarSpoke or AID.LightPillarRest)
        {
            ++NumCasts;
            if (Lines.FirstOrDefault(l => l.Next.AlmostEqual(caster.Position, 1)) is { } line)
            {
                AdvanceLine(line, caster.Position);
                if (line.ExplosionsLeft == 0)
                    Lines.Remove(line);
            }
        }
    }
}

class D113UltimaBeastStates : StateMachineBuilder
{
    public D113UltimaBeastStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DeathSpin>()
            .ActivateOnEnter<AetherBend>()
            .ActivateOnEnter<DemiUltima>()
            .ActivateOnEnter<DemiUltimaEnrage>()
            .ActivateOnEnter<AllaganGravity>()
            .ActivateOnEnter<AllaganFlare>()
            .ActivateOnEnter<FlareStar>()
            .ActivateOnEnter<MagmaPuddle>()
            .ActivateOnEnter<LightPillar>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (LTS) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 285, NameID = 7058)]
public class D113UltimaBeast(ModuleInit init) : BossModule(init, new(0, 300), new ArenaBoundsCircle(19.5f));
