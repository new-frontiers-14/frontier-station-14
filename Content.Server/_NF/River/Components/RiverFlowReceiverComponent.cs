namespace Content.Server._NF.River.Components
{
    [RegisterComponent]
    public sealed partial class RiverFlowReceiverComponent : Component
    {
        /// <summary>
        /// A list of Uids of which nodes influence the component holder
        /// </summary>
        [ViewVariables]
        public readonly List<EntityUid> InfluencingNodes = new();
    }
}
