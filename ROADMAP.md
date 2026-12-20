# HaxBuildHelper roadmap

[Build and controls](README.md) · [Sample report](Example.md)

## Validate on the local prototype

- [ ] Select a rotated cockpit and fire one axis at a time. Confirm all six directions against measured acceleration and opposite-axis stopping distance. Repeat with a disabled bank, an override and an unpowered build.
- [ ] Compare empty, half and full bay masses against the game. Add an offset load, time pitch, yaw and roll through 90° to rest, then install the suggested gyros and repeat.
- [ ] Measure maximum hover load, tilted hover and descent arrest at the same gravity and attitude as the prediction. Check both sides of the 1.00 TWR threshold.
- [ ] Log survival runtime at each charge level with different modes, a disconnected bank and a live generator. Compare predicted burn duration and velocity change below the speed cap. Record measured error before tuning.
- [ ] Remove the last tank and last hydrogen thruster separately. Check both HUD and pinned screens for stale values. Repeat with batteries, gyros and cargo containers.
- [ ] Place three stock panels and leave one blank, pin distinct pages and verify the blank panel stays untouched and check readability, manual edits, save and reload, loss of ownership and grid splits. Profile large builds and redraw only changed screens.

## When SE2 exposes supported telemetry and block controls

- [ ] Move selection, cockpit axes, key bindings, alerts and persistent LCD page selection into native controls. Preserve user text and indicate stale data after loss of telemetry.
- [ ] Show connected mass and effective inertia for locked subgrids and towed loads when the physics API can identify what the ship actually carries. Avoid double counting when docked.
- [ ] Resolve supply paths per thruster, simultaneous hover and braking demand, generation curves, battery limits and unreachable fuel. Flag bottlenecks against measured demand.
- [ ] Use environmental thrust curves, atmospheric drag and local speed limits to project climb, landing and range at target altitudes. Gate each forecast on valid hardware and data.
- [ ] Include added gyro mass, mounting position and power in the sizing estimate. Compare predictions with timed turns at multiple payloads.

## When airtightness and life support are measurable

- [ ] For ships with pressurized spaces or life support, show measured breathable volume, air reserve, crew endurance and power draw. Verify with an open hatch, a sealed cabin and an isolated tank.
- [ ] Surface actual pressure loss and reserve changes at a dock. Hide unavailable readings on open frames and unpressurized ships.

## When multiplayer and dedicated servers support telemetry

- [ ] Keep ship selection and HUD preferences per player. Validate ownership and LCD write permission on the server, revoke promptly and prevent competing publishers from overwriting each other.
- [ ] Replicate bounded snapshots only to authorized viewers. Test late joins, disconnects, ownership changes, dedicated servers without a renderer and saves after a player leaves.

## Recording a pass

Keep each box open until the behavior works in game. Record the SE2 build, mod revision, test world, steps and observed result here or in a linked test log. For multiplayer, include host and client observations. Test a dedicated server separately before claiming support.
