<div align="center">

![Pulse-Prototype](uF_g0Q.png)

# Pulse-Prototype

*2000s-style arcade racing fun, brought back with modern graphics.*

[![Play on itch.io](https://img.shields.io/badge/PLAY%20NOW-itch.io-00b1fc?style=for-the-badge&logo=itch.io&logoColor=white)](https://sohamprodigy.itch.io/pulse-prototype)

</div>

---

## Overview

**Pulse** is a high-speed 3D arcade-motorsport racer built in **Unity 6 (URP)** starring the **Torche Torso**. Launch straight from a live **World Tour** attract cinematic into a moody backlit **Showroom Paint Studio**, customize your livery, pick your circuit, and charge from P6 to the checkered flag against a 6-car grid—or chase lap records in Solo Time Trial.

---

## Key Features

- **Showroom & Paint Studio** — Cinematic 360° idle camera fly-around with mouse orbit/zoom, live customization for **Body Paint**, **Wheel Rims**, and **Brake Calipers**, plus a non-reloading map selector and Grand Prix / Solo Time Trial toggle.
- **Broadcast Twin-Dial Motorsport HUD** — Analog `0–360 km/h` speedometer with inner `E–N2O–F` arc and live odometer, `0–9 ×1000 rpm` tachometer with crimson redline bezel, 32-segment curved shift LED bar, boxed gear indicator, flanking `BRK`/`THR` pedal bars, `ABS`/`TCS`/`ESC` telemetry pills, live ghost-split delta, and a floating circuit minimap.
- **Arcade Action Systems** — Nitrous boost (`N2O`), trackside boost pads, stunt ramps with airtime callouts, rival knockdowns, dynamic racing line, 5-light start gantry, and post-race victory replay with telemetry breakdown.
- **Pure Harmonic Engine Audio & Lighting** — Synthesized harmonic audio, high-contrast ACES daylight/sunset/night lighting, car-following real-time reflections, and splash-screen shader pre-warming.
- **Cross-Platform Ready** — Custom URP particle shaders and cross-platform typography engineered for **macOS (Metal)** and **Windows 64-bit (DirectX / CrossOver)**.

---

## Circuits

| Circuit | Scene | Vibe |
| :--- | :--- | :--- |
| **World Tour** | `WorldTourScene` | Starting attract cinematic & full showcase loop |
| **Showroom** | `ShowroomScene` | Backlit studio hangar, Paint Studio & race launcher |
| **Grand Prix Circuit** | `SampleScene` | Classic daylight motorsport circuit |
| **Pulse Ridge** | `CliffStuntScene` | High-elevation cliffside track with stunt ramps |
| **Pulse City** | `PulseCityScene` | Night-lit neon street circuit |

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
| **Photo Mode / Screenshot** | `F11` / `F12` | — |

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
- **Language**: C#
