# Scrooge McDuck

A Dalamud addon for watching your gil and job experience earnings in Final Fantasy XIV. It provides live hourly rates, separate gil and XP charts, and a movable, resizable floating window.

## Features

- Gil earned per hour, plus session income, spending, net change, and current wallet balance.
- Standard class/job XP earned per hour, including gains that cross one or several levels.
- Separate **Gil breakdown** and **XP breakdown** windows, each with a **Display** dropdown for **Bar graph**, **Pie chart**, and **Line graph**.
- A floating window that starts square and displays both rates. Drag its title bar to move it and its lower-right corner to resize it during play. Its opacity is adjustable.
- Rate periods of **1, 5, 15, or 60 minutes**, or the **whole session**. The default is five minutes.
- Pause/resume controls and an explicit **New session** action.

## Install and update

The addon uses its own [GitHub repository](https://github.com/unmonitoredlemmings/ScroogeMcDuck) and a Dalamud custom repository feed. Install and update through the public feed below.

1. In FFXIV with XIVLauncher/Dalamud loaded, open `/xlsettings`.
2. Under **Experimental > Custom Plugin Repositories**, add and enable:

   ```text
   https://raw.githubusercontent.com/unmonitoredlemmings/ScroogeMcDuck/main/repo.json
   ```

3. Save, open `/xlplugins`, and install **Scrooge McDuck** from the available plugins list.
4. Open `/scrooge` to see the controls. Later published versions can be downloaded through Dalamud's normal plugin update flow using the same feed URL.

This is a custom repository plugin, not an entry in Dalamud's default plugin list. The repository follows [Dalamud's custom repository format](https://dalamud.dev/plugin-publishing/custom-repositories/). The initial package is stored at `releases/ScroogeMcDuck-1.0.0.zip` on the repository's `main` branch; GitHub Pages hosting is not required.

## Use it

Tracking starts when a valid character snapshot is available. Your existing gil and XP establish the starting point and are not counted as newly earned.

In `/scrooge`, select a **Rate period**, open either breakdown window, and choose a chart from its **Display** dropdown. The main window and floating window use the same period. Closing a window does not stop tracking.

Enable **Show floating rate window** to display both live rates while playing. It remains draggable and resizable without an edit mode. The floating window's **Details** button opens the main window; **Pause** and **Resume** control tracking. Closing the floating window hides it, and the checkbox or `/scrooge hud` brings it back.

| Command | Action |
| --- | --- |
| `/scrooge` | Toggle the main window. |
| `/scroogemcduck` | Alias for `/scrooge`; accepts the same options. |
| `/scrooge gil` | Open the gil breakdown. |
| `/scrooge xp` | Open the XP breakdown. |
| `/scrooge hud` | Toggle the floating rate window. |
| `/scrooge pause` | Pause tracking. |
| `/scrooge resume` | Resume with a fresh baseline. |

**New session** clears the current totals and charts after confirmation. Settings, chart choices, and window placement are remembered. Earnings history and totals are kept only for the current session: reloading the addon or switching characters starts a new session. Logging out and returning to the same character without reloading retains the totals, with a fresh baseline on return.

## How the numbers work

**Gil earned** is the sum of positive changes observed in your character's wallet. Negative changes are recorded separately as **Gil spent**; net gil is earned minus spent. Transfers from retainers, trades, and other wallet deposits count as income. This does not identify the underlying reward source or measure profit after all costs.

The addon samples approximately every **100 milliseconds** while data is available. If a gain and a spend happen between the same two samples, only their net wallet change is observable. A gil pie chart groups increases by the territory where they were observed; an area label does not prove which activity generated a reward.

**XP earned** uses the character's actual class/job levels and experience, including while level synced. Shared pools, such as a class and its promoted job or Arcanist/Summoner/Scholar, are counted once. XP pie labels use the active class/job when it matches the changed pool, or a combined pool label otherwise. Newly unlocked or newly readable pools establish a baseline. Special progression such as Eureka elemental XP, Bozja mettle, PvP rank XP, and deep-dungeon levels is not included.

Hourly rates are `observed earnings / observed seconds × 3,600`. A five-minute period uses the latest five minutes of active tracking, or the observed session time if the session is younger. **Idle time counts** while tracking is active, so rates fall during inactivity. Very short samples can produce large hourly projections.

Paused time, logout, loading screens, unavailable data, and sampling gaps longer than five seconds are excluded. The next valid sample establishes a fresh baseline. Rewards received during these gaps, including rewards around loading screens, can be omitted. Pausing freezes the existing figures; it does not clear them.

Bar and line charts use minute intervals of active tracking time, with partial intervals at the edges. Each interval is scaled to an hourly rate; hover for the earned amount and interval. Long charts combine adjacent intervals to stay readable. Time history retains the latest **24 active hours**, while session totals and the whole-session average continue beyond that. Pie charts always show **session totals**, regardless of the selected rate period.

## Build locally

Requirements: Windows, a **.NET 10 SDK**, and **Dalamud API 15** development files. The project pins `Dalamud.NET.Sdk` to `15.0.0`; the initial build is checked against Dalamud `15.0.4.1`.

From the repository root in PowerShell:

```powershell
./build.ps1
```

The script uses a sibling `.tools/dotnet/dotnet.exe` when present, otherwise `dotnet` from `PATH`. It builds the solution, runs the console-based tracker checks, and prepares `dist/ScroogeMcDuck-1.0.0.zip`. It does not upload files or alter your installed Dalamud version.

By default it finds Dalamud under `%APPDATA%\XIVLauncher\addon\Hooks\dev`. To use another API 15 directory, set `DALAMUD_HOME` before running the script:

```powershell
$env:DALAMUD_HOME = 'C:\path\to\Dalamud-15.0.4.1'
./build.ps1
```

For local game testing, extract the package into a permanent folder, add the full path to `ScroogeMcDuck.dll` under **Experimental > Dev Plugin Locations**, and enable it under Dalamud's development plugin list. Keep its accompanying DLLs and manifest together. Avoid enabling both a development copy and an installed copy at the same time.

The GitHub Actions workflow builds on Windows, runs the tracker checks, and uploads the package as a workflow artifact. It downloads Dalamud `15.0.4.1` from an immutable commit in the [official distribution repository](https://github.com/goatcorp/dalamud-distrib/tree/74c1ebada2e4b2036d39c2f1ff52f1d4b95180fa) and verifies its version. It does not publish the custom feed or a release automatically.

## Verification

Automated checks cover the tracking calculations and state transitions. They do not substitute for checking native game reads, appearance, dragging/resizing, or installer updates inside FFXIV. **Live in-game testing has not been performed for this initial package.** Use the [manual testing checklist](docs/TESTING.md) to record those results before treating the addon as game-verified.
