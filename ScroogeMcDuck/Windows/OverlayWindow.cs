using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace ScroogeMcDuck.Windows;

internal sealed class OverlayWindow : Window
{
    private readonly Plugin plugin;

    internal OverlayWindow(Plugin plugin) : base("Scrooge McDuck###ScroogeMcDuck.Overlay")
    {
        this.plugin = plugin;
        Size = new Vector2(260, 260);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(220, 220),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
    }

    public override void PreDraw() => ImGui.SetNextWindowBgAlpha(plugin.Config.OverlayOpacity);
    public override void OnOpen() => UiStyle.InvalidateRates(plugin.Tracker);
    public override void OnClose() => plugin.SetOverlay(false);

    public override void Draw()
    {
        var config = plugin.Config;
        var rates = UiStyle.Rates(plugin);
        var available = ImGui.GetContentRegionAvail();
        var scale = Math.Clamp(Math.Min(available.X / 190f, available.Y / 180f), 1, 2f);
        ImGui.TextColored(UiStyle.Gold, "GIL / HOUR");
        Rate(rates.GilPerHour, scale, UiStyle.Gold);
        ImGui.Spacing();
        ImGui.TextColored(UiStyle.Blue, "XP / HOUR");
        Rate(rates.XpPerHour, scale, UiStyle.Blue);
        ImGui.Separator();
        UiStyle.MutedText(UiStyle.Period(config.RateWindowMinutes));
        if (config.Paused) ImGui.TextColored(UiStyle.Gold, "PAUSED");
        else
        {
            UiStyle.MutedText(plugin.Status == "Tracking" ? "Tracking" : "Waiting for data");
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted(plugin.Status);
                ImGui.EndTooltip();
            }
        }
        if (ImGui.SmallButton("Details")) plugin.OpenMain();
        ImGui.SameLine();
        if (ImGui.SmallButton(config.Paused ? "Resume" : "Pause")) plugin.SetPaused(!config.Paused);
    }

    private static void Rate(double rate, float scale, Vector4 color)
    {
        ImGui.SetWindowFontScale(scale);
        ImGui.TextColored(color, UiStyle.Compact(rate));
        ImGui.SetWindowFontScale(1);
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.TextUnformatted($"{UiStyle.Number(rate)} per hour");
            ImGui.EndTooltip();
        }
    }
}
