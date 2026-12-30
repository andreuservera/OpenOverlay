using System.Windows;
using System.Windows.Media;

namespace IRacingOverlay.App.Widgets;

/// <summary>
/// A race car seen from above, nose up, shared by the wind dial and the radar. In units of its own
/// length, centred on the origin with the nose at -Y: draw it under a scale to the length wanted.
/// </summary>
internal static class TopDownCar
{
    /// <summary>Half the width over the rear wing, the car's widest part.</summary>
    public const double HalfWidth = 0.31;

    /// <summary>The body with the windscreen and rear window cut out so what is behind shows through
    /// them, and a rear wing on two struts spanning past the wheels.</summary>
    public static readonly Geometry Body = CreateBody();

    public static readonly Geometry Wheels = CreateWheels();

    private static Geometry CreateBody()
    {
        var windows = new GeometryGroup();
        windows.Children.Add(Polygon(new(-0.19, -0.2), new(0.19, -0.2), new(0.16, -0.05), new(-0.16, -0.05)));
        windows.Children.Add(Polygon(new(-0.16, 0.14), new(0.16, 0.14), new(0.18, 0.25), new(-0.18, 0.25)));
        var car = new GeometryGroup { FillRule = FillRule.Nonzero };
        car.Children.Add(new CombinedGeometry(
            GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(-0.23, -0.5, 0.46, 0.88), 0.14, 0.16),
            windows));
        car.Children.Add(new RectangleGeometry(new Rect(-0.11, 0.36, 0.05, 0.06)));
        car.Children.Add(new RectangleGeometry(new Rect(0.06, 0.36, 0.05, 0.06)));
        car.Children.Add(new RectangleGeometry(new Rect(-HalfWidth, 0.41, HalfWidth * 2, 0.09), 0.02, 0.02));
        car.Freeze();
        return car;
    }

    private static Geometry CreateWheels()
    {
        var wheels = new GeometryGroup();
        foreach (var x in (double[])[-0.29, 0.17])
        {
            foreach (var y in (double[])[-0.38, 0.1])
            {
                wheels.Children.Add(new RectangleGeometry(new Rect(x, y, 0.12, 0.2), 0.03, 0.03));
            }
        }

        wheels.Freeze();
        return wheels;
    }

    private static Geometry Polygon(params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(points[0], true, true);
            g.PolyLineTo(points[1..], true, false);
        }

        geometry.Freeze();
        return geometry;
    }
}
