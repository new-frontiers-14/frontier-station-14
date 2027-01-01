using Content.Shared.Tools;
using Robust.Shared.Prototypes;

namespace Content.Shared._NF.Digging.Components;

[RegisterComponent]
public sealed partial class EarthDiggingComponent : Component
{
    [DataField]
    public bool ToolComponentNeeded = true;

    [DataField]
    public ProtoId<ToolQualityPrototype> QualityNeeded = "Digging";

    [DataField]
    public float Delay = 2f;

}
