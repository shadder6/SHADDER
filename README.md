# SHADDER v6.5

**SHADDER v6.5** is a performance-focused Windows Direct3D 12 runtime fork & WPF launcher built for smooth, low-stutter playback on mid-range and 6 GB–8 GB VRAM GPUs (including laptops like RTX 3060 Laptop / 16 GB RAM).

> **Download Ready-to-Play Build:** Grab **`SHADDER-v6.5-Windows.zip`** from [**GitHub Releases**](https://github.com/shadder6/SHADDER/releases).

---

## Quick Start (For Players)

1. Download **`SHADDER-v6.5-Windows.zip`** from [**Releases**](https://github.com/shadder6/SHADDER/releases) and extract it to a short folder path (for example `D:\Shadder`).
2. *(Optional — Recommended)* Double-click **`Install-Upscalers.cmd`** once to fetch official, SHA-256-verified NVIDIA DLSS & AMD FSR 3.1.6 DLLs directly from NVIDIA and AMD.
3. Launch **`Shadder.exe`**, select your own legally dumped base game folder (`game_scarlett_master.exe`), and click **Launch**.
4. Read **[HOW-TO-PLAY.txt](HOW-TO-PLAY.txt)** for first-launch pipeline compilation info, `F10` / `F11` overlay controls, and troubleshooting.

> **Asset Policy:** This repository contains **zero game files, shaders, or proprietary upscaler DLLs** (see [`docs/asset-policy.md`](docs/asset-policy.md)). You must supply your own base game files.

---

## Key v6.5 Highlights

- **6 GB Green-VRAM Tuning & Stutter Elimination:** Reclaims ~400–600 MB VRAM on 6 GB laptops (`V4StreamBudgetMb=2050`, `V4RtPositionsMb=192`, `CARD_MOST_LOW_VRAM=320 MiB`, `lod_scale=0.75`, `grass_lod=0.75`) while keeping `tex_lod_scale_global=1` + valid `0.2` CAS sharpening so textures stay razor-sharp and VRAM stays firmly GREEN under Windows WDDM limits (preventing PCIe paging cliffs).
- **Anti-Ghost Fast-Driving FSR 3.1.6 FG (`dlssfg.rs` + `hudless.rs`):** Tightened FSR Frame Generation hitch/interpolation threshold (`60 ms` / `16.7 base fps` floor + clamped `frame_ms`) alongside HUD-less pre-UI capture, preventing rear-bumper double-shadow ghosting during high-speed driving.
- **CPU Hot-Path Optimizations (Zero Shader Recompile):** Scoped `placed_record()` texture-slot remakes strictly to textures (eliminating per-buffer lock contention), ported AVX2 SIMD GPU copy-back diffing (`changed_runs_avx2`), switched RT acceleration structure lookup (`MAP`) to concurrent `RwLock` with cached GPU addresses, and replaced dense per-list `Vec<Box<Built>>` with `FastMap` + bounded recycle pools.
- **Crystal-Clear Textures, Instant Map/Pause Menu & Auto-TAA Off:** Full `VIEW_SHAPES`, `HEAP_AHEAD`, 100 ms rising-edge `Esc`/`Map` tap hold, and automatic game-TAA disable under DLSS/FSR.
- **Dynamic-Hardware WPF Launcher (`shadder-launcher/`):** Portable `Shadder.exe` detects each user's real GPU/VRAM/CPU/RAM/OS, snaps settings to valid engine enums (zero warnings), and writes timestamped non-overwriting logs.

---

## Building From Source (For Developers)

### Prerequisites
- Windows 10/11 (x64)
- Rust toolchain (see `rust-toolchain.toml`) + Visual Studio Build Tools (MSVC C++ workload)
- Windows 10/11 SDK (`dxc.exe`)
- Optional local replacement shaders path via `LARP_SHADERS_DIR`

### Build the Engine
```powershell
cargo build --release -p larp
```
Output binary: `target\release\larp.exe` (rename to `engine-v4\shadder-v4-engine.exe` for the launcher layout).

### Build the Portable WPF Launcher
```powershell
powershell -ExecutionPolicy Bypass -File .\shadder-launcher\build-launcher.ps1
```
Output binary: `Shadder.exe`.

---

## Credits & Upstream Projects

SHADDER v6.5 builds upon the open-source LARP ecosystem and community optimizations from:
- **Upstream LARP / CNF** (GPL-3.0)
- **DropItLikeItsHot** (`ricerboy/dropitlikeitshot`)
- **DelusionFix** (`DelusionalWizard/DelusionFix`)
- **gamingwithhomie/larp** (`gamingwithhomie/larp`)
- **Larp Dilih** & **Gimzzy**

See [CREDITS.md](CREDITS.md) and [LICENSE](LICENSE) (GNU General Public License v3.0) for full details.
