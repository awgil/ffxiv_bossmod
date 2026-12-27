namespace BossMod.ReplayVisualization;

[ConfigDisplay(Name = "Replay viewer", Parent = typeof(ReplayManagementConfig))]
public class ReplayViewerConfig : ConfigNode
{
    [PropertyDisplay("Show player deaths on the timeline", tooltip: "Mark every player death on the replay timeline. Click a marker to jump to just before it.")]
    public bool ShowDeaths = false;

    public enum DeathFilter
    {
        [PropertyDisplay("Everyone")]
        Everyone,
        [PropertyDisplay("Party only")]
        Party,
        [PropertyDisplay("Just me")]
        Me,
    }

    [PropertyDisplay("Whose deaths to show", depends: nameof(ShowDeaths), tooltip: "Party and you are taken from the party at the current replay time.")]
    public DeathFilter ShowDeathsOf = DeathFilter.Everyone;

    [PropertyDisplay("Cast log: highlight actions active now", tooltip: "In the cast log's action list, show actions being cast right now or cast within 'Show for' seconds in white, the rest of the pull in grey")]
    public bool HighlightActiveActions = true;

    [PropertyDisplay("Show AI zones on the arena", tooltip: "Forbidden and goal zones of the POV player's AI, with the component that added each")]
    public bool ShowAIZones = false;

    [PropertyDisplay("Show movement trail")]
    public bool ShowTrail = false;

    [PropertyDisplay("Movement trail length (seconds)", depends: nameof(ShowTrail))]
    [PropertySlider(1, 120)]
    public float TrailSeconds = 10;

    [PropertyDisplay("Group actors with the same name in the tooltip", tooltip: "With 'Draw all actors' on, list actors under the cursor that share an OID and name as one line with a count")]
    public bool GroupHoveredActors = true;

    [PropertyDisplay("Magnifier", tooltip: "With 'Draw all actors' on, zoom in on the actors around the cursor and count the ones standing on the same spot")]
    public bool ShowMagnifier = false;

    [PropertyDisplay("Arena scale", tooltip: "Scale of the arena in the replay viewer, separate from the radar window's scale")]
    [PropertySlider(0.25f, 4, Logarithmic = true)]
    public float ArenaScale = 1;
}
