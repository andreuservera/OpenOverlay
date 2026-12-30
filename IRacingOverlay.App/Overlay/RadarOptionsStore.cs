using System.IO;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Overlay;

/// <summary>Persists the Radar widget's options as one JSON object, same convention as
/// PedalTraceOptionsStore.</summary>
internal static class RadarOptionsStore
{
    private sealed record Snapshot(bool HideWhenClear = false);

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "IRacingOverlay", "radar.json");

    public static void ApplyTo(RadarOptions options)
    {
        if (SettingsFile.ReadJson<Snapshot>(FilePath) is { } saved)
        {
            options.HideWhenClear = saved.HideWhenClear;
        }
    }

    public static void Save(RadarOptions options) =>
        SettingsFile.WriteJson(FilePath, new Snapshot(options.HideWhenClear));
}
