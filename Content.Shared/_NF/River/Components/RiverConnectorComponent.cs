using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._NF.River.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RiverConnectorComponent : Component
{
    /// <summary>
    /// Stores the currently selected Node entity. Is NetEntity.Invalid when nothing is selected.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public NetEntity SelectedNode = NetEntity.Invalid;

    /// <summary>
    /// If this is true, then with a SelectedNode that's not Invalid, if the user clicks anywhere that is not the node itself, the node's FlowDirection will be redirected there.
    /// </summary>
    [ViewVariables, AutoNetworkedField]
    public bool OrientModeActive = false;
}

[Serializable, NetSerializable]
public enum RiverConnectorVisuals
{
    Mode
}
