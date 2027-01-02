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
4. Open Garage to review tests, edit a Tune file or attach a PNG or JPEG. Double-click an attached screen to view it.
5. Apply one suggested change manually in Custom Tuning. Save your setup in FH6, record the values in Garage, then reset the run and repeat the route.

## Local data

Garage files live under `%LOCALAPPDATA%\ApexLive\Garage`. Use **Open files** for backups. The app binds to loopback only. No account or cloud upload is required. Screenshots may contain personal information. Keep garage files outside the repository.

## Implementation

| Folder | Contents |
| --- | --- |
| [src](src) | The Windows app. [Apex.cs](src/Apex.cs) holds the current session and [Program.cs](src/Program.cs) starts it. |
| [src/Telemetry](src/Telemetry) | Receives Car Dash packets, detects grip problems and records the route. Packet offsets are in [Packet.cs](src/Telemetry/Packet.cs). |
| [src/Tuning](src/Tuning) | Saved settings, recommendations, checklists and driver reports. |
| [src/Garage](src/Garage) | Files saved for each car, the event log and the Garage window. |
| [src/Dashboard](src/Dashboard) | The main window, with one file per page. |
| [web](web) | The Tune page and the standalone calculator, both embedded in the app. |
| [data](data) | Car names and their license. |
| [tests](tests) | The self test run by `build.cmd test` and the browser check of the web pages. |

