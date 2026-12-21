using IRacingOverlay.Sdk;

namespace IRacingOverlay.App.ViewModels;

/// <summary>How long iRacing's scoring table (ResultsPositions) takes to show a lap after the car
/// crosses the line, as measured on the cars this client sees cross. For the log.</summary>
internal readonly record struct ScoredLapDelay(int Samples, double Median, double Min, double Max);

/// <summary>
/// Where the player's car will be when a timed race ends. iRacing doesn't end it when the clock runs
/// out: the leader takes the chequered flag the next time they cross the line (the white flag the
/// crossing before), and everyone else finishes the lap they are on when that happens.
///
/// Seen in telemetry at Watkins Glen (2026-12-21, 45 min multiclass): the clock reached 0:00 at
/// 3024.8 s and the session went to chequered (SessionState 5) at 3027.3 s, the overall leader's
/// first crossing after zero; the player had already had the white flag before zero and finished
/// the lap they were on. An earlier rule, deduced from memory of Spa's 12 h, added a white-flag lap
/// after zero and read one lap long: "~23.1" for a car that finished on 23, with fuel asked for a
/// lap it never ran.
///
/// Only the leader's place within their lap matters, not how many laps they are up: it decides how
/// long after the clock they reach the line. A leader too far away for iRacing to send their
/// position is placed from the scoring table instead: it shows each lap a car completes, a little
/// after the crossing, and how long after is measured here on the cars that are sent (crossing seen
/// in telemetry against the moment the table shows it). Without that measurement yet, the leader is
/// taken to be halfway round.
/// </summary>
internal sealed class TimedRaceFinish
{
    /// <summary>Where in their lap the leader is taken to be when nothing places them.</summary>
    private const double UnknownLeaderLapFraction = 0.5;

    /// <summary>Guards against a lap total that is a whole number only up to float noise.</summary>
    private const double WholeLapTolerance = 1e-6;

    /// <summary>Crossings measured before the scoring table's delay is trusted.</summary>
    private const int MinDelaySamples = 3;

    /// <summary>The most recent delays kept: the table's pace can change through a long race.</summary>
    private const int DelaySamplesKept = 30;

    /// <summary>A delay longer than this is not the table catching up with that crossing.</summary>
    private const double MaxPlausibleDelaySeconds = 30;

    /// <summary>How often the measured delay goes to the log.</summary>
    private const double LogEverySeconds = 300;

    private const int SessionStateRacing = 4;

    private int _sessionNum = -1;
    private double? _lastSecondsLeft;
    private int? _leaderLapsWhenTheClockRanOut;
    private (int CarIdx, double At)? _unsentLeaderWhenTheClockRanOut;

    private IracingSessionInfo? _resultsFor;
    private int _resultsSessionNum = -1;
    private Dictionary<int, SessionResultPosition> _results = new();

    private IracingSessionInfo? _lastSession;
    private readonly Dictionary<int, int> _liveLaps = new();
    private readonly Dictionary<(int CarIdx, int Lap), double> _seenCrossingAt = new();
    private readonly Dictionary<int, int> _scoredLaps = new();
    private readonly Dictionary<int, (int Lap, double ShownAt)> _scoredShownAt = new();
    private readonly List<double> _delays = [];
    private double _now;
    private double? _lastLoggedAt;

    /// <summary>The leader's laps completed the moment the clock ran out; null before then, or if
    /// the overlay wasn't watching at that moment.</summary>
    public int? LeaderLapsWhenTheClockRanOut => _leaderLapsWhenTheClockRanOut;

    /// <summary>The scoring table's measured delay; null until enough crossings have been seen.</summary>
    public double? ScoredLapDelaySeconds => _delays.Count >= MinDelaySamples ? Median(_delays) : null;

