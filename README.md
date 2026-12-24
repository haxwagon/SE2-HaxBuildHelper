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

## Preview airtightness

1. Open **Grid → Ship Info → Airtightness** inside your ship. The scan starts at your position. In a seat, it looks for nearby cabin space beside the seat. If none is clear, stand in the compartment and select **Find leak** or **Scan again**.
2. Close the terminal and follow the moving white particles on the cyan line. An orange diamond marks the suspected opening and the red section leads outside. Sections behind walls appear as a muted gray guide. The line follows the ship as it moves and rotates for 90 seconds, even if you change tabs. Changing the block count or moving a door on the path clears a stale trace. **Clear trace** removes it early. Conveyor highlights resume once the trace clears.
3. Close a door or repair the opening and scan again. Each scan checks a snapshot and reports one route. **No route out found** includes an estimate of empty room volume.

This preview uses face-connected 25 cm cells on a single grid. It treats incomplete and permeable blocks as passable and checks the state of stock doors. Closed stock doors cover their aperture even when the placement mask is hollow. With a compatible HaxBayDoors plugin, closed leaves block the path, partial travel opens a central gap and fabrication bays still need player-built ends and a back. Missing bay state and HaxMechanical passage seals remain unverified. Occupied cells can differ from visual geometry, especially for slopes, thin parts and moving blocks. Subgrids, docked grids and terrain cannot seal this check. It does not simulate gas or guarantee a pressurized room.

The search runs in short slices. A timeout, a grid change or a search limit leaves the result inconclusive. Close interior doors to isolate smaller sections of a large ship.

## Check conveyor connections

Open **Grid → Ship Info → Conveyors** on your own ship. Opening the terminal directly on a cargo container is a convenient way to start. Look for **Here** at the top, or search by name or grid cell. Coordinates identify blocks with the same name.

If an isolated block has aligned ports of different sizes, the checklist shows both sizes even before you set an anchor. The Gear Forge in SE2 4.1.1.97 has a 0.4 m bottom port. Standard small junctions use 0.5 m. To reach a small line, put the large face of a conveyor adapter against the forge’s 1.5 m rear port. A working alternate route takes precedence. Only live game connections determine the colors.

To verify a route, transfer a compatible item directly between ship cargo and the forge. You can always access a working forge directly from your suit. When the checklist changes, the local log records changes in Gear Forge inventory nodes, facing block definition IDs and SE2’s port lookup results.

1. Press **Set anchor** on the block whose network you want to check. A block with separate internal networks offers a numbered anchor for each. Only the chosen network is used.
2. **Disconnected** opens automatically. **Allow** exempts an intentional separation from red highlighting and the work count. Review it under **Allowed** and press **Undo** to restore it. A repaired connection clears its exemption, so a future break shows up again.
3. Choose a subtle **Red · disconnected**, **Green · connected**, **Both** or **Off**. Green includes the anchor. With highlights on, the check repeats about once a second even after closing the terminal.
4. Select **Connected → Show path** on a second block. Only the shortest path lights up. Each physical block counts once per visit, even with several internal ports. The route names the endpoints and intermediate machines, grouping consecutive pipes, elbows, junctions and adapters into counts. **Hide path** restores the previous highlight mode.
5. **Off** hides the colors and keeps the checklist. **Clear anchor** ends the check. Changing anchors resets exceptions. Selecting another grid, losing the anchor or leaving the session clears the selection. This tool never changes colors saved on blocks or moves cargo.

The list includes blocks with external conveyor ports on the selected grid and its owned mechanical subgrids, including nested and unplumbed assemblies. When several grids are present each row includes its grid name. Routes cross working mechanical conveyor links in either direction. A connector can be an endpoint, but a route never continues through its docking face, even when the same two grids also share a mechanical joint. An open-ended pipe can still reach an anchor through its attached end. A multi-network block is connected when at least one of its routes reaches the chosen network. Sorter direction, item filters and available storage can still prevent transfers. The conveyor pane leaves the selected LCD report alone.

## Plan a climb

Open **Ship Info → Flight**. Toggle installed engine types to compare individual types or combinations. The planner assumes completed engines of those types are available at full power, including engines currently switched off. It never changes the ship’s controls.

- Enter gravity in g. The default is 1. A blank starting altitude follows the ship above the nearest planet’s nominal radius. Clear the field with **Use current**. Altitudes are metres above the same reference, independent of terrain.
- Enter a target above the start. A blank target uses the estimated atmosphere boundary or another 10 km when already above it. Choose a cargo load to compare designs.
- Each row points one ship axis skyward. **Fwd** means a nose-up climb. Cockpits provide the direction reference when seated. Check the minimum thrust-to-weight ratio and full-burn time before choosing a direction.
- **Full thrust** compares accessible battery and tank time at current reserves and background demand. The shorter time limits the burn. Output limits can prevent full thrust even with full tanks. This assumes no generation or refills. Ideal delta-v uses the starting thrust.
- **Handling** collects braking and turning. **Reserves** shows live battery and tank details. Summary and legacy LCD panels use the live ship independently of the planner.

Climb estimates start from rest with constant mass and gravity, a speed cap when available, and no aerodynamic forces or extension-specific mechanics. The planner applies the game’s thrust curves to an estimated linear density profile using the local atmosphere boundary and observed density. Without a nearby planet it labels a 10 km reference atmosphere and assumes a 0 m start. Airless bodies use vacuum. Momentum can carry a ship through a weak band. Reaching an altitude does not guarantee orbit.

## Set up an LCD

Use **Text and Image** mode with no images on a completed standalone LCD on this grid. Set the entire text to one tag and click **Start LCD** in Ship Info. Blank panels are ignored.

| Tag | Screen behavior |
| --- | --- |
| `[HaxBuild]` | Follow the Ship Info page |
| `[HaxBuild:Summary]` | Keep the ship overview visible |
| `[HaxBuild:Flight]` | Show the six-direction planner while publishing |
| `[HaxBuild:Supply]` | Show full-thrust endurance for the selected engines |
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

Single-player, locally owned grid only. Flight statistics exclude docked ships and mechanical subgrids. Selection supports up to 128 loaded grids. Scans stop above 32,768 blocks. The flight scan has a time limit and conveyor scans can span several frames. No ship controls, inventory quantities or power settings are changed. Only active highlights and LCD publishing continue after the tab closes. Offline checks exercise the flight model, conveyor checklist and installed game interfaces. Check actual times, LCD layout and key behavior using the [roadmap](ROADMAP.md).

Run `dotnet run --project native/HaxBuildHelper.Core.Checks -- --example` to print the synthetic report. The starter code includes [Keen's prototype license](licenses/Keen-prototype.txt).

## Source distribution

This is a development build for Windows. Use a copy of your world. The [contributor guide](CONTRIBUTING.md) explains how to build and test with a local Pulsar source folder.

Original Hax work is available under the [MIT license](LICENSE). Retain the [Keen prototype notice](licenses/Keen-prototype.txt) for the bundled helpers. External dependencies, the game, the SDK and assets referenced from the game keep their own terms.
