# HaxBuildHelper

**Space Engineers 2 · Single-player preview** · [Contribute](CONTRIBUTING.md) · [Report a problem](https://github.com/haxwagon/SE2-HaxBuildHelper/issues) · [MIT license](LICENSE)

[Sample report](Example.md) · [Feature roadmap](ROADMAP.md) · [Setup and testing](CONTRIBUTING.md)

**HaxBuildHelper runs entirely as a plugin.** It adds Ship Info to your grid terminal and can publish live reports to standard LCD panels. No Workshop subscription, custom block or Mod SDK is required.

**Upgrading an old test world** — If you placed a Hax Flight Display, back up the world and replace it with a standard LCD while the [old block project](https://github.com/haxwagon/SE2-HaxBuildHelper/tree/57198955aa730adef3137112b877150098a32b13) is still enabled. Save the copy before removing the old content. There is no automatic block conversion.

## Install

Tested on Windows in single-player on Steam SE2 4.1.1.97. Linux is untested. Enable HaxBuildHelper in Pulsar Modern once [the listing](https://github.com/StarCpt/PluginHub-SE2/pull/64) is merged. For local testing use the [Pulsar source instructions](CONTRIBUTING.md) or build the standalone plugin from this folder with PowerShell 7, Node.js 20+ and the .NET 9 SDK.

```powershell
./Test.ps1 -Plugin
./Start-Mod.ps1 -CheckOnly
./Start-Mod.ps1
```

Close SE2 before launching. Use only one plugin loader per session. For a custom game directory pass `-Game2Dir` to Test.ps1. Use a copy of your world when testing LCD writes.

## Ship Info

1. Open the terminal at a ship block on a grid you own. Use a cockpit to orient the readouts to your seat.
2. Select **Grid → Ship Info** beside Inventory and Control Panel. Select a page from the left. **Test at 1g** lets you check lifting capability in space.
3. **Refresh ship** reads the block and settings again. From a cockpit the plugin resolves your occupied seat directly. Outside the cockpit, keep the grid stationary if the game cannot pair the selected block.
4. **Start LCD** publishes the selected report to eligible panels. **Stop LCD** leaves the last report in place. Changing ships stops previous publishing.

## Compare atmosphere and space

**Air vs space** compares available thrust on all six axes. Air uses density 1 and a 1 g reference by default. The vacuum columns show thrust and acceleration. **Engines** breaks down the same calculation by installed class and direction using SE2's active thrust configuration. **Payload** compares Up performance at different cargo levels.

**Ascent** estimates a vertical departure from rest with the Up axis pointed away from the planet. Local estimates use the remaining distance to the atmosphere boundary, measured density and sampled planetary gravity. Outside the atmosphere, with design gravity selected, or when a local profile is unavailable, the reference test uses 10 km of air at constant design gravity (default 1 g). Both use linear density falloff, fixed mass, no drag and the grid speed cap when available. The lowest thrust-to-weight ratio and the weakest hover margin indicate where the ship may need momentum to keep climbing. Coast-dependent results are uncertain.

Supply assumes all enabled and supplied Up engines draw full power or fuel for the entire climb, with current background demand and no generation. Compare the maximum burn time with the estimated climb time. A shortfall calls for checking fuel, battery output or generation. Clearing the atmosphere can leave you inside the gravity well. The estimate covers neither orbital insertion nor a safe return.

## Set up an LCD

Use **Text and Image** mode with no images on a completed standalone LCD on this grid. Set the entire text to one tag and click **Start LCD** in Ship Info. Blank panels are ignored.

| Tag | Screen behavior |
| --- | --- |
| `[HaxBuild]` | Follow the Ship Info page |
| `[HaxBuild:Summary]` | Keep the ship overview visible |
| `[HaxBuild:Thrust]` | Keep the six directions visible |
| `[HaxBuild:Air vs space]` | Compare thrust in dense air and vacuum |
| `[HaxBuild:Ascent]` | Track the vertical climb estimate |
| `[HaxBuild:Turn]` | Watch gyro requirements as cargo changes |

The other page names are `Engines`, `Payload`, `Rated`, `Lift`, `Brake`, `Gyros`, `Battery`, `Endurance`, `Demand`, `Fuel` and `Range`. Choose a page that exists on your ship. When a pinned page disappears the screen falls back to Summary until it returns. Adjust font size on the panel if needed.

Up to 12 eligible screens refresh together. Closing the terminal leaves publishing active. Manual text changes release a screen. Stopping leaves the last snapshot in place. After reloading the world, restore the tags before publishing again. The plugin skips cockpit screens and respects grid ownership and panel permissions.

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

Copy [HaxBuildHelper.example.json](HaxBuildHelper.example.json) to `%APPDATA%/SpaceEngineers2/HaxBuildHelper/HaxBuildHelper.json`. If you launch with `-appData`, use the `HaxBuildHelper` folder under that profile instead. Move any previous custom file from the plugin build folder. Use Refresh ship to reload. The same folder keeps the five newest session logs.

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

This is a development build for Windows. Use a copy of your world. The [contributor guide](CONTRIBUTING.md) explains how to build and test with a local Pulsar source folder.

Original Hax work is available under the [MIT license](LICENSE). Retain the [Keen prototype notice](licenses/Keen-prototype.txt) for the bundled helpers. External dependencies, the game, the SDK and assets referenced from the game keep their own terms.
