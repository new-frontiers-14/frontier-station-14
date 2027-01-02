using Robust.Shared.Serialization;

namespace Content.Shared._WF.SafetyDepositBox;

[Serializable, NetSerializable]
public enum SafetyDepositConsoleVisuals : byte
{
    Printing,
}

[Serializable, NetSerializable]
public enum SafetyDepositConsoleVisualLayers : byte
{
    Printing,
}
