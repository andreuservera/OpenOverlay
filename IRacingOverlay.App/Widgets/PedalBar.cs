using System.Windows;
using System.Windows.Media;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// One pedal of the Pedal trace: a rounded track filled from the bottom as far as the pedal is
/// pressed. Drawn straight into the visual, so a pedal moving every frame never triggers a layout
/// pass.
/// </summary>
public sealed class PedalBar : FrameworkElement
{
    private const double Radius = 3;

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(PedalBar),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(PedalBar),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(PedalBar),
        new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>From 0, released, to 1, floored.</summary>
    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public Brush Track
    {
        get => (Brush)GetValue(TrackProperty);
        set => SetValue(TrackProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var bounds = new Rect(0, 0, width, height);
        dc.DrawRoundedRectangle(Track, null, bounds, Radius, Radius);
        var level = Math.Clamp(Value, 0, 1) * height;
        if (level > 0)
        {
            // Clipped to the track, so the fill follows its corners and its top edge stays straight.
            dc.PushClip(new RectangleGeometry(bounds, Radius, Radius));
            dc.DrawRectangle(Fill, null, new Rect(0, height - level, width, level));
            dc.Pop();
        }
    }
}
