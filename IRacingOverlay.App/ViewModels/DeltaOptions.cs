using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace IRacingOverlay.App.ViewModels;

/// <summary>The Delta widget's options: which lap it measures against, and how much time fills its
/// bar. The lap is never saved for the individual widget — it starts every run at the session best —
/// but a layout keeps its own, and applies it while the layout is open.</summary>
public sealed class DeltaOptions : INotifyPropertyChanged
{
    public const double DefaultBarLimitSeconds = 1;
    public const double MinBarLimitSeconds = 0.25;
    public const double MaxBarLimitSeconds = 10;

    private DeltaReference _reference = DeltaReference.SessionBest;
    private double _barLimitSeconds = DefaultBarLimitSeconds;

    public event PropertyChangedEventHandler? PropertyChanged;

    public DeltaReference Reference
    {
        get => _reference;
        set => SetField(ref _reference, value);
    }

    /// <summary>The delta, ahead or behind, that fills a whole side of the bar.</summary>
    public double BarLimitSeconds
    {
        get => _barLimitSeconds;
        set => SetField(ref _barLimitSeconds, Math.Clamp(value, MinBarLimitSeconds, MaxBarLimitSeconds));
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
