<div align="center">

![Pulse-Prototype](uF_g0Q.png)

# Pulse-Prototype

*2000s-style arcade racing fun, brought back with modern graphics.*

[![Play on itch.io](https://img.shields.io/badge/PLAY%20NOW-itch.io-00b1fc?style=for-the-badge&logo=itch.io&logoColor=white)](https://sohamprodigy.itch.io/pulse-prototype)

</div>

---

## Screenshots

| Underground Collector's Garage Showroom | Pulse City — Gritty Midnight Downpour |
| :---: | :---: |
| ![Collector's Garage Showroom](Screenshots/Pulse_Showroom_01_GarageHero.png) | ![Pulse City Midnight Rain](Screenshots/Pulse_PulseCity_01_Chase.png) |

| Pulse Ridge — Overhauled Coastal Highway | Grand Prix Circuit |
| :---: | :---: |
| ![Pulse Ridge Coastal Highway](Screenshots/Pulse_PulseRidge_01_Chase.png) | ![Grand Prix Circuit](Screenshots/Pulse_GrandPrix_01_Chase.png) |

---

## Overview

**Pulse** is a high-speed 3D arcade-motorsport racer built in **Unity 6 (URP)** starring the **Torche Torso**. Open with a gritty underground **Shipping Container-to-Drift** cinematic intro, roll into an architectural **Collector's Garage Showroom** to customize your paint, rims, calipers, and 4-tube neon underglow, pick your circuit, and charge from P6 to the checkered flag against a 6-car grid—or chase lap records in Solo Time Trial.

---

## Key Features

- **Shipping Container-to-Drift Intro (`IntroScene`)** — Gritty 240m underground concrete warehouse opening where a crane lowers a corrugated shipping container with procedural winch, chain, impact, and steel-door SFX; the **Torche Torso** fires up its LED headlights and neon underglow, blasts through a high-speed arcade drift sequence with live spinning wheels and counter-steering calipers, and transitions smoothly into the Showroom.
- **Underground Collector's Garage Showroom (`ShowroomScene`)** — Architectural dark-concrete showroom with a tufted acoustic ceiling, razor-thin linear LED strips, high-gloss polished concrete reflections, and a hydraulic lift platform. Includes 360° camera orbit/zoom and live customization for **Body Paint**, **Wheel Rims**, **Brake Calipers**, and **4-Tube Neon Underglow** (8 presets saved via `PlayerPrefs`).
- **NFSU2-Style 4-Tube Optical Neon Underglow** — Physically modeled 4-tube neon glow with recessed floorpan shadow core, wheel-well cutouts, low-mounted real-time URP point lights, ground-slope alignment, stunt-air fade, Nitrous surge, and team-colored AI rival underglow.
- **Overhauled Pulse Ridge (`CliffStuntScene`)** — Road-welded mountain cliff faces with a 14m stunt catch collider, terraced alpine grass benches, grounded multi-tiered conical coastal pines, rock-cut coastal gallery overhangs, cantilevered wooden ocean overlooks, twin 42m cable-stayed sky-bridge towers, red-and-white striped coastal lighthouses, surf foam ribbons, plus live animated flapping seagulls and ocean sailboats.
- **Gritty Rainy Midnight Pulse City (`PulseCityScene`)** — Low-key ACES midnight grading with film grain and split toning, damp reflective asphalt, car-following dynamic sodium/LED streetlamps, dimmed holographic barriers, aggressive wind-driven rain streaks & splashes, rising sidewalk steam vents, rooftop searchlights, distant traffic, and a seamless procedural rain soundscape.
- **Dual-Deck Crossfading Music System** — Persistent `PulseMusicManager` with equal-power cosine/sine crossfades, fade-in/out, and race-countdown ducking across dedicated intro, acceleration, showroom loop, and racing soundtracks.
- **Broadcast Twin-Dial Motorsport HUD** — Analog `0–360 km/h` speedometer with inner `E–N2O–F` arc and live odometer, `0–9 ×1000 rpm` tachometer with crimson redline bezel, 32-segment curved shift LED bar, boxed gear indicator, flanking `BRK`/`THR` pedal bars, `ABS`/`TCS`/`ESC` telemetry pills, live ghost-split delta, and a floating circuit minimap.
- **Arcade Action & Post-Processed Photo Mode** — Nitrous boost (`N2O`), trackside boost pads, stunt ramps with airtime callouts, rival knockdowns, dynamic racing line, 5-light start gantry, victory replay, plus a global Play Mode Photo Mode with UI toggle, freeze-frame, and 2× supersampled post-processed PNG capture.
- **Cross-Platform Ready** — Custom URP particle shaders and cross-platform typography engineered for **macOS (Metal)** and **Windows 64-bit (DirectX / CrossOver)**.

---

## Circuits & Scenes

| Scene | Scene File | Vibe |
| :--- | :--- | :--- |
| **Container Intro** | `IntroScene` | Gritty underground warehouse crane-drop & arcade drift reveal |
| **Showroom** | `ShowroomScene` | Collector's Garage hydraulic lift, Paint & Underglow Studio, race launcher |
| **Pulse City** | `PulseCityScene` | Gritty midnight downpour, neon reflections & procedural rain audio |
| **Pulse Ridge** | `CliffStuntScene` | Coastal cliffside stunt highway with welded mountains, pine groves, lighthouses & wildlife |
| **Grand Prix Circuit** | `SampleScene` | Classic daylight motorsport circuit |
| **World Tour** | `WorldTourScene` | Full showcase loop |

---

## Controls

| Action | Keyboard | Gamepad |
| :--- | :--- | :--- |
| **Accelerate** | `W` / `↑` | Right Trigger |
| **Brake / Reverse** | `S` / `↓` | Left Trigger |
| **Steer** | `A` `D` / `←` `→` | Left Stick |
| **Handbrake / Drift** | `Space` | — |
| **Nitrous Boost** | `Left/Right Shift` / `N` | East / West Button |
| **Toggle Racing Line** | `L` | — |
| **Respawn / Race Again** | `R` | — |
| **Return to Showroom** | `Esc` | — |
| **Snap Screenshot (Post-Processed)** | `P` / `F9` / `F12` | — |
| **Toggle All UI (HUD / Menu)** | `H` / `F11` | — |
| **Freeze-Frame Toggle** | `Backspace` / `F10` | — |

---

## Building from Source

1. Open the project in **Unity `6000.6.8f1`** (with Universal Render Pipeline and macOS / Windows Build Support installed).
2. Use the built-in build menu in the Unity Editor:
   - **macOS (`.app`)**: `Pulse > Build > Build macOS (.app)`
   - **Windows 64-bit (`.exe`)**: `Pulse > Build > Build Windows 64-bit (.exe)`
   - **Both Platforms**: `Pulse > Build > Build All (macOS + Windows)`
3. Outputs are generated in `Builds/macOS/` and `Builds/Windows/` (excluded from version control via `.gitignore`).

---

## Tech Stack

- **Engine**: Unity 6 (`6000.6.8f1`)
- **Rendering**: Universal Render Pipeline (URP) + custom URP-native particle shader (`PulseParticle.shader`)
- **Input**: Unity Input System (Keyboard + Gamepad)
- **Audio**: Procedural engine harmonics, crane/door/rain SFX & dual-deck crossfading `PulseMusicManager`
- **Language**: C#
