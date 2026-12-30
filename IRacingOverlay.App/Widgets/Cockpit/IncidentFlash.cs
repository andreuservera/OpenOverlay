using System.Globalization;

namespace IRacingOverlay.App.Widgets.Cockpit;

/// <summary>
/// The incidents module just after an incident: the points it cost ("+2x") take the figure's place
/// while the card is washed in their colour, then the new total comes back as the wash fades. It
/// never moves or resizes anything, so it catches the eye without disturbing the modules around it.
/// Times are milliseconds on one clock, given by the caller.
/// </summary>
internal sealed record IncidentFlash(int Points, long StartedAt)
{
    private const double RiseMs = 120;
    private const double SettleMs = 600;
    private const double PointsMs = 1900;
    private const double TotalMs = 3000;

    // Bright on arrival, then low enough for the figure to read comfortably.
    private const double PeakWash = 0.65;
    private const double SettledWash = 0.35;

    public string Text => string.Create(CultureInfo.InvariantCulture, $"+{Points}x");

    /// <summary>The colours the Incidents widget gives the same points.</summary>
    public string Color => Points switch
    {
        1 => "#FFD24D",
        2 => "#F5A524",
        _ => "#F04438",
    };

    public bool ShowsPoints(long now) => now - StartedAt < PointsMs;

    public bool IsOver(long now) => now - StartedAt >= TotalMs;

    /// <summary>How strongly the card is washed, 0 to 1.</summary>
    public double Wash(long now)
    {
        double elapsed = now - StartedAt;
        return elapsed switch
        {
            < 0 or >= TotalMs => 0,
            < RiseMs => PeakWash * elapsed / RiseMs,
            < SettleMs => PeakWash + ((SettledWash - PeakWash) * (elapsed - RiseMs) / (SettleMs - RiseMs)),
            < PointsMs => SettledWash,
            _ => SettledWash * (TotalMs - elapsed) / (TotalMs - PointsMs),
        };
    }
}