- [Packet layout reference](https://github.com/Tautellini/ForzaTuningAdvisor/blob/main/Docs/forza-data-format.md) documents the community-observed FH6 format.

Apex Live is an independent project with no affiliation to Microsoft, Xbox, Playground Games or Forza.

## Telemetry window

Apex opens on **Car**. Use the three main tabs or their shortcuts.

| Key | View |
| --- | --- |
| 1 | Car shows live suspension travel, tire temperature, slip and your saved pressure targets. |
| 2 | Tune contains the saved settings, gear ratio calculator, handling reports and recommendations. |
| 3 | Track shows your route and marks where grip, braking or suspension issues occurred. Use Events to review the driving log and jump back to a point on the current route. |
| S | Open Tune. |
| T | Toggle always on top. |
| Esc | Close the telemetry window when the dashboard has focus. |

Use **More** for driving events, run statistics, engine and inputs, road surface readings and the base tune calculator.

Green indicates normal readings under the example thresholds. Amber means watch and red means check. Travel thresholds are 90% and 98.5%, absolute slip thresholds are 0.8 and 1.1, and tire temperature thresholds are 100 and 115 °C. Temperatures below 60 °C appear blue. These heuristics vary with compound and event. A momentary red value does not establish a bad setup. Open More → Run statistics for repeated symptoms.

Car Dash supplies one temperature per tire. It omits tire pressure, wear, alignment settings and the installed tune. Pressure targets are user entries shared across each axle. The setup editor stores local targets separately from the freeform Tune sheets. It does not write to FH6.

The test command renders simulated previews of each page as preview*.png files. The desktop telemetry build also triggered Sophos Generic ML PUA locally, so only synthetic rendering and packet tests have been verified.

## One window and a linked garage

The bottom bar displays the local UDP connection, sample count, Reset run and Garage. Open More → Base tune calculator after driving a vehicle. Its car, performance index and drivetrain come from the connected build. Enter the weight and front percentage from the game. Valid edits automatically update the garage draft. Save build version keeps a separate snapshot. Choose a dashboard tab to leave the calculator. If you switch cars while editing, the calculator stays attached to the original build until reopened.

Reset run after applying the desired changes manually in FH6. Each test keeps a copy of the calculator proposal at its start, separately from the saved numeric targets. This does not establish that the settings were applied in the game. Tune and Driving events show suggestions and threshold crossings. Test reports and sampled CSV files stay in the local garage. Selecting Garage and then Open files opens the current vehicle folder.

Car names use [Martin Refseth’s FH6 ordinal catalog](https://gist.github.com/HDR/0659d1717bc61504bf83750628963f4f) under the [MIT license](data/Cars-LICENSE.txt). Unlisted models retain a numeric ID. Vehicles with the same model ID, PI and drivetrain share a garage entry.

## Setup editor and automatic tune

Open **Tune** or press S after entering Free Roam. Select each category and enter the current values from FH6, leaving unavailable parts blank. The sliders are approximate guides. Enter exact numbers in the value boxes. Pressure can be entered in PSI or bar. Ride height per click is optional. All other dimensions should match the units used in the game.

Save & start test creates a version of the entered settings and resets the counters. Drive on pavement above 35 km/h. Include braking, turns and high-power exits. At 600 moving samples the editor starts proposing a separate road-grip setup. Finish test locks the result until the next reset. Garage stores an AutoTune file containing the proposed values, evidence and original settings. Make the changes in FH6, tick Changed in FH6 on the corresponding recommendations, then save the checked changes. Unchecked values stay as tested. Drive the same route with the same assists and weather to compare recorded percentages. No settings are sent to the game.

Active slip imbalance can reduce the relevant anti-roll bar by 0.5. Frequent slip under power can reduce acceleration lock by three percentage points. Possible wheel lock can reduce brake pressure by three points. Frequent compression adds two height increments if the increment is known. Heat and general grip warnings call for inspection. Unmeasured settings are left blank. This is a conservative starting point for retesting, not an optimal setup guarantee.

## Reading the recommendations

Numeric proposals are ordered by control type, starting with braking and suspension travel. An amber card describes the symptom, setting and suggested trial. A tick means you made that change in FH6. Green cards are selected. Lock unavailable controls before starting. Checklists persist locally. Each confirmed set creates a new Settings version and a Checklist report. Comparison percentages describe the recorded runs. Changes in driving style or conditions can also affect them.

The grip detector uses packet timestamps, axle slip, steering, yaw, throttle and braking. It groups sustained events, discounts abrupt inputs and filters likely kerb, water, handbrake and unloaded-suspension events. Corner phase labels are estimates. Drift practice suppresses road-grip balance corrections. Choose the mode before saving the baseline. This tool cannot determine driver intent or guarantee a faster setup.

## Track

The 2D map records the car's X/Z path and plots elevation underneath. Click the path, a marker or the elevation trace to inspect speed, gear, throttle, brakes, tire slip, suspension travel and temperature. Use the wheel to zoom, drag to pan, and select Fit to recenter. Prev alert and Next alert move through incidents in driving order, even on overlapping laps.

Amber means understeer, red means oversteer, cyan means slide or wheelspin and purple marks brake, heat or suspension alerts. Turn numbers are estimated from heading changes along the driven path and continue across laps. A slide can change the estimated path. Alerts mark detection locations, which can be slightly later than onset. Grip analysis starts at 35 km/h. A mark alone does not establish a tuning fault.

A .track file is saved next to each new test in the local Garage. Choose Open track to review it or Current run to resume viewing live data. Recording continues during review until the current run is finished. Reset run saves the current drive and starts a fresh track. Older tests lack the required position samples.

## Driving events

Open More → Driving events. Latest first shows recent alerts. Active issues shows patterns still above the thresholds for this run. Driving events shows individual moments. Click an event to inspect its location in Track. A pattern is calculated across many samples and has no single location. Easing means the pattern dropped below the threshold. It does not confirm that the tune improved. Earlier Log files are translated for viewing in Garage without changing the original files.

## Driver reports and gearing

In Tune, open **Report a handling problem**. Choose what you feel and when it happens, optionally add a note, then select Add report. Reports stay with the car, performance index and drivetrain. Remove a report when resolved. The app highlights matching controls, but a driver report does not count as a measured telemetry event. Driver-only trial values are optional starting points. Check them against the in-game slider limits.

Under **Tune → Gearing**, enter your current ratios. Select final drive or a single gear and enter current and desired speeds at the same redline. For final drive, use top gear. The suggested ratio equals current ratio times current speed divided by desired speed. The speed table assumes unchanged tires and redline. Available power, drag and traction can limit actual speed. Copy a ratio to your draft, match it in FH6, then save and retest.
