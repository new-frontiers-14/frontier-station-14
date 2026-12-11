namespace Content.Shared._NF.River.Components;

[RegisterComponent]
public sealed partial class NFRiverConfigComponent : Component
{
    /* General */

    /// <summary>
    /// Defines whether Space Rivers should be used in the Round. When this is false, it avoids running most of the code. There will still be some minor leftovers
    /// such as the options still displaying options related to Rivers, but rivers will not generate or process.
    /// </summary>
    [DataField]
    public bool UseSpaceRivers = true;

    /// <summary>
    /// In River Generation, this defines how long each river segment should be approximately. Longer segments mean less variation, but also less performance impact.
    /// Longer river segments can lead to the code considering objects too close, which can sometimes lead to generation steps being skipped or not performed.
    /// </summary>
    [DataField]
    public float RiverSegmentLength = 250f;

    /// <summary>
    /// The yaml ID of the well prototype you wish to use for river nodes.
    /// </summary>
    [DataField]
    public string RiverNodeType = "SpaceRiverNode";

    /* Arterial River Generation */

    /// <summary>
    /// In Arterial River Generation, defines the angles in degrees beyond which arterial rivers cannot normally generate between two wells.
    /// 0d is a straight line to the other Well.
    /// Cannot go beyond 89d to avoid infinite bounds, and cannot be negative.
    /// </summary>
    [DataField]
    public double ArterialRiverPairMaxBoundingAngle = 45d;

    /// <summary>
    /// In Arterial River Generation, defines how long the crossing section should be between two arterial rivers that connect wells with opposing flow rotations.
    /// </summary>
    [DataField]
    public float ArterialRiverCrossingLength = 100f;

    /// <summary>
    /// In Arterial River Generation, sets the node range of the river nodes expected to be used. This dictates how far rivers will try to avoid eachother.
    /// This is not a very elegant solution, but right now it will have to do.
    /// </summary>
    [DataField]
    public float ArterialRiverExpectedNodeRange = 40f;

    /// <summary>
    /// In Arterial River Generation, defines, relative to RiverSegmentLength, how far laterally rivers can be form eachother. So if RiverSegmentLength is 250f,
    /// and you set ArterialRiverMaxSegmentDriftModifier to 2f, then the connected segments can be 500f closer or further from the centreline between two wells.
    /// Higher values mean more intense curves.
    /// </summary>
    [DataField]
    public float ArterialRiverMaxSegmentDriftModifier = 1f;

    /* Tributary River Generation */

    /// <summary>
    /// In Tributary River Generation, defines at what angle, minimally, a new tributary can branch off from an existing river.
    /// </summary>
    [DataField]
    public double TributaryMinAngleFromExistingRiver = 45d;

    /// <summary>
    /// In Tributary River Generation, defines at what angle a river can maximally diverge course. So Tributaries will snake between TributaryMaxAngle and -TributaryMaxAngle in degrees.
    /// </summary>
    [DataField]
    public double TributaryMaxAngle = 70d;

    /// <summary>
    /// The minimum length of a Tributary in segments. If it were to up shorter than this, the tributary will not spawn.
    /// </summary>
    [DataField]
    public int TributaryMinLength = 3;

    /// <summary>
    /// The maximum length of a Tributary in segments. The tributary will be this long if it does not merge with a river first.
    /// </summary>
    [DataField]
    public int TributaryMaxLength = 20;

    /* Well Generation */

    /// <summary>
    /// The yaml ID of the well prototype you wish to use for wells.
    /// </summary>
    [DataField]
    public string WellType = "SpaceRiverWell";

    /// <summary>
    /// The number of river nodes should surround a Well. 
    /// </summary>
    [DataField]
    public int WellNodeAmount = 16;

    /// <summary>
    /// The max angle at which connecting Arterial Rivers can enter and leave the well's river ring.
    /// </summary>
    [DataField]
    public double WellMaxExitAngle = 60d;

    /// <summary>
    /// The radius that a well is to spawn with. For now, this is globally applicable to all wells, because some code assumes all wells are the same.
    /// </summary>
    [DataField]
    public float WellRadius = 200f;

    /* World Generation */

    /// <summary>
    /// In POI based Arterial River generation, defines within what distance POIs will try to connect to eachother through arterial rivers.
    /// </summary>
    [DataField]
    public float WorldGenPOIConnectionRange = 3000f;

    /// <summary>
    /// Determines how many tributaries will be generated at most.
    /// </summary>
    [DataField]
    public int WorldGenMaxTributaries = 30;

    /// <summary>
    /// The maximum number of wells that can be generated. Note, this includes wells generated surrounding Points of Interest!
    /// </summary>
    [DataField]
    public int WorldGenMaxWells = 20;

    /// <summary>
    /// The minimum distance Ghost Wells need to be away from other wells in order to be created successfully.
    /// </summary>
    [DataField]
    public float WorldGenGhostWellExclusionRange = 1000f;

    /// <summary>
    /// The minimum distance that Ghost Wells can generate from origin (0f, 0f)
    /// </summary>
    [DataField]
    public float WorldGenGhostWellMinDistance = 6000f;

    /// <summary>
    /// The maximum distance that Ghost Wells can generate from origin (0f, 0f)
    /// </summary>
    [DataField]
    public float WorldGenGhostWellMaxDistance = 8000f;
}
