using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace ScroogeMcDuck.Windows;

internal sealed class BreakdownWindow : Window
{
    private readonly Plugin plugin;
    private readonly bool isGil;
    private static readonly string[] Modes = ["Bar graph", "Pie chart", "Line graph"];
    private (ulong Character, double Seconds, long Earned, int Period) chartKey = (0, -1, -1, -1);
    private IReadOnlyList<ChartPoint> chartPoints = Array.Empty<ChartPoint>();

    internal BreakdownWindow(Plugin plugin, bool isGil)
        : base(isGil ? "Gil breakdown###ScroogeMcDuck.Gil" : "Experience breakdown###ScroogeMcDuck.Xp")
    {
        this.plugin = plugin;
        this.isGil = isGil;
        Size = new Vector2(720, 550);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 380),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void OnOpen()
    {
        chartKey = (0, -1, -1, -1);
        UiStyle.InvalidateRates(plugin.Tracker);
    }

    public override void Draw()
    {
        var config = plugin.Config;
        var tracker = plugin.Tracker;
        var unit = isGil ? "gil" : "XP";
        var color = isGil ? UiStyle.Gold : UiStyle.Blue;
        var rates = UiStyle.Rates(plugin);
        ImGui.TextColored(color, isGil ? "YOUR GROWING FORTUNE" : "YOUR EXPERIENCE, OVER TIME");
        ImGui.TextUnformatted($"{UiStyle.Number(isGil ? rates.GilPerHour : rates.XpPerHour)} {unit} / hour");
        UiStyle.MutedText(UiStyle.Period(config.RateWindowMinutes));
        ImGui.Spacing();
        var mode = Math.Clamp(isGil ? config.GilChartMode : config.XpChartMode, 0, 2);
        ImGui.SetNextItemWidth(170);
        if (ImGui.BeginCombo("Display", Modes[mode]))
        {
            for (var i = 0; i < Modes.Length; i++)
            {
                if (!ImGui.Selectable(Modes[i], mode == i)) continue;
                mode = i;
                if (isGil) config.GilChartMode = i;
                else config.XpChartMode = i;
                plugin.Save();
            }
            ImGui.EndCombo();
        }
        UiStyle.Rule();
        if (mode == 1)
        {
            ImGui.TextUnformatted(isGil ? "Session gil earned by area" : "Session XP earned by class/job");
            UiStyle.MutedText("Share of all earnings in this session. Hover a slice for details.");
            ChartRenderer.Pie(isGil ? tracker.GilByTerritory : tracker.XpByJob, unit);
        }
        else
        {
            ImGui.TextUnformatted($"{unit} / hour by active time");
            var nextKey = (tracker.CharacterId, tracker.ActiveSeconds, isGil ? tracker.GilEarned : tracker.XpEarned, config.RateWindowMinutes);
            if (chartKey != nextKey)
            {
                chartKey = nextKey;
                var buckets = tracker.GetBuckets(config.RateWindowMinutes * 60);
                chartPoints = ChartRenderer.PrepareTimeChart(buckets.Where(x => x.DurationSeconds > 0)
                    .Select(x => new ChartPoint(x.StartSeconds, x.DurationSeconds, isGil ? x.GilEarned : x.XpEarned)).ToArray());
            }
            ChartRenderer.TimeChart(chartPoints, mode == 0, unit, color);
            UiStyle.MutedText("Each point is that interval's earnings scaled to an hourly rate. Hover to inspect. Short intervals can fluctuate sharply.");
            if (config.RateWindowMinutes == 0)
                UiStyle.MutedText("Time chart shows up to the latest 24 hours of active play; the headline rate uses the entire session.");
        }
        UiStyle.Rule();
        ImGui.TextUnformatted($"Session earned: {UiStyle.Number(isGil ? tracker.GilEarned : tracker.XpEarned)} {unit}");
        if (isGil)
            UiStyle.MutedText($"Spent: {UiStyle.Number(tracker.GilSpent)} gil   |   Net: {UiStyle.Number(tracker.GilEarned - tracker.GilSpent)} gil");
        UiStyle.MutedText(isGil
            ? "Wallet increases include transfers. Areas describe where a change was observed, not its exact reward source."
            : "Standard class/job XP, including level-ups. Shared class/job experience is counted once.");
    }
}

