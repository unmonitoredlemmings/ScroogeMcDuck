using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Dalamud.Bindings.ImGui;
using ScroogeMcDuck.Core;

namespace ScroogeMcDuck.Windows;

internal static class UiStyle
{
    private static readonly ConditionalWeakTable<Tracker, RateCache> RateCaches = new();
    internal static readonly Vector4 Gold = new(1f, 0.77f, 0.30f, 1);
    internal static readonly Vector4 Blue = new(0.38f, 0.78f, 1f, 1);
    internal static readonly Vector4 Muted = new(0.66f, 0.69f, 0.75f, 1);
    internal static readonly Vector4 Green = new(0.40f, 0.86f, 0.66f, 1);
    internal static readonly Vector4 Red = new(1f, 0.49f, 0.45f, 1);

    internal static string Number(double value) => value.ToString("N0", CultureInfo.CurrentCulture);
    internal static string Compact(double value) => value switch
    {
        >= 1_000_000_000 => $"{value / 1_000_000_000:0.##}b",
        >= 1_000_000 => $"{value / 1_000_000:0.##}m",
        >= 10_000 => $"{value / 1_000:0.#}k",
        _ => Number(value),
    };

    internal static string Duration(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return time.TotalHours >= 1 ? $"{(int)time.TotalHours}h {time.Minutes:00}m" : $"{time.Minutes}m {time.Seconds:00}s";
    }

    internal static string Period(int minutes) => minutes == 0 ? "Entire session" : $"Last {minutes} active minute{(minutes == 1 ? "" : "s")}";

    internal static void InvalidateRates(Tracker tracker) => RateCaches.Remove(tracker);

    // All windows share one result until the tracker or selected period changes.
    // This keeps rendering at high frame rates independent of session history length.
    internal static RateSummary Rates(Plugin plugin)
    {
        var tracker = plugin.Tracker;
        var cache = RateCaches.GetValue(tracker, static _ => new RateCache());
        var key = (tracker.CharacterId, tracker.ActiveSeconds, tracker.GilEarned, tracker.GilSpent, tracker.XpEarned, plugin.Config.RateWindowMinutes);
        if (cache.Value == null || cache.Key != key)
        {
            cache.Key = key;
            cache.Value = tracker.GetRates(plugin.Config.RateWindowMinutes * 60);
        }
        return cache.Value;
    }

    private sealed class RateCache
    {
        internal (ulong Character, double Seconds, long Gil, long Spent, long Xp, int Period) Key;
        internal RateSummary? Value;
    }

    internal static void MutedText(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    internal static void Rule()
    {
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
    }
}
