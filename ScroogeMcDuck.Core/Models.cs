namespace ScroogeMcDuck.Core;

/// <summary>Lifetime XP for one distinct experience group, including completed levels.</summary>
public sealed record ExperienceReading(int Key, string Name, long TotalXp);

/// <summary>A single coherent, available player snapshot.</summary>
public sealed record GameSample(ulong CharacterId, long Gil,
    IReadOnlyList<ExperienceReading> Experience, string Territory);

public sealed record RateSummary(double GilPerHour, double XpPerHour, double Seconds,
    long GilEarned, long GilSpent, long XpEarned);

/// <summary>An active-time minute, clipped at the requested range and current time.</summary>
public sealed record ChartBucket(double StartSeconds, double DurationSeconds,
    long GilEarned, long GilSpent, long XpEarned);
