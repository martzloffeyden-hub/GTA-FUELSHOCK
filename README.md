<p align="center"><img src="docs/media/banner.png" alt="FuelShock Titan - Gasoline that behaves like gasoline: real pools, real flames, real heat" width="100%"></p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-FUELSHOCK/releases/latest"><img alt="download" src="https://img.shields.io/badge/download-v1.0.0-FFC24D?style=for-the-badge&labelColor=0B1220"></a>
  <a href="#status"><img alt="status" src="https://img.shields.io/badge/status-field--tested-7CFFB2?style=for-the-badge&labelColor=0B1220"></a>
  <img alt="tests" src="https://img.shields.io/badge/tests-22%20checks-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="warnings" src="https://img.shields.io/badge/warnings-0-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="GTA V" src="https://img.shields.io/badge/GTA%20V-Legacy-E8F1FF?style=for-the-badge&labelColor=0B1220">
  <a href="#compatibility"><img alt="Enhanced" src="https://img.shields.io/badge/Enhanced-compiles-00D2E6?style=for-the-badge&labelColor=0B1220"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-E8F1FF?style=for-the-badge&labelColor=0B1220"></a>
</p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-FUELSHOCK/releases/latest"><b>Download</b></a> &nbsp;·&nbsp; <a href="#install">Install</a> &nbsp;·&nbsp; <a href="#controls">Controls</a> &nbsp;·&nbsp; <a href="#configuration">Configuration</a> &nbsp;·&nbsp; <a href="docs/ARCHITECTURE.md">Architecture</a> &nbsp;·&nbsp; <a href="https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER">Spectacle mods in Los Santos Atelier</a>
</p>

---

**FuelShock Titan** · Every litre you pour from a jerry can forms a real pool. Lit, it burns with the power, flame height and duration of a real gasoline fire, burns nearby people by thermal dose, sets cars alight over minutes instead of exploding at once, and witnesses call 911.

## Highlights

- Pool area, burn rate, flame height and radiated heat from gasoline fire science
- Thermal dose model: pain, first to third degree burns, clothes catching fire
- Cars ignite after the heat they really receive and burn for 3 to 6 minutes without a fireball
- Holed fuel tanks leave a flammable trail; flames spread from pool to pool
- Witnesses phone 911, and report the player if they saw the pouring
- 22 unit checks on the fire science, including energy conservation

## Status

> [!NOTE]
> **Field-tested.** Played in the project owner's game (GTA V Legacy) across several sessions. FuelShockOverdrive.log has 74 lines over four days (2026-11-11 to 2026-11-15): 12 loads, 30 scene records, 12 pool ignitions, one 911 call and several emergency stops; no errors.

## Install

**1. Script-mod basics** (GTA V Legacy, story mode):

