namespace IRacingOverlay.App.ViewModels;

/// <summary>
/// The break between the pinned top three and the block around the player, there only when cars are
/// skipped between the two. Carries how many fall in the gap so the row can say so, rather than silently pretending P3 and the car above the
/// player are neighbours.
/// </summary>
public sealed class StandingsSeparatorRow
{
    public required int SkippedCount { get; init; }

    public string Label => $"+{SkippedCount}";
}
