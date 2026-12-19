using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._NF.Construction.Components;

/// <summary>
/// A component that allows a wall mounted entity to be removed and returned.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NFWallmountRemovableComponent : Component
{
    /// <summary>
    /// The amount of time to spend in the doafter.
    /// </summary>
    [DataField]
    public TimeSpan DoAfterTime = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The prototype ID to return.
    /// </summary>
    [DataField(required: true), ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId Item;

}

/// <summary>
/// Raised when the removal doafter has ended (completed or canceled).
/// </summary>
[Serializable, NetSerializable]
public sealed partial class NFRemoveWallmountDoAfterEvent : SimpleDoAfterEvent;
