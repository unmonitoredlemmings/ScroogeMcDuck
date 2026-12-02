# Live-game testing checklist

Status: **not yet performed** for the initial `1.0.0.0` package. Leave boxes unchecked until each behavior has been observed in FFXIV. Automated tracker checks do not execute native game memory reads or draw the windows.

Record the plugin version, Dalamud version, game version, date, display scaling, and tester before starting. Use one plugin copy at a time.

## Loading and first sample

- [ ] Build using `./build.ps1`; confirm the tracker checks pass and the package is produced.
- [ ] Load the extracted package through a development plugin location. Confirm no plugin-load exception in Dalamud's log.
- [ ] Enable the addon while logged out. Confirm it waits for a character without errors.
- [ ] Log in with a nonzero wallet and an already leveled job. Confirm the wallet is shown but both earned totals start at zero.
- [ ] Open `/scrooge` and `/scroogemcduck`. Confirm the main window toggles and status changes to **Tracking** when ready.

## Gil accounting

- [ ] Record the wallet and earn a known amount in one separate transaction. Confirm **Gil earned** increases by that amount and the wallet matches the game.
- [ ] Make a separate purchase or teleport. Confirm **Gil spent** increases, earned gil stays unchanged, and **Net gil** equals earned minus spent.
- [ ] Transfer a known amount from a retainer or another wallet source. Confirm the increase counts as income, as documented.
- [ ] With no further changes, let a full minute elapse in a one-minute rate period. Confirm the rate declines and eventually reaches zero after the gain leaves the period.
- [ ] Earn gil in two territories. Confirm the session pie labels and totals reflect the areas where those changes were observed.
- [ ] Check a transaction close to a zone transition. Record any omitted reward caused by the documented loading/rebaseline gap; there must be no false spike from the existing wallet.

Simultaneous gains and spending within one roughly 100 ms sampling interval can cancel. Compare separate transactions when checking gross income and spending.

## Experience accounting

- [ ] On a non-capped job, earn a known amount without leveling. Compare the gain with the game XP bar or reward text.
- [ ] Cross a level boundary. Confirm the gain includes the XP needed to finish the previous level plus the new level's progress.
- [ ] If practical, claim a reward that crosses multiple levels. Compare the recorded total with the reward and before/after progress.
- [ ] Enter level-synced content and gain XP. Confirm the true job level is used, with no artificial gain or loss when sync begins or ends.
- [ ] Switch between jobs with very different existing levels and XP. Confirm switching alone earns no XP.
- [ ] Gain XP on a shared pool, such as Arcanist/Summoner/Scholar, and switch among its jobs. Confirm the shared gain is counted once.
- [ ] Unlock a new class/job. Confirm its starting-level progress establishes a baseline instead of appearing as earned XP.
- [ ] Observe a capped job. Confirm no repeated XP gain, invalid rate, or error appears while it remains capped.
- [ ] Confirm special progression counters are not presented as standard XP. A normal job-XP reward from the same activity may still count.

## Rates, pause, and sessions

- [ ] Select each period: one, five, fifteen, sixty minutes, and session. Confirm the headline rates and floating window agree.
- [ ] For a controlled session, compare the displayed session rate with `earned / active seconds × 3,600`.
- [ ] Stay idle with tracking active. Confirm active time continues and the average declines.
- [ ] Pause, wait, and make a known wallet change. Resume. Confirm paused time and the paused change are excluded and no rebaseline spike appears.
- [ ] Change area, log out and return to the same character, or briefly lose readable game data. Confirm unavailable time is excluded and the figures remain stable until fresh samples arrive.
- [ ] Switch to another character. Confirm the old character's totals and baselines are cleared.
- [ ] Choose **New session**, then **Keep session**. Confirm totals remain. Repeat with **Clear session** and confirm totals/charts reset.
- [ ] Reload the addon. Confirm session totals reset while settings persist.

## Windows and charts

- [ ] Toggle the floating window using the checkbox and `/scrooge hud`; close it with its close button and reopen it.
- [ ] Drag the title bar during ordinary play and combat. Confirm movement does not require a separate edit mode.
- [ ] Drag the lower-right corner continuously. Confirm the window resizes immediately and both rates remain usable at the minimum size.
- [ ] Change opacity, move and resize the window, then reload the addon. Confirm opacity, visibility preference, and window placement are retained.
- [ ] Use the floating window's **Details**, **Pause**, and **Resume** buttons.
- [ ] Open gil and XP breakdown windows simultaneously. Change each **Display** selector independently between bar, pie, and line charts.
- [ ] Hover bars, line points, and pie slices. Confirm tooltip units, totals, time intervals, and shares match their labels.
- [ ] Check empty charts, a single gain, and multiple categories. Confirm there are no NaNs, negative slices, missing legends, or rendering errors.
- [ ] Confirm pies show session totals even when the rate period changes. Gil uses observed areas; XP uses the displayed job or shared-pool labels.
- [ ] Check the main and breakdown windows at minimum size and the user's normal display scaling. Confirm controls remain reachable by scrolling where needed.
- [ ] Close all windows and earn a reward. Reopen and confirm tracking continued.
- [ ] Unload the addon while windows are open. Confirm commands and windows disappear cleanly without log errors.

The automated tests cover retention beyond 24 hours. A long live session is optional; if performed, confirm old time-chart detail expires while session totals remain complete.

## Repository installation and updates

Run this section only after the public feed and release ZIP have been uploaded.

- [ ] Open the custom `repo.json` URL without authentication and confirm it returns a JSON array.
- [ ] Open the manifest's install and update URLs without authentication and confirm the ZIP downloads.
- [ ] Confirm the feed version, plugin manifest version, and DLL assembly version agree; the feed must specify Dalamud API 15.
- [ ] Disable the development copy, add the custom repository in Dalamud, and install **Scrooge McDuck** through `/xlplugins`.
- [ ] Repeat the baseline, one gil gain, one XP gain, and floating-window smoke checks on the installed copy.
- [ ] When a later version exists, use the normal update flow. Confirm the same feed supplies the newer package and settings survive the update.

Record failures with expected versus actual behavior, relevant timestamps, and the corresponding Dalamud log excerpt. Include no account credentials or private chat content in reports.
