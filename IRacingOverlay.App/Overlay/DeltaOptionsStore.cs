using System.IO;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Overlay;

/// <summary>Persists the Delta widget's bar limit, same convention as RadarOptionsStore. The
/// reference lap is deliberately left out: the individual widget starts every run at the session
/// best.</summary>
internal static class DeltaOptionsStore
{
    private sealed record Snapshot(double BarLimitSeconds = DeltaOptions.DefaultBarLimitSeconds);

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "IRacingOverlay", "delta.json");

    public static void ApplyTo(DeltaOptions options)
    {
        if (SettingsFile.ReadJson<Snapshot>(FilePath) is { } saved)
        {
            options.BarLimitSeconds = saved.BarLimitSeconds;
        }
    }

    public static void Save(DeltaOptions options) =>
        SettingsFile.WriteJson(FilePath, new Snapshot(options.BarLimitSeconds));
}