    /// <summary>Notes the leader's laps the moment the clock runs out, and learns how far the scoring
    /// table runs behind the line. Call every tick.</summary>
    /// <param name="onDelayMeasured">Told the measured delay every few minutes, for the log.</param>
    public void Update(TelemetrySnapshot telemetry, IracingSessionInfo? session, Action<ScoredLapDelay>? onDelayMeasured = null)
    {
        var sessionNum = CurrentSession.Number(telemetry, session);
        double? now = telemetry.HasVariable(TelemetryVarNames.SessionTime) ? telemetry.GetDouble(TelemetryVarNames.SessionTime) : null;
        // A new session, or the clock running backwards (a replay rewound), starts over.
        if (sessionNum != _sessionNum || now < _now)
        {
            _sessionNum = sessionNum;
            _now = 0;
            _lastSecondsLeft = null;
            _leaderLapsWhenTheClockRanOut = null;
            _unsentLeaderWhenTheClockRanOut = null;
            _lastSession = null;
            _liveLaps.Clear();
            _seenCrossingAt.Clear();
            _scoredLaps.Clear();
            _scoredShownAt.Clear();
            _delays.Clear();
            _lastLoggedAt = null;
        }

        if (now is { } sessionTime)
        {
            _now = sessionTime;
            LearnScoringDelay(telemetry, session, onDelayMeasured);
        }

        var secondsLeft = SessionClock.TimeRemaining(telemetry);
        if (secondsLeft is > 0)
        {
            // Only the race's own clock: before the green it counts down to the grid instead, and
            // that countdown's last reading (0.02 s) followed by the -1 iRacing shows for a few
            // seconds after the green, with positions already out, read as the clock running out
            // at the start (Spa, 2026-12-12). The real 0:00 was then never noted.
            _lastSecondsLeft = IsRacing(telemetry) ? secondsLeft : null;
            return;
        }

        // Run out: zero, or iRacing no longer reporting a clock, straight after it was counting
        // down its last minutes of racing (not a countdown before the green). A clock seen only
        // once it was already gone is left unknown.
        if (_leaderLapsWhenTheClockRanOut is null && _lastSecondsLeft is > 0 and < 600 && IsRacing(telemetry) &&
            StandingsBuilder.IsRaceSession(telemetry, session) &&
            Leader(telemetry, session, 0) is { } leader)
        {
            _leaderLapsWhenTheClockRanOut = leader.LapsCompleted;
            _unsentLeaderWhenTheClockRanOut = leader.Sent ? null : (leader.CarIdx, _now);
        }
        else if (_unsentLeaderWhenTheClockRanOut is { } unsent && _leaderLapsWhenTheClockRanOut is { } recorded &&
                 _now - unsent.At <= MaxPlausibleDelaySeconds &&
                 ScoredLapDelaySeconds is { } delay &&
                 _scoredShownAt.TryGetValue(unsent.CarIdx, out var shown) && shown.Lap == recorded + 1 &&
                 shown.ShownAt - delay <= unsent.At)
        {
            // A leader out of sight read from the scoring table, which runs late: a lap it shows
            // just after zero, crossed (by the measured delay) before it, was the lap they were on.
            _leaderLapsWhenTheClockRanOut = shown.Lap;
        }
    }

    /// <summary>Racing (irsdk_SessionState 4), or no state to tell otherwise.</summary>
    private static bool IsRacing(TelemetrySnapshot telemetry) =>
        !telemetry.HasVariable(TelemetryVarNames.SessionState) || telemetry.GetInt(TelemetryVarNames.SessionState) == SessionStateRacing;

    /// <summary>Past the chequered flag: irsdk_SessionState checkered or cool-down.</summary>
    private static bool IsAfterTheFlag(TelemetrySnapshot telemetry) =>
        telemetry.HasVariable(TelemetryVarNames.SessionState) && telemetry.GetInt(TelemetryVarNames.SessionState) > SessionStateRacing;

    /// <summary>A race run to the clock: no lap limit, a total time.</summary>
    private static bool IsTimedRace(TelemetrySnapshot telemetry, IracingSessionInfo? session)
    {
        var entry = CurrentSession.Entry(telemetry, session);
        return StandingsBuilder.IsRaceSession(telemetry, session) &&
               SessionProgressBuilder.TotalLaps(telemetry, entry) is null &&
               SessionProgressBuilder.TotalSeconds(telemetry, entry) is not null;
    }

    /// <summary>
    /// The race distance, in laps, the player's car will have run when the leader takes the
    /// chequered flag of a timed race: "300.7" means the car is 0.7 into lap 301 then and finishes
    /// it. Null outside a timed race or with nothing to price a lap with.
    /// </summary>
    /// <param name="lapSeconds">What a lap of the player's takes (<see cref="SessionClock.ReferenceLapSeconds"/>).</param>
    public double? PlayerDistanceAtTheFlag(TelemetrySnapshot telemetry, IracingSessionInfo? session, double lapSeconds)
    {
        if (lapSeconds <= 0 || !IsTimedRace(telemetry, session) ||
            OwnCarLap.Read(telemetry, session) is not { } own)
        {
            return null;
        }

        var run = Math.Max(0, own.LapCompleted) + Math.Clamp(own.LapDistPct, 0, 1);
        var leaderLapSeconds = LeaderLapSeconds(session, LeaderCarIdx(telemetry, session), lapSeconds);
        var leader = Leader(telemetry, session, leaderLapSeconds);

        double secondsToTheFlag;
        if (IsAfterTheFlag(telemetry))
        {
            // The leader has had the flag: the lap under way is the last.
            secondsToTheFlag = 0;
        }
        else if (SecondsLeftOfTheRace(telemetry, session, own) is { } secondsLeft and > 0)
        {
            // Before the clock runs out: where in their lap the leader will be at zero, then the rest
            // of that lap, which ends at the chequered flag.
            var leaderFraction = leader?.Run is { } leaderRun
                ? Fraction(leaderRun + secondsLeft / leaderLapSeconds)
                : UnknownLeaderLapFraction;
            secondsToTheFlag = secondsLeft + (1 - leaderFraction) * leaderLapSeconds;
        }
        else if (_leaderLapsWhenTheClockRanOut is { } lapsAtZero)
        {
            // The clock is out: the leader's chequered flag ends the lap they were on at zero.
            var leaderRun = leader?.Run ?? (leader is { } known ? known.LapsCompleted + UnknownLeaderLapFraction : (double?)null);
            secondsToTheFlag = leaderRun is { } runNow ? Math.Max(0, lapsAtZero + 1 - runNow) * leaderLapSeconds
                : UnknownLeaderLapFraction * leaderLapSeconds;
        }
        else
        {
            // Out with no record of the moment: the leader halfway round their last lap, as good a
            // guess as any.
            secondsToTheFlag = UnknownLeaderLapFraction * leaderLapSeconds;
        }

        return Math.Max(run, run + secondsToTheFlag / lapSeconds);
    }

