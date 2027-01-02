using Content.Shared.Contraband;
using Content.Shared.Storage;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._WF.SafetyDepositBox.Components;

/// <summary>
/// A physical box that stores items and can be deposited into a console for persistence.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SafetyDepositBoxComponent : Component
{
    /// <summary>
    /// Unique ID for this deposit box, assigned when purchased.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public Guid? BoxId;

    /// <summary>
    /// The user ID of the owner of this box.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public Guid? OwnerId;

    /// <summary>
    /// The character profile index (slot number) of the owner.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public int? CharacterIndex;

    /// <summary>
    /// Display name of the owner.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public string? OwnerName;

    // Frontier: Saved records store the prototype ID, including this prefix for Syndicate boxes.
    public const string SyndicatePrototypePrefix = "SyndicateSafetyDepositBox";

    /// <summary>
    /// Civilian counterpart used to price this Syndicate box.
    /// </summary>
    [DataField]
    public EntProtoId? StandardPriceSource;

    public bool IsSyndicate => StandardPriceSource.HasValue;

    /// <summary>
    /// Base purchase price for a civilian box.
    /// </summary>
    [DataField(required: true), ViewVariables(VVAccess.ReadWrite)]
    public int Cost;

    /// <summary>
    /// Frontier: Items the console refuses to persist when this box is deposited.
    /// </summary>
    [DataField]
    public EntityWhitelist? DepositBlacklist;

    /// <summary>
    /// Contraband severity prototypes that prevent the console from depositing this box.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<ContrabandSeverityPrototype>> BlockedDepositSeverities = new();
}

[Serializable, NetSerializable]
public enum SafetyDepositBoxVisuals : byte
{
    Locked,
}
