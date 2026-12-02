using Dalamud.Configuration;

namespace ScroogeMcDuck;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool Paused { get; set; }
    public bool ShowOverlay { get; set; } = true;
    public int RateWindowMinutes { get; set; } = 5;
    public int GilChartMode { get; set; }
    public int XpChartMode { get; set; }
    public float OverlayOpacity { get; set; } = .92f;

    internal void Normalize()
    {
        if (RateWindowMinutes is not (0 or 1 or 5 or 15 or 60)) RateWindowMinutes = 5;
        GilChartMode = Math.Clamp(GilChartMode, 0, 2);
        XpChartMode = Math.Clamp(XpChartMode, 0, 2);
        OverlayOpacity = float.IsFinite(OverlayOpacity) ? Math.Clamp(OverlayOpacity, .25f, 1) : .92f;
    }
}
