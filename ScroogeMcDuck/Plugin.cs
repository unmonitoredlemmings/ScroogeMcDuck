using System.Diagnostics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ScroogeMcDuck.Core;
using ScroogeMcDuck.Windows;

namespace ScroogeMcDuck;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static ICondition Conditions { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly object gate = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly WindowSystem windows = new("ScroogeMcDuck");
    private readonly GameReader reader;
    private readonly MainWindow main;
    private readonly BreakdownWindow gil;
    private readonly BreakdownWindow xp;
    private readonly OverlayWindow overlay;
    private TimeSpan lastRead;
    private bool failed;
    private bool disposed;
    internal Configuration Config { get; }
    internal Tracker Tracker { get; } = new();
    internal string Status { get; private set; } = "Waiting for character data.";

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Config.Normalize();
        reader = new GameReader(PlayerState, DataManager, ClientState);
        main = new MainWindow(this);
        gil = new BreakdownWindow(this, true);
        xp = new BreakdownWindow(this, false);
        overlay = new OverlayWindow(this) { IsOpen = Config.ShowOverlay };
        windows.AddWindow(main);
        windows.AddWindow(gil);
        windows.AddWindow(xp);
        windows.AddWindow(overlay);
        Commands.AddHandler("/scrooge", new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Scrooge McDuck. Options: gil, xp, hud, pause, resume.",
        });
        Commands.AddHandler("/scroogemcduck", new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Scrooge McDuck gil and XP tracking.",
        });
        PluginInterface.UiBuilder.Draw += Draw;
        PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi += OpenMain;
        Framework.Update += Update;
    }

    internal void Save()
    {
        Config.Normalize();
        PluginInterface.SavePluginConfig(Config);
    }

    internal void OpenMain() => main.IsOpen = true;
    internal void OpenGil() => gil.IsOpen = true;
    internal void OpenXp() => xp.IsOpen = true;
    internal void SetOverlay(bool visible)
    {
        Config.ShowOverlay = visible;
        overlay.IsOpen = visible;
        Save();
    }

    internal void SetPaused(bool paused)
    {
        lock (gate)
        {
            Config.Paused = paused;
            Tracker.Suspend(clock.Elapsed);
            Status = paused ? "Paused" : "Waiting for a fresh sample.";
            Save();
        }
    }

    internal void ResetSession()
    {
        lock (gate)
        {
            Tracker.Reset();
            Status = Config.Paused ? "Paused" : "Starting a new session.";
        }
    }

    private void OnCommand(string command, string args)
    {
        lock (gate)
        {
            switch (args.Trim().ToLowerInvariant())
            {
                case "gil": OpenGil(); break;
                case "xp": OpenXp(); break;
                case "hud": SetOverlay(!Config.ShowOverlay); break;
                case "pause": SetPaused(true); break;
                case "resume": SetPaused(false); break;
                default: main.Toggle(); break;
            }
        }
    }

    private void Draw()
    {
        lock (gate)
        {
            if (!disposed) windows.Draw();
        }
    }

    private void Update(IFramework framework)
    {
        lock (gate)
        {
            if (disposed) return;
            var now = clock.Elapsed;
            if (now - lastRead < TimeSpan.FromMilliseconds(100)) return;
            lastRead = now;
            try
            {
                if (Config.Paused)
                {
                    Suspend(now, "Paused");
                    return;
                }
                if (!ClientState.IsLoggedIn || !PlayerState.IsLoaded)
                {
                    Suspend(now, "Log in to start tracking.");
                    return;
                }
                if (Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51] || Conditions[ConditionFlag.LoggingOut])
                {
                    Suspend(now, "Loading area - tracking suspended.");
                    return;
                }
                if (!reader.TryRead(out var sample) || sample == null)
                {
                    Suspend(now, "Waiting for character data.");
                    return;
                }
                Tracker.Sample(sample, now);
                Status = "Tracking";
                failed = false;
            }
            catch (Exception ex)
            {
                Suspend(now, "Data unavailable - waiting for a fresh sample.");
                if (!failed) Log.Error(ex, "Scrooge McDuck could not read game data.");
                failed = true;
            }
        }
    }

    private void Suspend(TimeSpan now, string reason)
    {
        Tracker.Suspend(now);
        Status = reason;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            Framework.Update -= Update;
            PluginInterface.UiBuilder.Draw -= Draw;
            PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
            PluginInterface.UiBuilder.OpenConfigUi -= OpenMain;
            Commands.RemoveHandler("/scrooge");
            Commands.RemoveHandler("/scroogemcduck");
            windows.RemoveAllWindows();
            try { Save(); }
            catch (Exception ex) { Log.Error(ex, "Could not save Scrooge McDuck settings."); }
        }
    }
}
