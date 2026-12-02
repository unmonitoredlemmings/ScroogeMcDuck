using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace ScroogeMcDuck.Windows;

internal sealed class MainWindow : Window
{
    private readonly Plugin plugin;
    private bool confirmingReset;

    internal MainWindow(Plugin plugin) : base("Scrooge McDuck###ScroogeMcDuck.Main")
    {
        this.plugin = plugin;
        Size = new Vector2(570, 570);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(440, 390),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void OnOpen() => UiStyle.InvalidateRates(plugin.Tracker);

    public override void Draw()
    {
        var tracker = plugin.Tracker;
        var config = plugin.Config;
        var rates = UiStyle.Rates(plugin);

        ImGui.TextColored(UiStyle.Gold, "SCROOGE McDUCK");
        UiStyle.MutedText("Keep an eye on your growing fortune.");
        ImGui.Spacing();
        ImGui.PushStyleColor(ImGuiCol.Text, config.Paused ? UiStyle.Gold : UiStyle.Green);
        ImGui.TextWrapped(plugin.Status);
        ImGui.PopStyleColor();
        ImGui.TextUnformatted($"Active session time: {UiStyle.Duration(tracker.ActiveSeconds)}");

        UiStyle.Rule();
        if (ImGui.BeginTable("Rates", 2, ImGuiTableFlags.SizingStretchSame))
        {
            ImGui.TableNextColumn();
            ImGui.TextColored(UiStyle.Gold, "GIL / HOUR");
            ImGui.TextUnformatted(UiStyle.Number(rates.GilPerHour));
            if (ImGui.Button("Gil breakdown", new Vector2(-1, 0))) plugin.OpenGil();
            ImGui.TableNextColumn();
            ImGui.TextColored(UiStyle.Blue, "XP / HOUR");
            ImGui.TextUnformatted(UiStyle.Number(rates.XpPerHour));
            if (ImGui.Button("XP breakdown", new Vector2(-1, 0))) plugin.OpenXp();
            ImGui.EndTable();
        }
        ImGui.Spacing();
        ImGui.SetNextItemWidth(240);
        if (ImGui.BeginCombo("Rate period", UiStyle.Period(config.RateWindowMinutes)))
        {
            foreach (var minutes in new[] { 1, 5, 15, 60, 0 })
            {
                if (!ImGui.Selectable(UiStyle.Period(minutes), config.RateWindowMinutes == minutes)) continue;
                config.RateWindowMinutes = minutes;
                plugin.Save();
            }
            ImGui.EndCombo();
        }
        UiStyle.MutedText($"Rates use {UiStyle.Duration(rates.Seconds)} of observed play. Paused and unavailable time is excluded.");

        UiStyle.Rule();
        ImGui.TextUnformatted("This session");
        if (ImGui.BeginTable("SessionTotals", 2, ImGuiTableFlags.SizingStretchSame))
        {
            Total("Gil earned", tracker.GilEarned, UiStyle.Gold);
            Total("XP earned", tracker.XpEarned, UiStyle.Blue);
            Total("Gil spent", tracker.GilSpent, UiStyle.Muted);
            Total("Net gil", tracker.GilEarned - tracker.GilSpent, UiStyle.Green);
            ImGui.EndTable();
        }
        UiStyle.MutedText($"Current wallet: {UiStyle.Number(tracker.CurrentGil)} gil");

        UiStyle.Rule();
        var overlay = config.ShowOverlay;
        if (ImGui.Checkbox("Show floating rate window", ref overlay)) plugin.SetOverlay(overlay);
        UiStyle.MutedText("Move its title bar and drag its lower-right corner to resize while playing.");
        var opacity = config.OverlayOpacity;
        ImGui.SetNextItemWidth(240);
        if (ImGui.SliderFloat("Window opacity", ref opacity, 0.25f, 1f, "%.2f")) config.OverlayOpacity = opacity;
        if (ImGui.IsItemDeactivatedAfterEdit()) plugin.Save();

        UiStyle.Rule();
        if (ImGui.Button(config.Paused ? "Resume tracking" : "Pause tracking")) plugin.SetPaused(!config.Paused);
        ImGui.SameLine();
        if (ImGui.Button("New session")) confirmingReset = true;
        if (confirmingReset)
        {
            ImGui.TextWrapped("Clear this session's totals and charts?");
            if (ImGui.Button("Clear session"))
            {
                plugin.ResetSession();
                confirmingReset = false;
            }
            ImGui.SameLine();
            if (ImGui.Button("Keep session")) confirmingReset = false;
        }
        UiStyle.MutedText("/scrooge opens this window. Tracking continues when windows are closed.");
        if (ImGui.CollapsingHeader("How tracking works"))
        {
            UiStyle.MutedText("Gil earned is positive movement in your character's wallet; spending is tracked separately. Transfers also count. Simultaneous gains and spending can cancel between samples.");
            UiStyle.MutedText("XP tracks standard class/job experience, including level-ups. Special progression currencies are not included. Pie charts group gil by the area observed and XP by class/job.");
            UiStyle.MutedText("Sessions reset when changing characters or reloading the addon. Settings and window placement are remembered. Time charts retain up to 24 hours; session totals continue beyond that.");
        }
    }

    private static void Total(string label, long amount, Vector4 color)
    {
        ImGui.TableNextColumn();
        ImGui.TextColored(color, $"{label}: {UiStyle.Number(amount)}");
    }
}
