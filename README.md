# HaxBuildHelper

**Space Engineers 2 · Single-player preview** · [Contribute](CONTRIBUTING.md) · [Report a problem](https://github.com/haxwagon/SE2-HaxBuildHelper/issues) · [MIT license](LICENSE)

[Player guide](Workshop/PlayerGuide.md) · [Steam Workshop draft](Workshop/content-only.bbcode) · [Release checklist](Workshop/Checklist.md)

[Sample flight report](Example.md) · [Feature roadmap and in-game acceptance checks](ROADMAP.md)

Check whether your ship can lift its cargo, stop a descent and turn in time. The local plugin reads the selected grid roughly once a second. Open the ship terminal to read the report or publish it to a standard LCD or the **Hax Flight Display**. The [SDK mod](Mod/HaxBuildHelper/HaxBuildHelper.vrgproj) adds that block using the stock 1.5 m flat LCD model. The plugin supplies the live numbers.

## Try it

**Before you run it** — A plugin runs code with access to your computer. Only run one from a source you trust. Use a disposable single-player world for the first trial. Publishing writes panel text that can be saved with the ship.

Target platform is Steam Space Engineers 2 and Mod SDK 4.1.1.97 on Windows. Use PowerShell 7, the .NET 9 SDK and Node.js 20 or later. From this repository run

~~~powershell
./Build-Mod.ps1
./Test.ps1 -Plugin
./Start-Mod.ps1 -WithPlugin -CheckOnly
~~~

Use `-SdkRoot` on Build-Mod and `-Game2Dir` on Test for custom installs. The commands build content, run offline checks, compile the plugin, check game references and verify launch files. Gameplay and screen rendering still need a live test. Close the game before starting [Start-HaxBuildHelper.cmd](Start-HaxBuildHelper.cmd).

1. Open the terminal at a ship block on a grid you own. Use a cockpit to orient the readouts to your seat.
2. Select **Grid → Ship Info** beside Inventory and Control Panel. Select a page from the left. **Test at 1g** lets you check lifting capability in space.
3. **Refresh ship** reads the block and settings again. From a cockpit the plugin resolves your occupied seat directly. Outside the cockpit, keep the grid stationary if the game cannot pair the selected block.
4. **Start LCD** publishes the selected report to eligible panels. **Stop LCD** leaves the last report in place. Changing ships stops previous publishing.

## Compare atmosphere and space

**Air vs space** compares available thrust on all six axes. Air uses density 1 and a 1 g reference by default. The vacuum columns show thrust and acceleration. **Engines** breaks down the same calculation by installed class and direction using SE2's active thrust configuration. **Payload** compares Up performance at different cargo levels.

**Ascent** estimates a vertical departure from rest with the Up axis pointed away from the planet. Local estimates use the remaining distance to the atmosphere boundary, measured density and sampled planetary gravity. Outside the atmosphere, with design gravity selected, or when a local profile is unavailable, the reference test uses 10 km of air at constant design gravity (default 1 g). Both use linear density falloff, fixed mass, no drag and the grid speed cap when available. The lowest thrust-to-weight ratio and the weakest hover margin indicate where the ship may need momentum to keep climbing. Coast-dependent results are uncertain.

Supply assumes all enabled and supplied Up engines draw full power or fuel for the entire climb, with current background demand and no generation. Compare the maximum burn time with the estimated climb time. A shortfall calls for checking fuel, battery output or generation. Clearing the atmosphere can leave you inside the gravity well. The estimate covers neither orbital insertion nor a safe return.

## Set up an LCD

Use **Text and Image** mode with no images on a completed standalone LCD on this grid. Leave a new Hax Flight Display blank or enter one tag as the entire display text on either kind of screen.

| Tag | Screen behavior |
| --- | --- |
| `[HaxBuild]` | Follow the Ship Info page |
| `[HaxBuild:Summary]` | Keep the ship overview visible |
| `[HaxBuild:Thrust]` | Keep the six directions visible |
| `[HaxBuild:Air vs space]` | Compare thrust in dense air and vacuum |
| `[HaxBuild:Ascent]` | Track the vertical climb estimate |
| `[HaxBuild:Turn]` | Watch gyro requirements as cargo changes |

The other page names are `Engines`, `Payload`, `Rated`, `Lift`, `Brake`, `Gyros`, `Battery`, `Endurance`, `Demand`, `Fuel` and `Range`. Choose a page that exists on your ship. When a pinned page disappears the screen falls back to Summary until it returns. Adjust font size on the panel if needed.

Up to 12 eligible screens refresh together. Closing the terminal leaves publishing active. Manual text changes release a screen. Stopping leaves the last snapshot in place. After reloading the world, restore the tags or clear a dedicated screen before publishing again. The plugin skips cockpit screens and respects grid ownership and panel permissions.

## Read the numbers

- **Lift** shows the mass each axis could support pointing up. A thrust-to-weight ratio of 1.00 just holds level. Summary limits additional cargo to the smaller of available storage mass and lift margin. A separate margin preserves the configured reserve. Local attitude also checks whether the other axes can hold you when tilted. In zero or unknown gravity the table shows m/s². Design gravity changes weight only.
- **Thrust** uses current regular thrust where available. Rated values use the installed nameplate forces, including disabled engines. A second table appears when the two differ. Unfinished blocks and missing control directions are flagged. A thrust override suppresses burn estimates.
- **Brake** uses reverse thrust at the selected speed, capped by the game limit when available. Horizontal calculations assume free space. Descent checks subtract gravity from up acceleration at current and full load. Allow room for reaction time.
- **Turn** estimates a 90° rotation from rest back to rest. Pitch, yaw and roll use available torque, inertia, damping and rate limits. Add is the minimum extra reference gyros for the slowest axis at each mass. Gyros breaks that down by axis. The estimate ignores added gyro mass and placement, input delays and coupled rotation. A box estimate replaces missing inertia data.
- **Payload** covers capacity-counted inventories. Empty keeps fuel, occupants and other mass outside those inventories. Half, full and test loads distribute cargo by bay capacity at each block's position and adjust inertia for the predicted center shift. Item restrictions and actual packing can reduce usable capacity.
- **Battery** reports live net flow and stored energy. Endurance compares current demand and the most power-hungry single thrust axis at 10, 25, 50, 75 and 100% charge with generation removed. It counts cells allowed to discharge and uses rated discharge limits for future charge levels.
- **Demand and Range** model full thrust one axis at a time plus other measured loads. Ideal Δv uses finite onboard stores, the first limiting resource and changing fuel mass where applicable. It ignores regeneration, gravity, drag, speed caps and creative refills. It assumes reachable storage and constant thrust. Use it to budget maneuvers.
- **Fuel** appears only with hydrogen storage. A hydrogen engine without a tank produces a warning. Electric-only ships show no hydrogen rows or fuel units. A tank by itself adds storage information only. Ships without batteries skip cell and charge forecasts.

## Design settings

Copy [HaxBuildHelper.example.json](HaxBuildHelper.example.json) to `Plugin/bin/Debug/HaxBuildHelper.json`. Use Refresh ship to reload.

| Field | Default | Meaning |
| --- | --- | --- |
| Gravity | null | Measured gravity, or enter m/s². Zero models space. |
| Margin | 1.2 | Target lift TWR, at least 1 |
| Speed | 100 | Braking test speed in m/s |
| TurnSeconds | 10 | Target seconds for the 90° turn and stop |
| GyroNm | null | Torque of each proposed gyro. Defaults to the strongest installed unit, then 44,376,940 Nm. |
| TestCargoKg | null | Optional total payload for an additional turn test within capacity |

## Scope

Single-player, locally owned grid only. Docked ships and mechanical subgrids are outside the scan. Selection supports up to 128 loaded grids. Scans stop above 32,768 blocks or when the scan time budget is exceeded. No ship controls, inventory quantities or power settings are changed. Without publishing enabled, refreshing stops after the tab closes. Offline checks exercise the flight model and installed game interfaces. Check actual times, LCD layout and key behavior using the [roadmap](ROADMAP.md).

Run `dotnet run --project native/HaxBuildHelper.Core.Checks -- --example` to print the synthetic report. The starter code includes [Keen's prototype license](licenses/Keen-prototype.txt).

## Source distribution

This is a development build for Windows. Use a copy of your world. The SDK project supplies the block content. The companion plugin supplies the live behavior. The [contributor guide](CONTRIBUTING.md) explains how to build and test with a local Pulsar source folder. PluginHub and Workshop publication are separate steps.

Original Hax work is available under the [MIT license](LICENSE). Retain the [Keen prototype notice](licenses/Keen-prototype.txt) for the bundled helpers. External dependencies, the game, the SDK and assets referenced from the game keep their own terms.
