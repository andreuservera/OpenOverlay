using System.Windows.Media;
using IRacingOverlay.App.Overlay;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// The Incidents widget's colour for how close the next penalty is: calm at first, then yellow,
/// orange and red without steps in between, so every point is seen to matter.
/// </summary>
internal static class IncidentHeat
{
    private const double Calm = 0.2;

    // The panel's own colour, which a plate's tint is mixed into to keep its figure readable.
    private static readonly Color Panel = Color.FromRgb(0x0E, 0x11, 0x16);

    private static readonly (double At, Color Color)[] Ramp =
    [
        (0.45, ColorOf(StatePalette.Accent)),
        (0.7, Color.FromRgb(0xF5, 0x8A, 0x24)),
        (0.9, ColorOf(StatePalette.Critical)),
    ];

    /// <summary>The colour at <paramref name="heat"/>, from <paramref name="calm"/> while there is none.</summary>
    public static Color At(double heat, Color calm)
    {
        var (from, color) = (Calm, calm);
        foreach (var (at, next) in Ramp)
        {
            if (heat < at)
            {
                return Mix(color, next, (heat - from) / (at - from));
            }

            (from, color) = (at, next);
        }

        return color;
    }

    /// <summary>What a plate is tinted with: nothing while calm, deeper as it heats up.</summary>
    public static Color PlateTint(double heat)
    {
        var color = Mix(Panel, At(heat, ColorOf(StatePalette.Accent)), 0.24);
        color.A = (byte)(0xE6 * Math.Clamp((heat - Calm) / 0.3, 0, 1));
        return color;
    }

    public static Color Mix(Color from, Color to, double amount)
    {
        var t = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(Channel(from.A, to.A), Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));

        byte Channel(byte a, byte b) => (byte)Math.Round(a + ((b - a) * t));
    }

    public static Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;
}
