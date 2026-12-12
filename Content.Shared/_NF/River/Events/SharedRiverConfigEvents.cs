using Robust.Shared.Serialization;

namespace Content.Shared._NF.River.Events;

[Serializable, NetSerializable]
public sealed class TransferRiverConfigEvent : EntityEventArgs
{
    public RiverClientConfig RiverConfig;
    public TransferRiverConfigEvent(RiverClientConfig riverConfig)
    {
        RiverConfig = riverConfig;
    }
}

[Serializable]
public struct RiverClientConfig
{
    public RiverClientConfig(bool useSpaceRivers)
    {
        UseSpaceRivers = useSpaceRivers;
    }
    public bool UseSpaceRivers { get; set; }
}
