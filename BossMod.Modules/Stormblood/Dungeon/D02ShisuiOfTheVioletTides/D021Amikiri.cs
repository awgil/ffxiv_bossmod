namespace BossMod.Stormblood.Dungeon.D02ShisuiOfTheVioletTides.D021Amikiri;

public enum OID : uint
{
    Boss = 0x1B0C, // R4.5
    AmikiriLeg = 0x1B2A, // R4.5
    WaterVoidzone = 0x1E950D, // R0.5
    Kamikiri = 0x1B0D, // R2.5
    Helper = 0x18D6
}

public enum AID : uint
{
    AutoAttack = 872, // Boss/Kamikiri->player, no cast, single-target
    SharpStrike = 8050, // Boss/Kamikiri->player, no cast, single-target
    MucalGlob = 8051, // Boss->self, no cast, single-target
    MucalGlob2 = 8052, // Helper->player, no cast, single-target
    Shuck = 8053, // Boss->player, 30.0s cast, single-target
    DigestiveFluid = 8056, // Kamikiri->self, no cast, single-target
    Digest = 8057, // Helper->player, no cast, range 5 circle
    TriumphantRise = 8055, // Boss->self, no cast, single-target
}

public enum IconID : uint
{
    Bind = 1, // player
    DigestiveFluid = 14, // player
}

class DigestiveFluid(BossModule module) : Components.VoidzoneAtCastTarget(module, 5, AID.Digest, OID.WaterVoidzone, 0.7f, a => a.EventState == 7);

abstract class MarkerBait(BossModule module, IconID icon, AID aid, float radius) : Components.BaitAwayIcon(module, new AOEShapeCircle(radius), (uint)icon, aid, 5.8f, true)
{
    public override void Update() => CurrentBaits.RemoveAll(b => b.Activation.AddSeconds(1) < WorldState.CurrentTime);
}

class DigestiveFluidBait(BossModule module) : MarkerBait(module, IconID.DigestiveFluid, AID.Digest, 5);
class BindBait(BossModule module) : MarkerBait(module, IconID.Bind, AID.MucalGlob2, 3);
class AmikiriLeg(BossModule module) : Components.Adds(module, (uint)OID.AmikiriLeg, 2);
class Kamikiri(BossModule module) : Components.Adds(module, (uint)OID.Kamikiri, 1);

class D021AmikiriStates : StateMachineBuilder
{
    public D021AmikiriStates(BossModule module) : base(module)
    {
        TrivialPhase()
            .ActivateOnEnter<DigestiveFluid>()
            .ActivateOnEnter<DigestiveFluidBait>()
            .ActivateOnEnter<BindBait>()
            .ActivateOnEnter<AmikiriLeg>()
            .ActivateOnEnter<Kamikiri>();
    }
}

[ModuleInfo(Contributors = "The Combat Reborn Team (Malediktus) & Nonu", GroupType = BossModuleInfo.GroupType.CFC, GroupID = 235, NameID = 6237)]
public class D021Amikiri(ModuleInit init) : BossModule(init, ArenaCenter, arena)
{
    private static readonly WPos ArenaCenter = new(0, 69.221f);
    private static readonly ArenaBoundsCustom arena = new(19.5f, new PolygonClipper().Simplify(new(Enumerable.Range(0, 8).Select(i => (22.5f + i * (360f / 8)).Degrees().ToDirection() * (19.5f / MathF.Cos(MathF.PI / 8))))));
}