    /// <summary>The race clock; the whole race before the green, and in the few seconds after it
    /// before iRacing starts the clock (the car not yet round once, the clock never seen running).
    /// Null once it has run out.</summary>
    private double? SecondsLeftOfTheRace(TelemetrySnapshot telemetry, IracingSessionInfo? session, OwnCarLap own)
    {
        if (SessionClock.RaceTimeRemaining(telemetry, session) is { } secondsLeft)
        {
            return secondsLeft;
        }

        return _lastSecondsLeft is null && _leaderLapsWhenTheClockRanOut is null && own.LapCompleted <= 0 && IsRacing(telemetry)
            ? SessionProgressBuilder.TotalSeconds(telemetry, CurrentSession.Entry(telemetry, session))
            : null;
    }

    /// <summary>
    /// The whole laps the player's car will have completed at the flag of a timed race: the lap it
    /// is on when the leader takes the flag is finished. Null where
    /// <see cref="PlayerDistanceAtTheFlag"/> is.
    /// </summary>
    public double? PlayerFinalLaps(TelemetrySnapshot telemetry, IracingSessionInfo? session, double lapSeconds) =>
        PlayerDistanceAtTheFlag(telemetry, session, lapSeconds) is { } atTheFlag
            ? Math.Max(OwnCarLap.Read(telemetry, session)?.Lap ?? 0, Math.Ceiling(atTheFlag - WholeLapTolerance))
            : null;

    /// <summary>
    /// Crossings seen in telemetry, against the scoring table catching up with them: each new
    /// session info that adds a lap to a car the client saw cross gives one delay. A car not sent
    /// just has the moment its lap appeared noted, to place it with that delay.
    /// </summary>
    private void LearnScoringDelay(TelemetrySnapshot telemetry, IracingSessionInfo? session, Action<ScoredLapDelay>? onDelayMeasured)
    {
        if (telemetry.HasVariable(TelemetryVarNames.CarIdxLapCompleted))
        {
            var completed = telemetry.GetIntArray(TelemetryVarNames.CarIdxLapCompleted);
            for (var carIdx = 0; carIdx < completed.Length; carIdx++)
            {
                if (completed[carIdx] < 0)
                {
                    _liveLaps.Remove(carIdx);
                    continue;
                }

                if (_liveLaps.TryGetValue(carIdx, out var previous) && completed[carIdx] == previous + 1)
                {
                    _seenCrossingAt[(carIdx, completed[carIdx])] = _now;
                }

                _liveLaps[carIdx] = completed[carIdx];
            }
        }

        if (session is not null && !ReferenceEquals(session, _lastSession))
        {
            _lastSession = session;
            foreach (var (carIdx, scored) in Results(telemetry, session))
            {
                if (_scoredLaps.TryGetValue(carIdx, out var before) && scored.LapsComplete > before)
                {
                    _scoredShownAt[carIdx] = (scored.LapsComplete, _now);
                    if (_seenCrossingAt.TryGetValue((carIdx, scored.LapsComplete), out var crossedAt) &&
                        _now - crossedAt is >= 0 and <= MaxPlausibleDelaySeconds and var delay)
                    {
                        _delays.Add(delay);
                        if (_delays.Count > DelaySamplesKept)
                        {
                            _delays.RemoveAt(0);
                        }
                    }
                }

                _scoredLaps[carIdx] = scored.LapsComplete;
            }

            // Only the latest crossings can still be matched.
            foreach (var key in _seenCrossingAt.Where(entry => _now - entry.Value > MaxPlausibleDelaySeconds * 2).Select(entry => entry.Key).ToList())
            {
                _seenCrossingAt.Remove(key);
            }
        }

        if (onDelayMeasured is not null && _delays.Count > 0 && (_lastLoggedAt is null || _now - _lastLoggedAt >= LogEverySeconds))
        {
            _lastLoggedAt = _now;
            onDelayMeasured(new ScoredLapDelay(_delays.Count, Median(_delays), _delays.Min(), _delays.Max()));
        }
    }

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        var middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    private static double Fraction(double laps) => laps - Math.Floor(laps);

