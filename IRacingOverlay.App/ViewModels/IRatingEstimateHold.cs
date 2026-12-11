using IRacingOverlay.Sdk;

namespace IRacingOverlay.App.ViewModels;

/// <summary>
/// Keeps the iRating estimate as the race ended once the field starts leaving. The estimate pits
/// every rated car against every other, so it holds only while the field is the one that raced: as
/// drivers leave after the flag their cars can drop out of the order or change iRating in the
/// roster, and every car's number moves. Seen at Spa's 12 h (2026-11-28): right until the end the
/// estimate was in line with what iRacing gave, then as people left it read +10 for the team and
/// odd numbers for the rest.
///
/// From the chequered flag on, the estimate keeps updating while the field — the same cars, with
/// the same iRatings — is the one there at the flag (the last cars still finishing can change
/// places), and holds the last such estimate from the first change on.
/// </summary>
internal sealed class IRatingEstimateHold
{
    private int? _sessionNum;
    private HashSet<(int CarIdx, int IRating)>? _fieldAtTheFlag;
    private Dictionary<int, double>? _held;

    /// <param name="sessionNum">The running session; a new one starts over.</param>
    /// <param name="afterTheFlag">The chequered flag is out (SessionState 5 or later).</param>
    /// <param name="field">The rated cars this estimate was computed from.</param>
    /// <param name="estimate">This build's estimate, by CarIdx.</param>
    public Dictionary<int, double> Apply(
        int sessionNum, bool afterTheFlag, IEnumerable<DriverEntry> field, Dictionary<int, double> estimate)
    {
        if (sessionNum != _sessionNum || !afterTheFlag)
        {
            _sessionNum = sessionNum;
            _fieldAtTheFlag = null;
            _held = null;
            if (!afterTheFlag)
            {
                return estimate;
            }
        }

        var now = field.Where(d => d.IRating > 0).Select(d => (d.CarIdx, d.IRating)).ToHashSet();
        _fieldAtTheFlag ??= now;
        if (_fieldAtTheFlag.SetEquals(now))
        {
            _held = estimate;
        }

        return _held ?? estimate;
    }
}
