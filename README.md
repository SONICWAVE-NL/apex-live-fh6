# Apex Live for FH6

An unofficial Windows companion for Forza Horizon 6. It listens to local Car Dash telemetry, tracks tests by car, and suggests one road-grip adjustment at a time. The standalone HTML calculator also provides event-specific starting points.

**Build status** — The simulated UDP and garage tests passed. Sophos Home flagged local Windows GUI builds as Generic ML PUA, including a build without keyboard automation. The cause is unresolved. This repository distributes source only. Keep security protections enabled. The updated garage has not been validated in a live game.

## What it does

- Displays speed, RPM and throttle from 324-byte Car Dash frames.
- Looks for front or rear slip bias in loaded corners, rear slip under power and frequent near-full suspension compression. These are experimental heuristics for paved roads.
- Creates a garage entry for each car ID, performance index and drivetrain combination. Two builds with identical identifiers share history.
- Saves moving sample counts, recommendations and run summaries. A run becomes tested at 600 moving samples above 35 km/h. Progress saves every 300 samples, when switching cars, on reset and on normal exit.
- Provides an editable starter sheet, versioned text files and optional screenshot attachments. The baseline is generic. Fill in actual values from the game. Saving a version preserves the earlier files.
- Includes an offline calculator for road, high speed, rally, drag and drift setups with unit conversion and final drive estimates.

The published app is read-only toward the game. It cannot retrieve your installed slider values, change the car while driving, apply settings, or save an in-game tune. The calculator uses browser storage separately from the desktop garage.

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