internal readonly record struct ChartPoint(double Start, double Duration, long Earned)
{
    internal double Rate => Duration > 0 ? Earned * 3600d / Duration : 0;
}

internal static class ChartRenderer
{
    private static readonly Vector4[] Palette =
    [
        UiStyle.Gold, UiStyle.Blue, UiStyle.Green,
        new(0.83f, 0.57f, 1f, 1), new(1f, 0.51f, 0.51f, 1),
        new(0.36f, 0.86f, 0.86f, 1), new(1f, 0.65f, 0.38f, 1), UiStyle.Muted,
    ];

    internal static IReadOnlyList<ChartPoint> PrepareTimeChart(IReadOnlyList<ChartPoint> source)
    {
        // Keep long sessions legible by combining adjacent intervals, preserving earned totals and duration.
        var points = new List<ChartPoint>();
        var stride = Math.Max(1, (int)Math.Ceiling(source.Count / 90d));
        for (var i = 0; i < source.Count; i += stride)
        {
            var count = Math.Min(stride, source.Count - i);
            var duration = 0d;
            var earned = 0L;
            for (var j = i; j < i + count; j++)
            {
                duration += source[j].Duration;
                earned += source[j].Earned;
            }
            points.Add(new ChartPoint(source[i].Start, duration, earned));
        }
        return points;
    }

    internal static void TimeChart(IReadOnlyList<ChartPoint> points, bool bars, string unit, Vector4 color)
    {
        var origin = ImGui.GetCursorScreenPos();
        var size = new Vector2(Math.Max(250, ImGui.GetContentRegionAvail().X),
            Math.Clamp(ImGui.GetContentRegionAvail().Y - 115, 150, 360));
        ImGui.InvisibleButton("##TimeChart", size);
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        var plotMin = origin + new Vector2(61, 12);
        var plotMax = origin + size - new Vector2(12, 34);
        var plotSize = plotMax - plotMin;
        var high = Math.Max(4, points.Count == 0 ? 4 : points.Max(x => x.Rate) * 1.12);
        var gridColor = ImGui.GetColorU32(new Vector4(1, 1, 1, 0.10f));
        var textColor = ImGui.GetColorU32(UiStyle.Muted);
        var graphColor = ImGui.GetColorU32(color);
        for (var tick = 0; tick <= 4; tick++)
        {
            var y = plotMax.Y - plotSize.Y * tick / 4;
            draw.AddLine(new Vector2(plotMin.X, y), new Vector2(plotMax.X, y), gridColor, 1);
            draw.AddText(new Vector2(origin.X, y - 7), textColor, UiStyle.Compact(high * tick / 4));
        }
        if (points.Count == 0)
        {
            draw.AddText(plotMin + new Vector2(12, plotSize.Y / 2), textColor, "Waiting for observed play time...");
            return;
        }

        var first = points[0].Start;
        var last = points[^1].Start + points[^1].Duration;
        var range = Math.Max(0.001, last - first);
        Vector2 Position(ChartPoint point) => new(
            plotMin.X + (float)((point.Start + point.Duration / 2 - first) / range) * plotSize.X,
            plotMax.Y - (float)(point.Rate / high) * plotSize.Y);

        Vector2? previous = null;
        foreach (var point in points)
        {
            var p = Position(point);
            if (bars)
            {
                var left = plotMin.X + (float)((point.Start - first) / range) * plotSize.X;
                var right = plotMin.X + (float)((point.Start + point.Duration - first) / range) * plotSize.X;
                if (point.Earned > 0)
                    draw.AddRectFilled(new Vector2(left + 1, p.Y), new Vector2(Math.Max(left + 2, right - 1), plotMax.Y), graphColor, 2);
            }
            else
            {
                if (previous is { } before) draw.AddLine(before, p, graphColor, 2.5f);
                draw.AddCircleFilled(p, points.Count < 30 ? 3 : 2, graphColor);
                previous = p;
            }
        }
        draw.AddText(new Vector2(plotMin.X, plotMax.Y + 9), textColor, UiStyle.Duration(first));
        var endLabel = UiStyle.Duration(last);
        draw.AddText(new Vector2(plotMax.X - ImGui.CalcTextSize(endLabel).X, plotMax.Y + 9), textColor, endLabel);
        if (hovered)
        {
            var mouse = ImGui.GetMousePos();
            if (mouse.X >= plotMin.X && mouse.X <= plotMax.X && mouse.Y >= plotMin.Y && mouse.Y <= plotMax.Y)
            {
                var time = first + (mouse.X - plotMin.X) / plotSize.X * range;
                var point = points.FirstOrDefault(x => time >= x.Start && time <= x.Start + x.Duration, points[^1]);
                var p = Position(point);
                draw.AddLine(new Vector2(p.X, plotMin.Y), new Vector2(p.X, plotMax.Y), textColor, 1);
                ImGui.BeginTooltip();
                ImGui.TextUnformatted($"Active time: {UiStyle.Duration(point.Start)} - {UiStyle.Duration(point.Start + point.Duration)}");
                ImGui.TextUnformatted($"Earned: {UiStyle.Number(point.Earned)} {unit}");
                ImGui.TextUnformatted($"Rate: {UiStyle.Number(point.Rate)} {unit} / hour");
                ImGui.EndTooltip();
            }
        }
    }

