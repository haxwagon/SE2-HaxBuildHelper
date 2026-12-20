# Wayfarer — sample flight report

This synthetic electric ship has atmospheric and ion lift engines. At its current mass of 10 tonnes it can climb through the reference atmosphere. With all 8 tonnes of cargo aboard it cannot lift off. It also lacks reverse thrust for braking.

## Summary · Ship overview

| Metric | Current |
| --- | ---: |
| Mass | 10,000 kg |
| Gravity | Local 1.02 g |
| Frame | grid |
| Thrust | Current |
| Payload | 2k / 8k kg |
| Up TWR | 1.5 |
| Lift spare | 5k kg |
| Can add | 5k kg · lift limit |
| At 1.2 TWR | +2.5k kg |
| Attitude hover margin | +5k kg |
| Air density here | 1 |
| Reference ascent | Likely clears air · see Ascent |

No thrust: Back Left Right Down

## Thrust · Thrust / weight

| Axis | Force N | Empty | Now | Full |
| --- | ---: | ---: | ---: | ---: |
| Fwd | 50k | 0.63 | 0.50 | 0.31 |
| Back | 0 | 0.00 | 0.00 | 0.00 |
| Left | 0 | 0.00 | 0.00 | 0.00 |
| Right | 0 | 0.00 | 0.00 | 0.00 |
| Up | 150k | 1.88 | 1.50 | 0.94 |
| Down | 0 | 0.00 | 0.00 | 0.00 |

Current · Local 1.02 g

## Air vs space · Available thrust · current mass

| Axis | Here N | Air N | Air TWR | Space N | Space m/s² |
| --- | ---: | ---: | ---: | ---: | ---: |
| Fwd | 50k | 50k | 0.51 | 0 | 0 |
| Back | 0 | 0 | 0 | 0 | 0 |
| Left | 0 | 0 | 0 | 0 | 0 |
| Right | 0 | 0 | 0 | 0 | 0 |
| Up | 150k | 150k | 1.53 | 120k | 12 |
| Down | 0 | 0 | 0 | 0 | 0 |

Air at density 1 and 1 g · space at density 0 · enabled, supplied engines

Air lift margin +5.3k kg · space column assumes zero gravity

## Payload · Cargo effects · Up axis

| Load | Mass kg | Air TWR | Air spare kg | Space m/s² |
| --- | ---: | ---: | ---: | ---: |
| Now | 10k | 1.53 | +5.3k | 12 |
| Empty | 8k | 1.91 | +7.3k | 15 |
| Half | 12k | 1.27 | +3.3k | 10 |
| Full | 16k | 0.96 | -704.26 | 7.5 |

Full-density air at 1 g · negative spare mass means insufficient lift

## Engines · Engine output across air densities

| Engine | Axis | Air N | Half air N | Space N |
| --- | ---: | ---: | ---: | ---: |
| Atmospheric | Fwd | 50k | 25k | 0 |
| Atmospheric | Up | 150k | 75k | 0 |
| Ion | Up | 0 | 60k | 120k |

SE2 engine curves · dry flight · density 1, 0.5 and 0

## Ascent · Reference vertical ascent · Likely clears air

| Load | Min TWR | Climb | Supply | Assessment |
| --- | ---: | ---: | ---: | ---: |
| Now | 1.22 | 1.83 min | 7.5 min | Likely clears air |
| Empty | 1.53 | 1.76 min | 7.5 min | Likely clears air |
| Half | 1.02 | 1.98 min | 7.5 min | Likely clears air |
| Full | 0.76 | — | — | Cannot lift off |

10k m to vacuum · 1 g at start · density 1 to 0

Continuous hover margin +2.24k kg at the weakest point

Level ship, Up thrust from rest, linear air falloff, fixed mass and no drag. Supply assumes full draw and no generation.

Reaching vacuum can still leave the ship inside gravity. Orbit requires horizontal speed.

## Lift · Lift limits · Local 1.02 g

| Axis | Gross kg | Extra kg | At 1.2× kg |
| --- | ---: | ---: | ---: |
| Fwd | 5k | -5k | -5.83k |
| Back | 0 | -10k | -10k |
| Left | 0 | -10k | -10k |
| Right | 0 | -10k | -10k |
| Up | 15k | +5k | +2.5k |
| Down | 0 | -10k | -10k |

Each axis pointed straight up

## Brake · Braking from 100 m/s

| Travel | Decel m/s² | Time | Distance |
| --- | ---: | ---: | ---: |
| Fwd | — | — | NO REVERSE THRUST |
| Back | 5 | 20 s | 1k m |
| Left | — | — | NO REVERSE THRUST |
| Right | — | — | NO REVERSE THRUST |
| Up | — | — | NO REVERSE THRUST |
| Down | 15 | 6.67 s | 333.33 m |

Manual reverse | no drag or gravity

Down in gravity: 1k m

Full load descent: CANNOT ARREST

## Turn · 90° turn + stop · seconds

| Load | kg | Pitch | Yaw | Roll | Add |
| --- | ---: | ---: | ---: | ---: | ---: |
| Now | 10k | 2.5 | 3.1 | 2.2 | +0 |
| Empty | 8k | 2.2 | 2.8 | 2.2 | +0 |
| Half | 12k | 2.7 | 3.2 | 2.2 | +0 |
| Full | 16k | 2.9 | 3.4 | 2.2 | +0 |

2 fitted · goal 10 s · 50k Nm each

Axis estimate | bay-weighted cargo

## Gyros · Steering authority

| Axis | kg·m² | Peak deg/s² | Add |
| --- | ---: | ---: | ---: |
| Pitch | 100k | 57.3 | 0 |
| Yaw | 150k | 38.2 | 0 |
| Roll | 80k | 71.62 | 0 |

Active torque 100k Nm

Rate cap 114.59 deg/s

Full cargo center shift ~1.13 m

Size 5 × 6 × 15 m

## Battery · Battery state

| Metric | Current |
| --- | ---: |
| Stored · 2 fitted | 50 / 100 kWh |
| Charge | 50% |
| Net drain | 50 kW |
| Grid load | 200 kW |
| Battery output limit | 500 kW |
| At net drain | 1 h |

## Endurance · Battery endurance

| Charge | Current load | Peak axis |
| --- | ---: | ---: |
| 100% | 30 min | 15 min |
| 75% | 22.5 min | 11.25 min |
| 50% | 15 min | 7.5 min |
| 25% | 7.5 min | 3.75 min |
| 10% | 3 min | 1.5 min |

Discharge-enabled cells only · assumes no generation

## Demand · Full thrust demand by axis

| Axis | Power kW |
| --- | ---: |
| Fwd | 100 |
| Up | 300 |
| Other loads | 100 |

## Range · Full burn · ideal Δv

| Axis | Burn time | Ideal Δv | Limit |
| --- | ---: | ---: | ---: |
| Fwd | 15 min | 4.5k m/s | battery |
| Up | 7.5 min | 6.75k m/s | battery |

Stored supply · one axis at a time · no gravity, drag or regen

