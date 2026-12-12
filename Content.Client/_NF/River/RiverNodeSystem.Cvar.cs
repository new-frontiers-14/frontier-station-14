using Content.Shared._NF.CCVar;

namespace Content.Client._NF.River;

public partial class RiverNodeSystem
{
    public int SegmentRenderResolution { get; private set; }
    public int RiverBrightness { get; private set; }

    private void SubscribeCvars()
    {
        Subs.CVar(_cfg, NFCCVars.ClientRiverRenderResolution, OnResolutionUpdate, true);
        Subs.CVar(_cfg, NFCCVars.RiverBrightness, OnBrightnessUpdate, true);
    }

    /// <summary>
    /// Updates the render resolution when it is changed.
    /// </summary>
    /// <param name="resolution">The render resolution as assigned by the CVar</param>
    private void OnResolutionUpdate(int resolution)
    {
        SegmentRenderResolution = resolution;
        if (_riverConfigs.UseSpaceRivers)
        {
            UpdateAllNodes();
        }
    }

    /// <summary>
    /// Updates the render brightness of the river mesh.
    /// </summary>
    /// <param name="brightness">The brightness as assigned by the CVar</param>
    private void OnBrightnessUpdate(int brightness)
    {
        RiverBrightness = brightness;
    }
}
