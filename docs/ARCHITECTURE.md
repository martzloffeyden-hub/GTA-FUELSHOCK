# FuelShock Titan - architecture

## The problem

In GTA V a jerry can makes a thin ribbon of fire and a car on fire blows up within a minute. FuelShock treats gasoline
as gasoline: each litre poured on the ground (or leaking from a holed tank) is a pool with a real area; once lit the
pool burns with the power, flame height and duration of a real gasoline fire, radiates heat that burns people
by thermal dose, ignites nearby cars after the energy they actually receive, makes black smoke, and has witnesses
phone 911. The assembly is `FuelShockOverdrive` (the name kept from the project's first version); the current
generation is called "4 - Real fire".

## Files

| File | Role |
| --- | --- |
| `src/ShockRules.cs` | Fire science with no GTA types (unit tested): pool area per litre, burning rate, flame height, radiated power, thermal dose, damage rate, car ignition, witness delay, flicker |
| `src/FuelShock.cs` | The SHVDN3 script `FuelShockOverdrive.FuelShock`: pouring detection, pools, ignition and spread, heat on people, car fires, 911 calls, light, keys, `Shield` |
| `tests/ShockTests.cs` | Test bench for `ShockRules` (22 checks) |

## Main loop

Each tick the script reads the jerry can's own ammo gauge (20 L = 4500 "ammo" units in GTA) to see how much was
poured, and creates or grows a pool at the player's feet. Pools are bounded by `[Performance] MaxPools` (120) and
`Range` (150 m). Fire sources are GTA fire (lighter, bullet, explosion, burning car); a lit pool can also ignite a
neighbouring pool, the flame running over the fuel film at about 1.5 m/s. A lit pool burns at full power while fuel
lasts and then dies out as the last of the film goes. A holed tank loses about 0.15 L/s and leaves its own trail
(`[Fire] TankLeaks`).

## Key design decisions

- **Science first, GTA second.** `ShockRules` encodes SFPE-handbook style numbers: an unconfined spill spreads to
  about 1.5 mm (1 L covers 0.67 m2), burning rate `0.055 (1 - e^(-2.1 D)) kg/m2s`, heat of combustion 43.7 MJ/kg,
  Heskestad flame height, 30 % of the power radiated as a point source. The tests assert the resulting figures
  (1 L pool about 1.4 MW, flame about 3 m, a thin 1 L spill gone in about 24 s).
- **Thermal dose, not a damage radius.** Heat on a person is integrated as `(kW/m2)^(4/3) s`: pain at 92, first
  degree burns at 105, second at 290, third at 1000. Health is lost only above 2.5 kW/m2; clothes ignite inside the
  flames (above 35 kW/m2).
- **Cars burn minutes, not seconds.** A car ignites after about 1 MJ/m2 received at more than 12 kW/m2, then burns
  3 to 6 minutes as a burnt-out shell without a fireball; the tank ruptures in roughly one fire in ten (GTA would
  explode it within a minute).
- **Witnesses.** Someone close with a clear view of the player while pouring phones the fire in after 20 to 60 s
  (the delay shrinks with more witnesses); nobody around means nobody calls. The call creates a fire-department
  incident and, if the player was seen pouring, wanted level 2 (see below).
- **Emergency stop.** Delete puts everything out and disables the mod; Ctrl+Shift+K toggles it again. The key is
  shared by convention with InfernoPulse.

## Player safety (Shield) and the one exception

Fire and heat hurt NPCs only: the heat loop skips `IsPlayer`, and `Shield` makes the player and the current car
fire- and explosion-proof (`IsFireProof`, `IsExplosionProof`) while within `diameter / 2 + 30 m` of a burning pool or
35 m of a burning car, extinguishes the player if on fire, and removes the proofs only if this mod set them (the car
proof is dropped when the player leaves the car). Car fires and tank rupture apply to NPC cars only.

The exception is deliberate and documented: when the player is seen pouring gasoline by a witness, the 911 call
raises the player's wanted level to 2 (arson) if it is lower. This is a consequence for a crime the player committed,
not damage.

## Interop

No AppDomain keys. The Delete emergency key is a convention with InfernoPulse.

## Test bench

`tests/ShockTests.cs` compiles with `ShockRules.cs` only and prints 22 PASS lines: jerry can = 20 L, area per litre,
pool power, burn time of a thin spill, energy conservation (energy released = energy in the litre), flame height, a
whole can burns bigger and more efficiently, heat at 3 m (painful) and 10 m (harmless), cap at the pool edge, thermal
dose and burn degrees, pain threshold, damage only above 2.5 kW/m2, clothes ignite, car ignition needs flux and
energy, car burns 3 to 6 minutes, rare tank rupture, witness call timing and flicker bounds.

## Limitations

- Models are engineering approximations tuned for a game, not a fire simulator.
- Only gasoline from jerry cans and holed tanks; no other fuels.
- Gameplay evidence is limited to a few short sessions (see `facts.json`).
