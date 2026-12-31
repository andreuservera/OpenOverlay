using System.Globalization;

namespace IRacingOverlay.App.ViewModels;

public sealed class DeltaState
{
    public required double DeltaSeconds { get; init; }
    public required bool IsValid { get; init; }
    public required string ReferenceLabel { get; init; }

    /// <summary>-1 ahead of the reference lap (green), 1 behind it (red), 0 dead even or no data. The
    /// sign of the number shown and nothing else: going from -1.2 to -1.0 is still ahead.</summary>
    public int Standing => IsValid ? Math.Sign(DeltaSeconds) : 0;

    /// <summary>How far the bar fills when <paramref name="limitSeconds"/> fills a side: 1 is full on
    /// the side of being ahead, -1 on the side of being behind.</summary>
    public double BarFill(double limitSeconds) => IsValid ? Math.Clamp(-DeltaSeconds / limitSeconds, -1, 1) : 0;

    public static DeltaState Empty { get; } = new()
    {
        DeltaSeconds = 0,
        IsValid = false,
        ReferenceLabel = "",
    };

    public string Display => IsValid
        ? (DeltaSeconds <= 0
            ? $"\u2212{Math.Abs(DeltaSeconds).ToString("0.000", CultureInfo.InvariantCulture)}"
            : $"+{DeltaSeconds.ToString("0.000", CultureInfo.InvariantCulture)}")
        : "—";
}
