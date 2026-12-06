# SHADDER v6.4

**SHADDER v6.4** is a performance-focused Windows Direct3D 12 runtime fork & WPF launcher built for smooth, low-stutter playback on mid-range and 6 GBâ€“8 GB VRAM GPUs (including laptops like RTX 3060 Laptop / 16 GB RAM).

> **Download Ready-to-Play Build:** Grab **`SHADDER-v6.4-Windows.zip`** from [**GitHub Releases**](https://github.com/shadder6/SHADDER/releases).

---

## Quick Start (For Players)

1. Download **`SHADDER-v6.4-Windows.zip`** from [**Releases**](https://github.com/shadder6/SHADDER/releases) and extract it to a short folder path (for example `D:\Shadder`).
2. *(Optional â€” Recommended)* Double-click **`Install-Upscalers.cmd`** once to fetch official, SHA-256-verified NVIDIA DLSS & AMD FSR 3.1.6 DLLs directly from NVIDIA and AMD.
3. Launch **`Shadder.exe`**, select your own legally dumped base game folder (`game_scarlett_master.exe`), and click **Launch**.
4. Read **[HOW-TO-PLAY.txt](HOW-TO-PLAY.txt)** for first-launch pipeline compilation info, `F10` / `F11` overlay controls, and troubleshooting.

> **Asset Policy:** This repository contains **zero game files, shaders, or proprietary upscaler DLLs** (see [`docs/asset-policy.md`](docs/asset-policy.md)). You must supply your own base game files.

---

## Key v6.4 Highlights

- **HUD-less Frame Generation (`hudless.rs`):** Captures the clean pre-UI color surface at `INTERFACE_COMPOSITE` for FSR 3.1.6 / DLSS Frame Generation â€” eliminating minimap-aligned vehicle trails and HUD ghosting.
- **Zero-Artifact Upscaling:** Defaults to DLSS Preset K with bounded CAS sharpening (`LARP_SHARPEN_MODE=cas`, default off) to eliminate neon green edge artifacts on water, bridges, and foliage.
- **6 GB / 8 GB Low-VRAM Residency Engine:** Tightened card-shadow working-set cap (`256 MiB` including "before" twins), reduced RT shadow overhead while preserving RTGI (`LARP_RT_FAST_TRACE=1`), 1-slot DLSS/FSR reset caches, and descriptor RAM leak elimination (up to 16.7 GB RAM saved).
- **Zero-Stutter Pipeline & Barrier Pipeline:** Targeted per-resource ray-tracing UAV barriers, removal of the 5-second GPU `settle()` stall, 4-worker compiler cap on 16 GB systems, OOM-safe async pipeline compilation, and graceful 2.5s pipeline drop grace.
- **Audio & Input Polish:** MXCSR denormal flush & audio placement fixes, optional `LARP_AUDIO_LOCK=1`, and 400 ms `F10` menu stick-drift protection.
- **Native WPF Launcher (`shadder-launcher/`):** Portable `Shadder.exe` with auto-tuned presets, one-click official upscaler installer, and clean config management.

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

SHADDER v6.4 builds upon the open-source LARP ecosystem and community optimizations from:
- **Upstream LARP / CNF** (GPL-3.0)
- **DropItLikeItsHot** (`ricerboy/dropitlikeitshot`)
- **DelusionFix** (`DelusionalWizard/DelusionFix`)
- **gamingwithhomie/larp** (`gamingwithhomie/larp`)
- **Larp Dilih** & **Gimzzy**

See [CREDITS.md](CREDITS.md) and [LICENSE](LICENSE) (GNU General Public License v3.0) for full details.
