using System.ComponentModel;

namespace IRacingOverlay.App.ViewModels;

/// <summary>What the Radar widget is set to do.</summary>
public sealed class RadarOptions : INotifyPropertyChanged
{
    private bool _hideWhenClear;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Leave the screen while no car is within range. Off by default: an empty radar on
    /// screen also says that it is working.</summary>
    public bool HideWhenClear
    {
        get => _hideWhenClear;
        set
        {
            if (_hideWhenClear == value)
            {
                return;
            }

            _hideWhenClear = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HideWhenClear)));
        }
    }
}
