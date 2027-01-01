# Apex Live for FH6

An unofficial Windows companion for Forza Horizon 6. It listens to local Car Dash telemetry, tracks tests by car, and suggests one road-grip adjustment at a time. The standalone HTML calculator also provides event-specific starting points.

**Build status** — The simulated UDP and garage tests passed. Sophos Home flagged local Windows GUI builds as Generic ML PUA, including a build without keyboard automation. The cause is unresolved. GitHub Actions produces unsigned development artifacts. Keep security protections enabled. The updated garage has not been validated in a live game.

## What it does

- Displays speed, RPM and throttle from 324-byte Car Dash frames.
- Looks for front or rear slip bias in loaded corners, rear slip under power and frequent near-full suspension compression. These are experimental heuristics for paved roads.
- Creates a garage entry for each car ID, performance index and drivetrain combination. Two builds with identical identifiers share history.
- Saves moving sample counts, recommendations and run summaries. A run becomes tested at 600 moving samples above 35 km/h. Progress saves every 300 samples, when switching cars, on reset and on normal exit.
- Provides an editable starter sheet, versioned text files and optional screenshot attachments. The baseline is generic. Fill in actual values from the game. Saving a version preserves the earlier files.
- Includes an offline calculator for road, high speed, rally, drag and drift setups with unit conversion and final drive estimates.

The published app is read-only toward the game. It cannot retrieve your installed slider values, change the car while driving, apply settings, or save an in-game tune. The calculator uses browser storage separately from the desktop garage.

## GitHub development builds

[Windows development builds](https://github.com/SONICWAVE-NL/apex-live-fh6/actions/workflows/windows.yml) run on GitHub-hosted Windows runners for pushes, pull requests and manual runs. The runner tests simulated telemetry and garage storage before compiling the app. No local build or automatic installation is needed.

Open a successful run to find **ApexLive-Windows** and **Simulated-telemetry-previews** under Artifacts. GitHub retains these for 14 days. The desktop package contains ApexLive.exe, FH6-Tuner.html and this README. The build log shows the executable SHA-256. These unsigned builds are experimental. A passing test run does not resolve antivirus detections or verify a live game connection.

## Getting started

Open **FH6-Tuner.html** in a browser to use the calculator without compiling anything.

For the desktop source, use Windows with the .NET Framework 4.x C# compiler and Windows Forms. Review the build status above. From the project directory, run `build.cmd test` to exercise synthetic UDP packets and storage in a temporary test directory. Running `build.cmd` compiles the Windows application. Keep FH6-Tuner.html next to ApexLive.exe. Run only one listener on UDP 5300.

1. In FH6, open Settings and find Data Out under HUD and Gameplay.
2. Enable Data Out, set the address to 127.0.0.1 and port to 5300. Choose Car Dash if offered.
3. Drive on the same PC. Paused frames retain the last readings. Collect several corners and hard exits.
4. Open Garage to review tests, edit a Tune file or attach a PNG or JPEG. Double-click an attached screen to view it.
5. Apply one suggested change manually in Custom Tuning. Save your setup in FH6, record the values in Garage, then reset the run and repeat the route.

## Local data

Garage files live under `%LOCALAPPDATA%\ApexLive\Garage`. Use **Open files** for backups. The app binds to loopback only. No account or cloud upload is required. Screenshots may contain personal information. Keep garage files outside the repository.

## Implementation

- [ApexLive.cs](ApexLive.cs) contains the WinForms interface, UDP reader, analyzer, garage and synthetic tests.
- [FH6-Tuner.html](FH6-Tuner.html) contains the standalone calculator.
- [Packet layout reference](https://github.com/Tautellini/ForzaTuningAdvisor/blob/main/Docs/forza-data-format.md) documents the community-observed FH6 format.

Apex Live is an independent project with no affiliation to Microsoft, Xbox, Playground Games or Forza.

## Telemetry window

Choose **Telemetry** on the main dashboard. Click the tabs or use the following shortcuts while the window has focus.

| Key | View |
| --- | --- |
| 1 | Wheels shows four animated compression gauges, travel, temperature, combined slip, slip ratio, normalized lateral slip, wheel speed and manual pressure targets. |
| 2 | Dynamics shows power, controls, chassis motion, race data, lap times and position. |
| 3 | Run compares repeated symptoms against road-grip thresholds and shows sample counts. |
| 4 | Surface shows kerb contact, puddle depth, surface rumble and raw assist signals. |
| S | Setup saves a version of 37 manual targets for the detected build. Enter tire pressures in PSI or bar. Blank fields are allowed. Saving starts a fresh test on the current car. |
| T | Toggle always on top. |
| Esc | Close the telemetry window. |

Green indicates normal readings under the example thresholds. Amber means watch and red means check. Travel thresholds are 90% and 98.5%, absolute slip thresholds are 0.8 and 1.1, and tire temperature thresholds are 100 and 115 °C. Temperatures below 60 °C appear blue. These heuristics vary with compound and event. A momentary red value does not establish a bad setup. Check the Run view for repeated symptoms.

Car Dash supplies one temperature per tire. It omits tire pressure, wear, alignment settings and the installed tune. Pressure targets are user entries shared across each axle. The setup editor stores local targets separately from the freeform Tune sheets. It does not write to FH6.

[Telemetry.cs](Telemetry.cs) implements the display and settings editor. The test command renders four simulated previews named preview0.png through preview3.png. The desktop telemetry build also triggered Sophos Generic ML PUA locally, so only synthetic rendering and packet tests have been verified.