|  | Version |  |
|---|---|---|
| ScriptHookV | matching your game build | [link](http://www.dev-c.com/gtav/scripthookv/) |
| ScriptHookVDotNet 3 | 3.7.0 nightly (built against nightly.188) | [link](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases) |

**2. [Download FuelShock Titan](https://github.com/martzloffeyden-hub/GTA-FUELSHOCK/releases/latest)** (`GTA-FUELSHOCK-v1.0.0.zip`), right-click the zip → *Properties* → *Unblock*, then copy its `scripts` folder into your GTA V folder. It adds:

```
scripts/FuelShockOverdrive.dll
scripts/FuelShockOverdrive.ini
```

**3. Play.** Load story mode and press <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>J</kbd> to demo: 6 L lit 8 m in front of you.

Uninstall: delete those files (or run `scripts\uninstall.ps1 -GameDir "<GTA V>"` from a clone, which moves them aside). Your existing `.ini` is never overwritten by `scripts\install.ps1`.

> [!WARNING]
> Single-player only. Never load script mods in GTA Online.

## Controls

| Keys | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>J</kbd> | Demo: 6 L lit 8 m in front of you |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>K</kbd> | Mod on/off |
| <kbd>Delete</kbd> | Put everything out and disable the mod (emergency stop) |

## How it works

The script reads the jerry can's ammo gauge (20 L = 4500 units) to know how much fuel was poured and creates pools sized by ShockRules. Lit pools burn at a power given by the burning-rate and flame-height formulas, radiate heat as a point source, and integrate a thermal dose on nearby NPCs. Cars accumulate received energy until they ignite and then burn for minutes. Witness calls are delayed by 20 to 60 s. Shield keeps the player proof against fire and explosions near the mod's fires.

The full design (main loop, engine facts it relies on, decisions and their reasons) is in **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

**Player safety.** Heat and fire hurt NPCs only (the heat loop skips the player). Shield makes the player and current car fire- and explosion-proof near the mod's fires and clears the proofs only if it set them. One documented exception: if a witness saw the player pour gasoline, the 911 call raises the player's wanted level to 2 (arson).

## Configuration

Everything lives in `scripts/FuelShockOverdrive.ini` (created by the zip, commented in English, never overwritten by the installer).

| Key | Default | Meaning |
|---|---|---|
| `[General]` `Enabled` | `true` | Enabled |
| `[General]` `Notifications` | `true` | Notifications |
| `[Fire]` `HeatDamage` | `true` | Radiated heat: pain, 1st to 3rd degree burns, clothes catching fire |
| `[Fire]` `VehicleFires` | `true` | Cars exposed to the heat catch fire and burn for 3 to 6 minutes |
| `[Fire]` `TankLeaks` | `true` | A holed tank leaves a trail of flammable gasoline |
| `[Fire]` `Witnesses` | `true` | Witnesses call 911 (fire department, and the police if you were seen pouring the gasoline) |
| `[Performance]` `MaxPools` | `120` | MaxPools |
| `[Performance]` `Range` | `150` | Range |

INI key names are kept from the original release so existing configurations keep working.

## Compatibility

|  |  |
|---|---|
| GTA V Legacy | supported (built and checked against game build 1.0.3889) |
| ScriptHookVDotNet | 3.7.0 nightly (built against nightly.188) |
| GTA V Enhanced | compiles against ScriptHookVDotNet Enhanced 3.9.0; not run in game yet |

Every PC owner of GTA V Enhanced also owns GTA V Legacy (Steam, Epic and Rockstar Launcher list both), which is where the script-mod ecosystem lives.

## Build from source

```powershell
.\scripts\build.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
.\scripts\install.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
```

The build uses the .NET Framework 4 compiler that ships with Windows, treats every warning as an error, runs the test benches, checks the script entry points by reflection and writes `build\BUILD_REPORT.txt` with SHA-256 hashes. The game folder is only read, for compile-time references. Add `-ShvdnEnhancedDir <folder>` to probe the API against ScriptHookVDotNet Enhanced.

**Test bench:** 22 automated checks in `tests/ShockTests.cs` - ShockRules fire science: pool area and power, burn time, energy conservation, flame height, heat at distance, thermal dose and burn degrees, car ignition and burn time, witness call timing.

## Limitations

- Engineering approximations tuned for a game, not a fire simulator
- Gasoline only (jerry cans and holed tanks)
- Limited play evidence: a few short sessions
- Witnesses can give the player a wanted level 2 for arson

## Roadmap

- Other fuels and fuel pumps
- More in-game tuning of heat damage

## Credits

Concept, game design, rules and in-game testing by **[martzloffeyden-hub](https://github.com/martzloffeyden-hub)**. Code, test benches and documentation written with **[Claude](https://www.anthropic.com/claude)** (Anthropic) in Claude Code, as an AI pair-programmer. Decisions that shaped this mod:

- The project owner set the rule that fire and explosions hurt NPCs only, so heat damage skips the player and the Shield was added
- The project owner asked for a shared emergency stop key (Delete) with InfernoPulse
- The project owner asked for realism: pools with real area, real burn duration instead of instant car explosions

Part of **[Los Santos Atelier](https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER)**, an ecosystem of GTA V mods built by one player and Claude.

## Legal

FuelShock Titan is an independent, non-commercial fan project. It is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. *Grand Theft Auto* and *GTA V* are trademarks of Take-Two Interactive. This repository contains no game files; the mod uses the game you own at runtime. Code is released under the [MIT License](LICENSE).
