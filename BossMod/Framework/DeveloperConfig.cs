namespace BossMod;

[ConfigDisplay(Name = "Developer settings", Order = 99, Group = "General")]
public sealed class DeveloperConfig : ConfigNode
{
    [PropertyDisplay("Allow pathfinding to drop off ledges", tooltip: "Only applies to small drops; larger ones are never considered")]
    public bool AllowLedgeDrops = true;

    [PropertyDisplay("Enable UAV mode on module activation")]
    public bool UavMode;

    public bool UavEnabled => Service.PluginInterface.IsDev && UavMode;

    public bool DebugWindowOpen;
}
