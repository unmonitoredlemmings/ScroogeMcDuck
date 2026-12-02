using System.Collections.ObjectModel;

namespace ScroogeMcDuck.Core;

/// <summary>
/// Tracks observed wallet changes and cumulative XP. Callers serialize access.
/// Disconnected, paused, or otherwise unavailable intervals are not active time.
/// </summary>
public sealed class Tracker
{
    public const double RetainedHistorySeconds = 24 * 60 * 60;
    public const double MaximumSampleGapSeconds = 5;
    private readonly List<Gain> gains = [];
    private readonly Dictionary<int, long> experience = [];
    private readonly Dictionary<string, long> gilByTerritory = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> xpByJob = new(StringComparer.Ordinal);
    private readonly ReadOnlyDictionary<string, long> readOnlyGilByTerritory;
    private readonly ReadOnlyDictionary<string, long> readOnlyXpByJob;
    private int firstGain;
    private TimeSpan? previousTimestamp;
    private bool hasBaseline;

    public Tracker()
    {
        readOnlyGilByTerritory = new(gilByTerritory);
        readOnlyXpByJob = new(xpByJob);
    }

    public double ActiveSeconds { get; private set; }
    public ulong CharacterId { get; private set; }
    public long CurrentGil { get; private set; }
    public long GilEarned { get; private set; }
    public long GilSpent { get; private set; }
    public long XpEarned { get; private set; }
    public double HistoryStartSeconds => Math.Max(0, ActiveSeconds - RetainedHistorySeconds);
    public IReadOnlyDictionary<string, long> GilByTerritory => readOnlyGilByTerritory;
    public IReadOnlyDictionary<string, long> XpByJob => readOnlyXpByJob;

    public void Sample(GameSample sample, TimeSpan timestamp)
    {
        ArgumentNullException.ThrowIfNull(sample);
        if (sample.CharacterId == 0 || sample.Gil < 0 || timestamp < TimeSpan.Zero)
        {
            Suspend(timestamp);
            return;
        }

        if (CharacterId != 0 && CharacterId != sample.CharacterId) Reset();
        CharacterId = sample.CharacterId;

        var elapsed = previousTimestamp.HasValue ? (timestamp - previousTimestamp.Value).TotalSeconds : 0;
        if (!hasBaseline || elapsed < 0 || elapsed > MaximumSampleGapSeconds)
        {
            SetBaseline(sample, timestamp);
            return;
        }

        ActiveSeconds += elapsed;
        var difference = sample.Gil - CurrentGil;
        var earned = Math.Max(0, difference);
        var spent = Math.Max(0, -difference);
        long xp = 0;

        // A shared class/job experience index is counted once, even if a caller
        // accidentally includes both the class and its job in the same snapshot.
        var observedKeys = new HashSet<int>();
        foreach (var reading in sample.Experience)
        {
            if (reading.TotalXp < 0 || !observedKeys.Add(reading.Key)) continue;
            if (experience.TryGetValue(reading.Key, out var before) && reading.TotalXp > before)
            {
                var gained = reading.TotalXp - before;
                xp += gained;
                AddTo(xpByJob, string.IsNullOrWhiteSpace(reading.Name) ? "Unknown job" : reading.Name, gained);
            }
        }

        GilEarned += earned;
        GilSpent += spent;
        XpEarned += xp;
        if (earned > 0)
            AddTo(gilByTerritory, string.IsNullOrWhiteSpace(sample.Territory) ? "Unknown area" : sample.Territory, earned);
        if (earned != 0 || spent != 0 || xp != 0)
            gains.Add(new Gain(ActiveSeconds, earned, spent, xp));
        SetBaseline(sample, timestamp, preserveHighWater: true);
        PruneHistory();
    }

    /// <summary>Break continuity immediately; the next available sample is only a baseline.</summary>
    public void Suspend(TimeSpan timestamp)
    {
        hasBaseline = false;
        previousTimestamp = null;
        experience.Clear();
    }

    public void Reset()
    {
        ActiveSeconds = 0;
        CharacterId = 0;
        CurrentGil = 0;
        GilEarned = 0;
        GilSpent = 0;
        XpEarned = 0;
        gains.Clear();
        firstGain = 0;
        gilByTerritory.Clear();
        xpByJob.Clear();
        Suspend(TimeSpan.Zero);
    }

