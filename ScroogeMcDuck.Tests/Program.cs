using ScroogeMcDuck.Core;

var checks = new (string Name, Action Run)[]
{
    ("The opening wallet and earned levels establish a baseline", () =>
    {
        var tracker = new Tracker();
        tracker.Sample(Sample(gil: 1_000_000, xp: 500_000), At(100));
        Equal(0, tracker.GilEarned); Equal(0, tracker.XpEarned); Equal(0, tracker.ActiveSeconds);
        Equal(1_000_000, tracker.CurrentGil); Equal(0, tracker.GetRates().GilPerHour);
        Require(tracker.GetBuckets().Count == 0, "A baseline is not a timed bucket.");
    }),
    ("Gil income and spending are separate and rates use gross income", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_100, xp: 20), At(5));
        tracker.Sample(Sample(gil: 1_060, xp: 30), At(10));
        Equal(100, tracker.GilEarned); Equal(40, tracker.GilSpent); Equal(30, tracker.XpEarned);
        var rate = tracker.GetRates();
        Equal(36_000, rate.GilPerHour); Equal(10_800, rate.XpPerHour); Equal(10, rate.Seconds);
    }),
    ("Idle tracked time lowers the rolling rate until old gains expire", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_100), At(1));
        Advance(tracker, 2, 60, Sample(gil: 1_100));
        Equal(6_000, tracker.GetRates(60).GilPerHour);
        tracker.Sample(Sample(gil: 1_100), At(61));
        Equal(0, tracker.GetRates(60).GilPerHour);
        Equal(100, tracker.GetRates(0).GilEarned);
    }),
    ("Levels and multiple levels use cumulative experience", () =>
    {
        var tracker = NewTracker(xp: 950);
        tracker.Sample(Sample(xp: 1_050), At(1)); // Finish a 1,000-XP level, then earn 50.
        tracker.Sample(Sample(xp: 7_500), At(2)); // A reward crosses several more levels.
        Equal(6_550, tracker.XpEarned);
    }),
    ("Job switching does not reinterpret another job's progress", () =>
    {
        var tracker = new Tracker();
        tracker.Sample(Multi([new(1, "Paladin", 900), new(2, "Scholar", 5_000)]), At(0));
        tracker.Sample(Multi([new(1, "Paladin", 1_100), new(2, "Scholar", 5_000)]), At(1));
        tracker.Sample(Multi([new(2, "Scholar", 5_100), new(1, "Paladin", 1_100)]), At(2));
        Equal(300, tracker.XpEarned);
        Equal(200, tracker.XpByJob["Paladin"]); Equal(100, tracker.XpByJob["Scholar"]);
    }),
    ("Shared class and job pool keys cannot double count XP", () =>
    {
        var tracker = new Tracker();
        tracker.Sample(Multi([new(1, "Arcanist", 100), new(1, "Summoner", 100)]), At(0));
        tracker.Sample(Multi([new(1, "Arcanist", 150), new(1, "Summoner", 150)]), At(1));
        Equal(50, tracker.XpEarned);
    }),
    ("XP counter rollback and recovery do not award the same XP twice", () =>
    {
        var tracker = NewTracker(xp: 1_000);
        tracker.Sample(Sample(xp: 1_100), At(1));
        tracker.Sample(Sample(xp: 20), At(2));
        tracker.Sample(Sample(xp: 1_100), At(3));
        tracker.Sample(Sample(xp: 1_150), At(4));
        Equal(150, tracker.XpEarned);
    }),
    ("A missing XP pool baselines when it becomes available again", () =>
    {
        var tracker = NewTracker(xp: 100);
        tracker.Sample(Multi([]), At(1));
        tracker.Sample(Sample(xp: 1_000), At(2));
        tracker.Sample(Sample(xp: 1_010), At(3));
        Equal(10, tracker.XpEarned);
    }),
    ("Pause excludes unobserved earnings and time", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_010, xp: 10), At(1));
        tracker.Suspend(At(2));
        tracker.Sample(Sample(gil: 50_000, xp: 90_000), At(1_000));
        tracker.Sample(Sample(gil: 50_010, xp: 90_010), At(1_001));
        Equal(2, tracker.ActiveSeconds); Equal(20, tracker.GilEarned); Equal(20, tracker.XpEarned);
    }),
    ("Long stalls establish a fresh baseline", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 2_000, xp: 100), At(6));
        tracker.Sample(Sample(gil: 2_010, xp: 110), At(7));
        Equal(1, tracker.ActiveSeconds); Equal(10, tracker.GilEarned); Equal(10, tracker.XpEarned);
    }),
    ("Exactly five seconds is still an observed interval", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_010), At(5));
        Equal(5, tracker.ActiveSeconds); Equal(10, tracker.GilEarned);
    }),
    ("A reversed clock cannot create negative duration or phantom income", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_010), At(1));
        tracker.Sample(Sample(gil: 5_000), At(0));
        tracker.Sample(Sample(gil: 5_010), At(1));
        Equal(2, tracker.ActiveSeconds); Equal(20, tracker.GilEarned);
    }),
    ("Changing character starts a separate session", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_100, xp: 100), At(1));
        tracker.Sample(Sample(gil: 80_000, xp: 700_000, character: 2), At(2));
        Equal(2, tracker.CharacterId); Equal(0, tracker.ActiveSeconds);
        Equal(0, tracker.GilEarned); Equal(0, tracker.XpEarned);
        Require(tracker.GilByTerritory.Count == 0 && tracker.XpByJob.Count == 0, "Old character breakdowns must be cleared.");
    }),
    ("Invalid identity breaks continuity without clearing a session", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_010), At(1));
        tracker.Sample(Sample(gil: 0, character: 0), At(2));
        tracker.Sample(Sample(gil: 1_500), At(3));
        Equal(10, tracker.GilEarned); Equal(1, tracker.ActiveSeconds);
    }),
    ("Manual reset clears all session state", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_010, xp: 10), At(1));
        tracker.Reset();
        Equal(0, tracker.CharacterId); Equal(0, tracker.CurrentGil); Equal(0, tracker.ActiveSeconds);
        Equal(0, tracker.GilEarned); Equal(0, tracker.GilSpent); Equal(0, tracker.XpEarned);
        Require(tracker.GetBuckets().Count == 0, "Reset removes chart history.");
        tracker.Sample(Sample(gil: 30_000, xp: 100_000), At(20));
        Equal(0, tracker.GilEarned); Equal(0, tracker.XpEarned);
    }),
    ("Minute boundaries and partial buckets preserve exact event totals", () =>
    {
        var tracker = NewTracker();
        Advance(tracker, 1, 59, Sample());
        tracker.Sample(Sample(gil: 1_060), At(60));
        tracker.Sample(Sample(gil: 1_070), At(61));
        Advance(tracker, 62, 90, Sample(gil: 1_070));
        var full = tracker.GetBuckets(0);
        Require(full.Count == 2, "Ninety seconds needs two buckets.");
        Equal(60, full[0].DurationSeconds); Equal(60, full[0].GilEarned);
        Equal(30, full[1].DurationSeconds); Equal(10, full[1].GilEarned);
        var clipped = tracker.GetBuckets(45);
        Equal(45, clipped[0].StartSeconds); Equal(15, clipped[0].DurationSeconds);
        Equal(60, clipped[0].GilEarned); // Income is not prorated when clipping the first minute.
        Equal(70, tracker.GetRates(45).GilEarned);
    }),
    ("Empty minutes remain on the chart", () =>
    {
        var tracker = NewTracker();
        Advance(tracker, 1, 180, Sample());
        var buckets = tracker.GetBuckets(0);
        Require(buckets.Count == 3 && buckets.All(x => x.GilEarned == 0), "Idle time needs zero-valued bins.");
        Equal(180, buckets.Sum(x => x.DurationSeconds));
    }),
    ("Rate windows expire at exact timestamps rather than whole minutes", () =>
    {
        var tracker = NewTracker();
        Advance(tracker, 1, 29, Sample());
        tracker.Sample(Sample(gil: 1_010), At(30));
        tracker.Sample(Sample(gil: 1_030), At(31));
        Advance(tracker, 32, 90, Sample(gil: 1_030));
        Equal(20, tracker.GetRates(60).GilEarned);
        Equal(20, tracker.GetBuckets(60).Sum(x => x.GilEarned));
    }),
    ("Long sessions retain bounded chart time and complete lifetime totals", () =>
    {
        var tracker = NewTracker();
        const int duration = 90_000;
        for (var t = 5; t <= duration; t += 5)
            tracker.Sample(Sample(gil: 1_000 + t, xp: t), At(t));
        Equal(duration, tracker.GilEarned); Equal(duration, tracker.XpEarned);
        Equal(86_400, tracker.GetRates(86_400).GilEarned);
        Equal(duration, tracker.GetRates(0).GilEarned);
        Equal(3_600, tracker.HistoryStartSeconds);
        Require(tracker.GetBuckets(0).Count <= 1_441, "History retains at most 24 hours of minute bins.");
        Equal(86_400, tracker.GetBuckets(0).Sum(x => x.GilEarned));
    }),
    ("Territory income breakdowns sum to observed session income", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_100, territory: "Limsa Lominsa"), At(1));
        tracker.Sample(Sample(gil: 1_150, territory: "The Black Shroud"), At(2));
        tracker.Sample(Sample(gil: 1_090, territory: "The Black Shroud"), At(3));
        Equal(100, tracker.GilByTerritory["Limsa Lominsa"]);
        Equal(50, tracker.GilByTerritory["The Black Shroud"]);
        Equal(tracker.GilEarned, tracker.GilByTerritory.Values.Sum());
    }),
    ("Zero-time updates never divide by zero and remain in later rates", () =>
    {
        var tracker = NewTracker();
        tracker.Sample(Sample(gil: 1_010), At(0));
        Equal(0, tracker.GetRates().GilPerHour);
        tracker.Sample(Sample(gil: 1_010), At(1));
        Equal(10, tracker.GetRates().GilEarned);
        Equal(10, tracker.GetBuckets().Sum(x => x.GilEarned));
    }),
    ("Invalid rate ranges are rejected", () =>
    {
        var tracker = NewTracker();
        foreach (var window in new[] { -1d, double.NaN, double.PositiveInfinity })
        {
            Throws<ArgumentOutOfRangeException>(() => tracker.GetRates(window));
            Throws<ArgumentOutOfRangeException>(() => tracker.GetBuckets(window));
        }
    }),
};

var failed = 0;
foreach (var check in checks)
{
    try { check.Run(); Console.WriteLine($"PASS {check.Name}"); }
    catch (Exception error) { failed++; Console.Error.WriteLine($"FAIL {check.Name}: {error.Message}"); }
}
Console.WriteLine($"{checks.Length - failed}/{checks.Length} tracking checks passed.");
return failed == 0 ? 0 : 1;

static Tracker NewTracker(long xp = 0)
{
    var tracker = new Tracker();
    tracker.Sample(Sample(xp: xp), At(0));
    return tracker;
}

static GameSample Sample(long gil = 1_000, long xp = 0, ulong character = 1, string territory = "Test zone") =>
    new(character, gil, [new ExperienceReading(1, "Paladin", xp)], territory);
static GameSample Multi(IReadOnlyList<ExperienceReading> experience) => new(1, 1_000, experience, "Test zone");
static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);
static void Advance(Tracker tracker, int start, int end, GameSample sample)
{
    for (var second = start; second <= end; second++) tracker.Sample(sample, At(second));
}
static void Equal(double expected, double actual)
{
    if (!double.IsFinite(actual) || Math.Abs(expected - actual) > 0.00001)
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
}
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Throws<T>(Action run) where T : Exception
{
    try { run(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
