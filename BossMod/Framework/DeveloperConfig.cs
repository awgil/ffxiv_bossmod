namespace BossMod;

[ConfigDisplay(Name = "Developer settings", Order = 99, Group = "General")]
public sealed class DeveloperConfig : ConfigNode
{
    [PropertyDisplay("Obstacle maps: source path", tooltip: "Should be <repo root>/BossMod/Pathfinding/ObstacleMaps")]
    public string MapSourcePath = "";

    [PropertyDisplay("Obstacle map auto-generation")]
    public bool AutoBitmaps = true;

    [PropertyDisplay("Use floor heights from MappingTheRealm instead of obstacle maps")]
    public bool UseFloorGrids;

    [PropertyDisplay("Floor heights: allow pathfinding to drop off ledges", tooltip: "Only applies to small drops; larger ones are never considered")]
    public bool AllowLedgeDrops = true;

    [PropertyDisplay("Enable UAV mode on module activation")]
    public bool UavMode;

    public bool UavEnabled => Service.PluginInterface.IsDev && UavMode;

    public bool DebugWindowOpen;
}