    /// <param name="windowSeconds">Zero means the whole session; positive values use retained history.</param>
    public RateSummary GetRates(double windowSeconds = 300)
    {
        ValidateWindow(windowSeconds);
        if (windowSeconds == 0)
            return MakeRates(ActiveSeconds, GilEarned, GilSpent, XpEarned);

        var start = Math.Max(HistoryStartSeconds, ActiveSeconds - windowSeconds);
        long earned = 0, spent = 0, xp = 0;
        for (var i = gains.Count - 1; i >= firstGain; i--)
        {
            var gain = gains[i];
            if (IsBeforeRange(gain.Seconds, start)) break;
            earned += gain.GilEarned;
            spent += gain.GilSpent;
            xp += gain.XpEarned;
        }
        return MakeRates(ActiveSeconds - start, earned, spent, xp);
    }

    /// <summary>
    /// Returns consecutive minute bins, including empty ones. Range endpoints use
    /// (start, end] so a gain at a minute boundary belongs to the completed minute.
    /// Session charts retain at most 24 active hours; session totals remain complete.
    /// </summary>
    public IReadOnlyList<ChartBucket> GetBuckets(double windowSeconds = 300)
    {
        ValidateWindow(windowSeconds);
        if (ActiveSeconds <= 0) return Array.Empty<ChartBucket>();
        var start = windowSeconds == 0 ? HistoryStartSeconds : Math.Max(HistoryStartSeconds, ActiveSeconds - windowSeconds);
        var firstMinute = (long)Math.Floor(start / 60);
        var count = (int)(Math.Ceiling(ActiveSeconds / 60) - firstMinute);
        var earned = new long[count];
        var spent = new long[count];
        var xp = new long[count];

        for (var i = gains.Count - 1; i >= firstGain; i--)
        {
            var gain = gains[i];
            if (IsBeforeRange(gain.Seconds, start)) break;
            var index = gain.Seconds == 0 ? 0 : (int)(Math.Ceiling(gain.Seconds / 60) - 1 - firstMinute);
            if (index < 0 || index >= count) continue;
            earned[index] += gain.GilEarned;
            spent[index] += gain.GilSpent;
            xp[index] += gain.XpEarned;
        }

        var result = new ChartBucket[count];
        for (var i = 0; i < count; i++)
        {
            var minuteStart = (firstMinute + i) * 60;
            var binStart = Math.Max(start, minuteStart);
            var binEnd = Math.Min(ActiveSeconds, minuteStart + 60);
            result[i] = new ChartBucket(binStart, binEnd - binStart, earned[i], spent[i], xp[i]);
        }
        return result;
    }

    private void SetBaseline(GameSample sample, TimeSpan timestamp, bool preserveHighWater = false)
    {
        CurrentGil = sample.Gil;
        previousTimestamp = timestamp;
        hasBaseline = true;
        var nextExperience = new Dictionary<int, long>();
        foreach (var reading in sample.Experience)
        {
            if (reading.TotalXp < 0) continue;
            var total = preserveHighWater && experience.TryGetValue(reading.Key, out var before)
                ? Math.Max(before, reading.TotalXp) : reading.TotalXp;
            nextExperience.TryAdd(reading.Key, total);
        }
        experience.Clear();
        foreach (var reading in nextExperience) experience.Add(reading.Key, reading.Value);
    }

    private void PruneHistory()
    {
        var oldest = HistoryStartSeconds;
        while (oldest > 0 && firstGain < gains.Count && gains[firstGain].Seconds <= oldest) firstGain++;
        if (firstGain > 1024 && firstGain >= gains.Count / 2)
        {
            gains.RemoveRange(0, firstGain);
            firstGain = 0;
        }
    }

    private static RateSummary MakeRates(double seconds, long earned, long spent, long xp) =>
        new(seconds > 0 ? earned * 3600d / seconds : 0,
            seconds > 0 ? xp * 3600d / seconds : 0, seconds, earned, spent, xp);

    private static void ValidateWindow(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0)
            throw new ArgumentOutOfRangeException(nameof(seconds), "Use zero for a session or a positive finite range.");
    }

    private static bool IsBeforeRange(double timestamp, double start) => timestamp < start || (start > 0 && timestamp == start);

    private static void AddTo(Dictionary<string, long> target, string key, long amount) =>
        target[key] = target.GetValueOrDefault(key) + amount;

    private sealed record Gain(double Seconds, long GilEarned, long GilSpent, long XpEarned);
}
