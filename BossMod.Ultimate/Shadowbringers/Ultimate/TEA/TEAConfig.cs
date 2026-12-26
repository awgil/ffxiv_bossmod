namespace BossMod.Shadowbringers.Ultimate.TEA;

public class GroupAssignmentFourUnique : GroupAssignment
{
    public static GroupAssignmentFourUnique Default()
    {
        var r = new GroupAssignmentFourUnique();
        r[PartyRolesConfig.Assignment.M1] = 3;
        r[PartyRolesConfig.Assignment.M2] = 2;
        r[PartyRolesConfig.Assignment.R1] = 1;
        r[PartyRolesConfig.Assignment.R2] = 0;
        r[PartyRolesConfig.Assignment.MT] = r[PartyRolesConfig.Assignment.OT] = r[PartyRolesConfig.Assignment.H1] = r[PartyRolesConfig.Assignment.H2] = 4;
        return r;
    }

    public override bool Validate()
    {
        var assigned = new int[5];

        for (var i = 0; i < (int)PartyRolesConfig.Assignment.Unassigned; i++)
        {
            if (Assignments[i] >= 0)
                assigned[Assignments[i]]++;
        }

        // TODO: implement doll skip, i don't know what people do with dolls there
        //if (assigned.Sum() == 0)
        //    return true;

        return assigned.Take(4).All(i => i == 1);
    }
}

public class GroupAssignmentSixUnique : GroupAssignment
{
    public static GroupAssignmentSixUnique Default()
    {
        var r = new GroupAssignmentSixUnique();
        r[PartyRolesConfig.Assignment.H1] = 0;
        r[PartyRolesConfig.Assignment.M1] = 1;
        r[PartyRolesConfig.Assignment.M2] = 2;
        r[PartyRolesConfig.Assignment.R1] = 3;
        r[PartyRolesConfig.Assignment.R2] = 4;
        r[PartyRolesConfig.Assignment.H2] = 5;
        r[PartyRolesConfig.Assignment.MT] = r[PartyRolesConfig.Assignment.OT] = 6;
        return r;
    }

    public override bool Validate()
    {
        var assigned = new int[7];

        for (var i = 0; i < (int)PartyRolesConfig.Assignment.Unassigned; i++)
        {
            if (Assignments[i] >= 0)
                assigned[Assignments[i]]++;
        }

        // TODO: implement doll skip, i don't know what people do with dolls there
        //if (assigned.Sum() == 0)
        //    return true;

        return assigned.Take(6).All(i => i == 1);
    }
}

[ConfigDisplay(Order = 0x200, Parent = typeof(ShadowbringersConfig))]
public class TEAConfig() : ConfigNode()
{
    [PropertyDisplay("P1: Doll assignments (middle tornado = relative south)")]
    [GroupDetails(["NW", "NE", "SE", "SW", "Ignore"])]
    [GroupPreset("NA standard", [4, 4, 4, 4, 3, 2, 1, 0])]
    //[GroupPreset("Ignore dolls", [4, 4, 4, 4, 4, 4, 4, 4])]
    public GroupAssignmentFourUnique P1DollAssignments = GroupAssignmentFourUnique.Default();

    [PropertyDisplay("P1: Mark other players' dolls as forbidden", tooltip: "Requires a valid configuration for 'Doll assignments' (the text must not be yellow).\n\nVBM autorot will not use actions on forbidden targets, and will also prevent you from doing so manually if you have 'Use custom queueing' enabled in the Action Tweaks settings.\n\nIf necessary, you can use actions on forbidden targets by pressing the action twice quickly.")]
    public bool P1DollPullSafety = true;

    public enum P2Intermission
    {
        [PropertyDisplay("Don't show any hints")]
        None,

        [PropertyDisplay("Always show W->NE hints")]
        AlwaysFirst,

        [PropertyDisplay("W->NE for 1/2/5/6, E->SW for 3/4/7/8")]
        FirstForOddPairs,
    }

    [PropertyDisplay("Intermission: safespot hints")]
    public P2Intermission P2IntermissionHints = P2Intermission.FirstForOddPairs;

    [PropertyDisplay("P2: nisi pair assignments")]
    [GroupDetails(["Pair 1", "Pair 2", "Pair 3", "Pair 4"])]
    [GroupPreset("Melee together", [0, 1, 2, 3, 0, 1, 2, 3])]
    [GroupPreset("DD CCW", [0, 2, 1, 3, 1, 0, 2, 3])]
    public GroupAssignmentDDSupportPairs P2NisiPairs = GroupAssignmentDDSupportPairs.DefaultMeleeTogether();

    static GroupAssignmentFourUnique DefaultFeeds()
    {
        var r = new GroupAssignmentFourUnique();
        r[PartyRolesConfig.Assignment.M1] = 0;
        r[PartyRolesConfig.Assignment.M2] = 1;
        r[PartyRolesConfig.Assignment.R1] = 2;
        r[PartyRolesConfig.Assignment.R2] = 3;
        r[PartyRolesConfig.Assignment.MT] = r[PartyRolesConfig.Assignment.OT] = r[PartyRolesConfig.Assignment.H1] = r[PartyRolesConfig.Assignment.H2] = 4;
        return r;
    }

    [SectionStart("AI-only settings")]
    [PropertyDisplay("P1: Jagd Doll feed order")]
    [GroupDetails(["1", "2", "3", "4", "-"])]
    [GroupPreset("NA standard (melee -> ranged)", [4, 4, 4, 4, 0, 1, 2, 3])]
    public GroupAssignmentFourUnique P1DollFeedOrder = DefaultFeeds();

    // default prio has melees first since they have full freedom of movement, followed by casters, then R1
    [PropertyDisplay("P2: Movement priority while Nisi is active", tooltip: "Lower number = higher priority. Players with a lower priority will wait for allies with a higher priority to move into position first to prevent accidental passes.")]
    [GroupDetails(["Max", "2", "3", "4", "5", "6", "7", "Min"])]
    [GroupPreset("TM -> HR", [0, 1, 5, 4, 2, 3, 7, 6])]
    public GroupAssignmentUnique P2NisiMovementPriority = new() { Assignments = [0, 1, 5, 4, 2, 3, 7, 6] };

    [PropertyDisplay("P2: Compressed Water target is always maximum priority")]
    public bool P2NisiWaterMax = true;
    [PropertyDisplay("P2: Compressed Lightning target is always minimum priority")]
    public bool P2NisiLightningMin = true;

    [PropertyDisplay("P2: Enumeration assignments")]
    [GroupDetails(["L1", "L2", "L3", "R1", "R2", "R3", "-"])]
    [GroupPreset("H1 + melees left, H2 + ranged right, M2/R1 flex", [6, 6, 0, 5, 1, 2, 3, 4])]
    public GroupAssignmentSixUnique P2EnumerationPriority = GroupAssignmentSixUnique.Default();

    [PropertyDisplay("P2: Minefield soaker")]
    public PartyRolesConfig.Assignment P2MineSoaker = PartyRolesConfig.Assignment.OT;
}
