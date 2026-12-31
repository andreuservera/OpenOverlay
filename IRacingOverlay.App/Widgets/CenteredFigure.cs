using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// A figure centred by what is drawn rather than by its line of text, whose empty room above and
/// below differs from font to font, and shrunk when it is wider than the space it is given.
/// </summary>
public sealed class CenteredFigure : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(CenteredFigure),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(typeof(CenteredFigure));
    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(typeof(CenteredFigure));
    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(CenteredFigure));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var formatted = new FormattedText(Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), FontSize, Foreground,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var ink = formatted.BuildGeometry(new Point(0, 0));
        if (ink is null || ink.Bounds.IsEmpty)
        {
            return;
        }

        var bounds = ink.Bounds;
        var scale = Math.Min(1, ActualWidth / bounds.Width);
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale,
            (ActualWidth / 2) - (scale * (bounds.X + (bounds.Width / 2))),
            (ActualHeight / 2) - (scale * (bounds.Y + (bounds.Height / 2)))));
        dc.DrawGeometry(Foreground, null, ink);
        dc.Pop();
    }
}
