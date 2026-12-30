namespace Content.Shared.Construction.Components;

/// <summary>
/// Used as the frame size of a MachineFrameComponent as well as <see cref="MachineBoardComponent"/>.
/// </summary>
public enum MachineFrameSize
{
    /// <summary>
    /// The machine is 1 tile wide by 1 tile high.
    /// </summary>
    Machine1x1,
    /// <summary>
    /// The machine is 2 tiles wide by 1 tile high.
    /// </summary>
    Machine2x1,
    /// <summary>
    /// The machine is 2 tiles wide by 2 tiles high.
    /// </summary>
    Machine2x2,
    /// <summary>
    /// The machine is 3 tiles wide by 3 tiles high.
    /// </summary>
    Machine3x2,
    /// <summary>
    /// The machine is 3 tiles wide by 3 tiles high.
    /// </summary>
    Machine3x3,
}