    /// <summary>The running session's scoring table, read once per session info rather than on
    /// every call of every tick.</summary>
    private Dictionary<int, SessionResultPosition> Results(TelemetrySnapshot telemetry, IracingSessionInfo? session)
    {
        var sessionNum = CurrentSession.Number(telemetry, session);
        if (!ReferenceEquals(session, _resultsFor) || sessionNum != _resultsSessionNum)
        {
            _resultsFor = session;
            _resultsSessionNum = sessionNum;
            _results = CurrentSession.Results(telemetry, session);
        }

        return _results;
    }

    /// <summary>The overall leader: CarIdxPosition 1, or first in the scoring table.</summary>
    private int? LeaderCarIdx(TelemetrySnapshot telemetry, IracingSessionInfo? session)
    {
        var positions = telemetry.HasVariable(TelemetryVarNames.CarIdxPosition) ? telemetry.GetIntArray(TelemetryVarNames.CarIdxPosition) : null;
        var carIdx = positions is null ? -1 : Array.IndexOf(positions, 1);
        if (carIdx >= 0)
        {
            return carIdx;
        }

        return Results(telemetry, session).Values.FirstOrDefault(r => r.Position == 1)?.CarIdx;
    }

    /// <summary>The overall leader's laps completed (the scoring table covers a car this client
    /// isn't sent) and, when known, where they are in the race: from telemetry when iRacing sends
    /// them, otherwise from when the scoring table last showed them complete a lap, less its
    /// measured delay. <c>Sent</c> when iRacing is sending the leader's position.</summary>
    private (int CarIdx, int LapsCompleted, double? Run, bool Sent)? Leader(TelemetrySnapshot telemetry, IracingSessionInfo? session, double leaderLapSeconds)
    {
        if (LeaderCarIdx(telemetry, session) is not { } carIdx)
        {
            return null;
        }

        var results = Results(telemetry, session);
        var completedArray = telemetry.HasVariable(TelemetryVarNames.CarIdxLapCompleted)
            ? telemetry.GetIntArray(TelemetryVarNames.CarIdxLapCompleted)
            : null;
        var pcts = telemetry.HasVariable(TelemetryVarNames.CarIdxLapDistPct) ? telemetry.GetFloatArray(TelemetryVarNames.CarIdxLapDistPct) : null;
        var liveCompleted = completedArray is not null && carIdx < completedArray.Length ? completedArray[carIdx] : -1;
        var pct = pcts is not null && carIdx < pcts.Length ? pcts[carIdx] : -1;
        var completed = liveCompleted >= 0 ? liveCompleted
            : results.TryGetValue(carIdx, out var scored) ? scored.LapsComplete
            : -1;
        if (completed < 0)
        {
            return null;
        }

        if (liveCompleted >= 0 && pct >= 0)
        {
            return (carIdx, completed, liveCompleted + Math.Clamp(pct, 0, 1), true);
        }

        // Not sent: placed from the moment the table showed the lap it is on, if the delay is known.
        if (leaderLapSeconds > 0 && ScoredLapDelaySeconds is { } delay &&
            _scoredShownAt.TryGetValue(carIdx, out var shown) && shown.Lap == completed)
        {
            var now = telemetry.HasVariable(TelemetryVarNames.SessionTime) ? telemetry.GetDouble(TelemetryVarNames.SessionTime) : _now;
            var intoTheLap = (now - (shown.ShownAt - delay)) / leaderLapSeconds;
            if (intoTheLap is >= 0 and < 1)
            {
                return (carIdx, completed, completed + intoTheLap, false);
            }
        }

        return (carIdx, completed, null, false);
    }

    /// <summary>The leader's lap, scaled from the player's by the two cars' estimated lap times: the
    /// same for a car of the player's model, quicker for a faster class.</summary>
    private static double LeaderLapSeconds(IracingSessionInfo? session, int? leaderCarIdx, double lapSeconds)
    {
        if (session?.DriverInfo is not { } driverInfo || leaderCarIdx is not { } leader)
        {
            return lapSeconds;
        }

        var own = driverInfo.Drivers.FirstOrDefault(d => d.CarIdx == driverInfo.DriverCarIdx)?.CarClassEstLapTime ?? 0;
        var theirs = driverInfo.Drivers.FirstOrDefault(d => d.CarIdx == leader)?.CarClassEstLapTime ?? 0;
        return own > 0 && theirs > 0 ? lapSeconds * theirs / own : lapSeconds;
    }
}
