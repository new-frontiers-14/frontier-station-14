namespace Content.Server._NF.River.Components;

[RegisterComponent]
public sealed partial class RiverWellComponent : Component
{
    [DataField]
    public float Radius = 200f;
    [DataField]
    public Chirality FlowRotation = Chirality.Clockwise;

    /// <summary>
    /// A list of river Node IDs which make up the ring around the well.
    /// </summary>
    public List<EntityUid> WellNodes = new();

    /// <summary>
    /// A list of well IDs which make all the wells the well connects to (Might not always have a river connection, if for some reason,
    /// river creation was interrupted, or was not deemed appropriate for these two wells.)
    /// </summary>
    public List<EntityUid> ConnectedWells = new();

    /// <summary>
    /// The EntityUid Key is a well EntityUid, and the ArrivalDeparturePair are the WellNodes which indicate the arrival and departure point for rivers connecting the other well.
    /// </summary>
    public Dictionary<EntityUid, ArrivalDeparturePair> Connections = new();
}

public struct ArrivalDeparturePair
{
    public ArrivalDeparturePair(EntityUid arrivalNode, EntityUid departureNode)
    {
        ArrivalNode = arrivalNode;
        DepartureNode = departureNode;
    }
    public EntityUid ArrivalNode { get; set; }
    public EntityUid DepartureNode { get; set; }

    public override string ToString() => $"({ArrivalNode}, {DepartureNode})";
}

public enum Chirality
{
    Clockwise,
    Counterclockwise
}
