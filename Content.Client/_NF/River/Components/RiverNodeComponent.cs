using Content.Shared._NF.River.Components;

namespace Content.Client._NF.River.Components;

[RegisterComponent]
public sealed partial class RiverNodeComponent : SharedRiverNodeComponent
{
    /// <summary>
    /// Stores a bounding box for each node-NextNode pair, with the dictionary key being the NextNode ID.
    /// </summary>
    public readonly Dictionary<EntityUid, Box2> BoundingBoxes = new();
}

