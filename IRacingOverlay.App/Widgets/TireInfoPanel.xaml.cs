using System.Windows.Controls;
using IRacingOverlay.App.ViewModels;

namespace IRacingOverlay.App.Widgets;

public partial class TireInfoPanel : UserControl
{
    public TireInfoPanel()
    {
        InitializeComponent();
        UpdateState(TireInfoState.Empty);
    }

    public void UpdateState(TireInfoState state)
    {
        Show(LFCorner, state.LF);
        Show(RFCorner, state.RF);
        Show(LRCorner, state.LR);
        Show(RRCorner, state.RR);
    }

    // iRacing only refreshes these figures in the pit stall, but a new corner object arrives every
    // tick; handing it over anyway redraws the tread for nothing. Compared on exactly what
    // TireTread shows, so a corner whose numbers do change is never left stale.
    private static void Show(TireTread slot, TireCornerInfo next)
    {
        if (slot.Corner is { } shown && SameDisplay(shown, next))
        {
            return;
        }

        slot.Corner = next;
    }

    private static bool SameDisplay(TireCornerInfo a, TireCornerInfo b) =>
        a.TempLeftDisplay == b.TempLeftDisplay
        && a.TempMiddleDisplay == b.TempMiddleDisplay
        && a.TempRightDisplay == b.TempRightDisplay
        && a.WearLeftDisplay == b.WearLeftDisplay
        && a.WearMiddleDisplay == b.WearMiddleDisplay
        && a.WearRightDisplay == b.WearRightDisplay
        && a.WearLeftColor == b.WearLeftColor
        && a.WearMiddleColor == b.WearMiddleColor
        && a.WearRightColor == b.WearRightColor
        && a.WearLeftFill == b.WearLeftFill
        && a.WearMiddleFill == b.WearMiddleFill
        && a.WearRightFill == b.WearRightFill;
}