    internal static void Pie(IReadOnlyDictionary<string, long> breakdown, string unit)
    {
        var all = breakdown.Where(x => x.Value > 0).OrderByDescending(x => x.Value).ToArray();
        var total = all.Sum(x => x.Value);
        if (total == 0)
        {
            ImGui.Spacing();
            UiStyle.MutedText($"No {unit} earned yet. Your first gain will appear here.");
            ImGui.Dummy(new Vector2(1, 100));
            return;
        }
        var slices = all.Take(7).ToList();
        if (all.Length > 7) slices.Add(new KeyValuePair<string, long>("Other", all.Skip(7).Sum(x => x.Value)));
        var size = new Vector2(ImGui.GetContentRegionAvail().X, 205);
        var origin = ImGui.GetCursorScreenPos();
        var center = origin + size / 2;
        const float radius = 91;
        ImGui.InvisibleButton("##PieChart", size);
        var hovered = ImGui.IsItemHovered();
        var mouse = ImGui.GetMousePos() - center;
        var angle = Math.Atan2(mouse.Y, mouse.X) + Math.PI / 2;
        if (angle < 0) angle += Math.Tau;
        var inside = hovered && mouse.LengthSquared() <= radius * radius;
        var draw = ImGui.GetWindowDrawList();
        var start = 0d;
        for (var i = 0; i < slices.Count; i++)
        {
            var slice = slices[i];
            var end = start + slice.Value / (double)total * Math.Tau;
            var active = inside && angle >= start && angle < end;
            var color = Palette[i];
            if (active) color = Vector4.Min(Vector4.One, color + new Vector4(0.13f, 0.13f, 0.13f, 0));
            var packed = ImGui.GetColorU32(color);
            var segments = Math.Max(2, (int)Math.Ceiling((end - start) * 30));
            // A triangle fan handles slices greater than 180 degrees without convex-polygon artifacts.
            for (var segment = 0; segment < segments; segment++)
            {
                var a = start + (end - start) * segment / segments - Math.PI / 2;
                var b = start + (end - start) * (segment + 1) / segments - Math.PI / 2;
                draw.AddTriangleFilled(center,
                    center + new Vector2((float)Math.Cos(a), (float)Math.Sin(a)) * radius,
                    center + new Vector2((float)Math.Cos(b), (float)Math.Sin(b)) * radius, packed);
            }
            if (active)
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted(slice.Key);
                ImGui.TextUnformatted($"{UiStyle.Number(slice.Value)} {unit} ({slice.Value / (double)total:P1})");
                ImGui.EndTooltip();
            }
            start = end;
        }
        if (ImGui.BeginTable("PieLegend", 2, ImGuiTableFlags.SizingStretchProp))
        {
            for (var i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                ImGui.TableNextColumn();
                ImGui.PushStyleColor(ImGuiCol.Text, Palette[i]);
                ImGui.TextWrapped(slice.Key);
                ImGui.PopStyleColor();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted($"{UiStyle.Number(slice.Value)} {unit}  ({slice.Value / (double)total:P1})");
            }
            ImGui.EndTable();
        }
    }
}
