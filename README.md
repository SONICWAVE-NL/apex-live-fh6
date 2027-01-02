# Apex Live for FH6

[Download Apex Live for Windows x64](https://github.com/SONICWAVE-NL/apex-live-fh6/releases/latest/download/ApexLive-Windows-x64.zip) · [Releases and checksums](https://github.com/SONICWAVE-NL/apex-live-fh6/releases/latest)

Extract all files together. Open ApexLive.exe on Windows x64 with .NET Framework 4.8 and the Microsoft Edge WebView2 Runtime installed. The standalone EXE is an update for an installation with matching DLLs. GitHub publishes a new release after a successful push or manual workflow run on main. Pull requests only run checks.

An unofficial Windows companion for Forza Horizon 6. It listens to local Car Dash telemetry, tracks tests by car, and suggests one road-grip adjustment at a time. The standalone HTML calculator also provides event-specific starting points.

**Build status** — The simulated UDP and garage tests passed. Sophos Home flagged local Windows GUI builds as Generic ML PUA, including a build without keyboard automation. The cause is unresolved. GitHub Actions produces unsigned development artifacts. Keep security protections enabled. The updated garage has not been validated in a live game.

## What it does

- Displays speed, RPM and throttle from 324-byte Car Dash frames.
- Looks for front or rear slip bias in loaded corners, rear slip under power and frequent near-full suspension compression. These are experimental heuristics for paved roads.
- Creates a garage entry for each car ID, performance index and drivetrain combination. Two builds with identical identifiers share history.
- Saves moving sample counts, recommendations and run summaries. A run becomes tested at 600 moving samples above 35 km/h. Progress saves every 300 samples, when switching cars, on reset and on normal exit.
- Provides an editable starter sheet, versioned text files and optional screenshot attachments. The baseline is generic. Fill in actual values from the game. Saving a version preserves the earlier files.
- Includes an offline calculator for road, high speed, rally, drag and drift setups with unit conversion and final drive estimates.

The published app is read-only toward the game. It cannot retrieve your installed slider values, change the car while driving, apply settings, or save an in-game tune. Opening the HTML file separately still uses browser storage.

## GitHub development builds

[Windows development builds](https://github.com/SONICWAVE-NL/apex-live-fh6/actions/workflows/windows.yml) run on GitHub-hosted Windows runners for pushes, pull requests and manual runs. The runner tests simulated telemetry and garage storage before compiling the app. No local build or automatic installation is needed.

Open a successful run to find **ApexLive-Windows** and **Simulated-telemetry-previews** under Artifacts. GitHub retains these for 14 days. Extract the whole package together, including the three WebView2 DLLs and catalog license. The build log shows the executable SHA-256. These unsigned builds are experimental. A passing test run does not resolve antivirus detections or verify a live game connection.

## Getting started

Open **FH6-Tuner.html** (in the [web](web) folder of the source) in a browser to use the calculator without compiling anything.

For the desktop source, use 64-bit Windows with .NET Framework 4.8, NuGet CLI, Microsoft Edge WebView2 Runtime and Windows Forms. Review the build status above. From the project directory, run `build.cmd test` to exercise synthetic UDP packets and storage in a temporary test directory. Running `build.cmd` compiles the Windows application. Run only one listener on UDP 5300.

1. In FH6, open Settings and find Data Out under HUD and Gameplay.
2. Enable Data Out, set the address to 127.0.0.1 and port to 5300. Choose Car Dash if offered.
3. Drive on the same PC. Paused frames retain the last readings. Collect several corners and hard exits.
4. Open Garage to review tests, edit notes or add a PNG or JPEG screenshot.
5. Apply one suggested change manually in Custom Tuning. Save your setup in FH6, record the values in Garage, then reset the run and repeat the route.

## Local data

Garage files live under `%LOCALAPPDATA%\ApexLive\Garage`. Use **Open folder** for backups. The app binds to loopback only. No account or cloud upload is required. Screenshots may contain personal information. Keep garage files outside the repository.

## Implementation

| Folder | Contents |
| --- | --- |
| [src](src) | The Windows app. [Apex.cs](src/Apex.cs) holds the current session and [Program.cs](src/Program.cs) starts it. |
| [src/Telemetry](src/Telemetry) | Receives Car Dash packets, detects grip problems and records the route. Packet offsets are in [Packet.cs](src/Telemetry/Packet.cs). |
| [src/Tuning](src/Tuning) | Saved settings, recommendations, checklists and driver reports. |
| [src/Garage](src/Garage) | Files saved for each car and the event log. |
| [src/Menu](src/Menu) | The window and the messages it exchanges with the menu page. |
| [web](web) | [Menu.html](web/Menu.html) is the whole menu, embedded in the app. FH6-Tuner.html is the standalone calculator. |
| [data](data) | Car names and their license. |
| [tests](tests) | The self test run by `build.cmd test` and the browser check of the web pages. |

- [Packet layout reference](https://github.com/Tautellini/ForzaTuningAdvisor/blob/main/Docs/forza-data-format.md) documents the community-observed FH6 format.

Apex Live is an independent project with no affiliation to Microsoft, Xbox, Playground Games or Forza.

## The menu

Gear, speed, revs, the car and the test counter stay visible on every page.

| Key | Page |
| --- | --- |
| 1 | **Drive** shows tire temperature, suspension travel and slip per wheel, pedal and steering traces and G force. Engine, session and road surface readings have their own tabs. |
| 2 or S | **Tune** holds the whole setup on one sheet, with the test next to it. |
| 3 | **Track** shows the route, marked problems, a speed and elevation trace and the rates for the whole run. |
| 4 or G | **Garage** lists saved setups, results, routes, notes and screenshots for each car. |
| T | Keep the window on top of the game. |
| Esc | Leave a field, or return to the latest point on Track. |

Blue means cold, green is normal, amber is watch and red is check. Travel thresholds are 90% and 98.5%, slip thresholds are 0.8 and 1.1, and tire temperature thresholds are 100 and 115 °C. Temperatures below 60 °C are blue. These heuristics vary with compound and event.

Car Dash supplies one temperature per tire. It omits tire pressure, wear, alignment settings and the installed tune. The sheet holds what you enter. Nothing is written to FH6.

**New run** saves the current run and starts a fresh one. Car names use [Martin Refseth’s FH6 ordinal catalog](https://gist.github.com/HDR/0659d1717bc61504bf83750628963f4f) under the [MIT license](data/Cars-LICENSE.txt). Unlisted models retain a numeric ID. Vehicles with the same model ID, PI and drivetrain share a garage entry.

## Testing a setup

1. **Enter.** Copy the numbers from Custom Tuning in FH6 into the sheet. Leave parts you do not have empty. The arrow keys and the − and + buttons change a value by one step. The lock keeps a setting out of the suggestions. Unsaved edits are kept as a draft. **Starter tune** fills the sheet from weight and balance.
2. **Drive.** Select Save and start test, then drive above 35 km/h with braking, corners and hard exits. After 600 readings you can finish the test.
3. **Change.** Make one suggested change in FH6, tick it, and save. Drive the same route to compare the recorded rates.

You can open the sheet of any car in Garage with **Tune this car** while the game is paused or closed. An upgrade changes the PI and starts a new garage entry. Open the older Saved setup there and choose **Copy into my sheet** to keep your numbers.

Active slip imbalance can reduce the relevant anti-roll bar by 0.5. Repeated slides under power can reduce differential acceleration by three points. Possible wheel lock can reduce brake pressure by three points. Frequent compression adds two height clicks if the height per click is known. Heat and general grip warnings call for inspection. These are trial values for retesting, not an optimal setup guarantee.

## Reading the recommendations

Numeric proposals are ordered by control type, starting with braking and suspension travel. Each card shows the setting, the suggested trial and the symptom. A tick means you made that change in FH6. Lock unavailable controls before starting. Checklists persist locally. Each confirmed set creates a new Settings version and a Checklist report. Comparison percentages describe the recorded runs. Changes in driving style or conditions can also affect them.

The grip detector uses packet timestamps, axle slip, steering, yaw, throttle and braking. It groups sustained events, discounts abrupt inputs and filters likely kerb, water, handbrake and unloaded-suspension events. Corner phase labels are estimates. Drift practice suppresses road-grip balance corrections. Choose the mode before saving the baseline. This tool cannot determine driver intent or guarantee a faster setup.

## Track

The map records the car's X/Z path. Color it by problem, speed or pedals. Click the route, a mark, an event or the trace underneath to inspect speed, gear, pedals, slip, travel and temperature at that point. Scroll or pinch to zoom, drag to pan, and use the left and right arrow keys to move along the route.

Amber means the car ran wide, red means the rear slid, cyan means a slide or wheelspin and purple marks brake, heat or suspension problems. Turn numbers are estimated from heading changes along the driven path and continue across laps. Marks show where a problem was detected, which can be slightly later than where it began.

**Moments** lists single events. **Whole run** shows how often each problem occurred, with a line at the warning level. A rate that drops below it does not confirm that the tune improved.

Every test saves its route in Garage. Choose Route and then Show on map. Recording continues while you look at a saved route.

## Driver reports and gearing

In Tune, choose **Report a handling problem**. Choose what you feel and when it happens, optionally add a note, then select Add report. Reports stay with the car, performance index and drivetrain. Remove a report when resolved. The app highlights matching controls, but a driver report does not count as a measured telemetry event. Driver-only trial values are optional starting points. Check them against the in-game slider limits.

Under **Tune → Gearing**, enter your current ratios and open **Ratio calculator**. Select final drive or a single gear and enter current and desired speeds at the same redline. For final drive, use top gear. The suggested ratio equals current ratio times current speed divided by desired speed. The speed table assumes unchanged tires and redline. Available power, drag and traction can limit actual speed. Put the ratio in your setup, match it in FH6, then save and retest.
