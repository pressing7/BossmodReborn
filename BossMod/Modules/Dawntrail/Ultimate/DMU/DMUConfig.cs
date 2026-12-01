namespace BossMod.Dawntrail.Ultimate.DMU;

[ConfigDisplay(Order = 0x400, Parent = typeof(DawntrailConfig))]
public sealed class DMUConfig : ConfigNode
{
    [SectionStart("Strategy Settings")]
    [PropertyDisplay("P1 Graven Image 1 strategy")]
    public P1GravenImage1Strategy P1GravenImage1 = P1GravenImage1Strategy.GravenImage1LPDU;

    public enum P1GravenImage1Strategy
    {
        [PropertyDisplay("None")]
        GravenImage1None,

        [PropertyDisplay("LPDU / Kefka Bin (NA)")]
        GravenImage1LPDU,
    }

    [PropertyDisplay("P1 Wave Cannon conga priority", tooltip: "Conga order is West to East")]
    [GroupDetails(["1", "2", "3", "4", "5", "6", "7", "8"])]
    [GroupPreset("HHTTMMRR", [3, 2, 1, 0, 4, 5, 6, 7])]
    [GroupPreset("H2 H1 MT OT M1 M2 R1 R2", [2, 3, 1, 0, 4, 5, 6, 7])]
    public GroupAssignmentUnique P1WaveCannonAssignment = new() { Assignments = [3, 2, 1, 0, 4, 5, 6, 7] };

    [PropertyDisplay("P1 Wave Cannon safe spot hints", tooltip: "Will display roughly where to stand for your bait")]
    public bool P1WaveCannonHints = false;

    [PropertyDisplay("P1 Graven Image 1 knockback stand-spot hints", tooltip: "Displays the stand spot before knockback in addition to the destination")]
    public bool P1GravenImage1KnockbackAdditionalHints = false;

    public enum P1DoubleTroubleStrategy
    {
        [PropertyDisplay("None")]
        DoubleTroubleNone,

        [PropertyDisplay("LPDU")]
        DoubleTroubleLPDU,

        [PropertyDisplay("Kefka Bin (NA)")]
        DoubleTroubleKefkaBin
    }

    [PropertyDisplay("P1 DoubleTrouble strategy")]
    public P1DoubleTroubleStrategy P1DoubleTrouble = P1DoubleTroubleStrategy.DoubleTroubleLPDU;

    [PropertyDisplay("P1 DoubleTrouble Knockback safe spot hints", tooltip: "Will display roughly where to stand for the stack, but you may still need to adjust")]
    public bool P1DoubleTroubleKnockbackHints = false;

    public enum P1GravenImage2Strategy
    {
        [PropertyDisplay("None")]
        GravenImage2None,

        [PropertyDisplay("LPDU - Uptime Graven Image 2")]
        GravenImage2LPDUUptime,

        [PropertyDisplay("Kefka Bin (NA)")]
        GravenImage2KefkaBin,
    }

    [PropertyDisplay("P1 Graven Image 2 strategy")]
    public P1GravenImage2Strategy P1GravenImage2 = P1GravenImage2Strategy.GravenImage2LPDUUptime;

    public enum P1TeleTrouncingStrategy
    {
        [PropertyDisplay("None")]
        TeleTrouncingNone,

        [PropertyDisplay("Modified Xolo")]
        Modified_Xolo,

        [PropertyDisplay("Freaky arrow CW box (Merry Go Round)")]
        Freaky_Arrow,
    }

    [PropertyDisplay("P1 TeleTrouncing strategy")]
    public P1TeleTrouncingStrategy P1TeleTrouncing = P1TeleTrouncingStrategy.Freaky_Arrow;

    [PropertyDisplay("P1 TeleTrouncing Static Spots")]
    public bool P1TeleTrouncingStaticSpots = true;

    [PropertyDisplay("P1 Graven Image 3 strategy")]
    public P1GravenImage3Strategy P1GravenImage3 = P1GravenImage3Strategy.GravenImage3LPDU;

    public enum P1GravenImage3Strategy
    {
        [PropertyDisplay("None")]
        GravenImage3None,

        [PropertyDisplay("LPDU")]
        GravenImage3LPDU,

        [PropertyDisplay("Kefka Bin (NA)")]
        GravenImage3KefkaBin,
    }

    // Keep the Korean branch's serialized values; upstream inserted None before these entries.
    public enum P2ForsakenStrategy
    {
        [PropertyDisplay("None")]
        ForsakenNone = 3,

        [PropertyDisplay("EU meow braindead strategy using markerless")]
        Meow_Markerless = 0,

        [PropertyDisplay("EU meow braindead strategy using DN ZENITH markers")]
        Meow_DN_ZENITH_Markers = 1,

        [PropertyDisplay("Korean (Kroxy-based)")]
        Kroxy_Rinon_Melee_Flex = 2,
    }

    [PropertyDisplay("P2 Forsaken strategy")]
    public P2ForsakenStrategy P2Forsaken = P2ForsakenStrategy.Meow_Markerless;

    [PropertyDisplay("P3 Decisive Battle swap tanks", tooltip: "Swap tanks so OT goes Chaos and MT goes Exdeath")]
    public bool P3DecisiveBattleSwapTanks = false;

    public enum P3StompAMoleStrategy
    {
        [PropertyDisplay("None")]
        StompAMoleNone,

        [PropertyDisplay("Kefka Bin (NA) - G1 Left / G2 Right")]
        KefkaBinSplit,

        [PropertyDisplay("LPDU (EU) - Tanks+Melee Left / Healer+Ranged Right")]
        LPDURole,
    }

    [PropertyDisplay("P3 Stomp-a-Mole tower strategy")]
    public P3StompAMoleStrategy P3StompAMole = P3StompAMoleStrategy.KefkaBinSplit;

    [PropertyDisplay("P4 Kefka Says hints")]
    public bool P4KefkaSaysHints = true;

    [SectionStart("AI Settings")]
    [PropertyDisplay("P1 RevoltingRuinIII always around true north?", tooltip: "Used by AI and tankbuster hints")]
    public bool P1RevoltingRuinIIIAlwaysAroundTrueNorth = true;

    [PropertyDisplay("P1 RevoltingRuinIII 1st bait", tooltip: "Tank assigned to bait the opening Revolting Ruin III")]
    [PropertyCombo("MT", "OT")]
    public bool P1RevoltingRuinIIIBait1OT = false;

    [PropertyDisplay("P1 HyperDrive always around true north?", tooltip: "Used by AI and tankbuster hints")]
    public bool P1HyperDriveAlwaysAroundTrueNorth = true;

    [PropertyDisplay("P1 HyperDrive 1st bait", tooltip: "Tank assigned to bait the first Hyperdrive")]
    [PropertyCombo("MT", "OT")]
    public bool P1HyperDriveBait1OT = false;

    [PropertyDisplay("P1 HyperDrive 2nd bait", tooltip: "Tank assigned to bait the second Hyperdrive")]
    [PropertyCombo("MT", "OT")]
    public bool P1HyperDriveBait2OT = false;
}
