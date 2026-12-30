using IRacingOverlay.App.Overlay;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

public partial class RadarWidget : OverlayWindowBase
{
    private readonly RadarPanel _panel;

    public RadarWidget() : base("Radar", defaultLeft: 900, defaultTop: 500)
    {
        InitializeComponent();
        DataContext = this;
        _panel = (RadarPanel)Scaler.ScalableContent!;
        _panel.KeepVisible = IsEditMode;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsEditMode))
            {
                _panel.KeepVisible = IsEditMode;
            }
        };
    }

    public void SetOptions(RadarOptions options) => _panel.Options = options;

    public void UpdateState(RadarState state) => _panel.UpdateState(state);
}
