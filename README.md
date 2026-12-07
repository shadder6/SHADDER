# SHADDER v7.0

**SHADDER v7.0** is a performance-focused Windows Direct3D 12 runtime fork & WPF launcher built for smooth, low-stutter playback on mid-range and 6 GB–8 GB VRAM GPUs (including laptops like RTX 3060 Laptop / 16 GB RAM).

> **Download Ready-to-Play Build:** Grab **`SHADDER-v7.0-Windows.zip`** from [**GitHub Releases**](https://github.com/shadder6/SHADDER/releases).

---

## Quick Start (For Players)

1. Download **`SHADDER-v7.0-Windows.zip`** from [**Releases**](https://github.com/shadder6/SHADDER/releases) and extract it to a short folder path (for example `D:\Shadder`).
2. *(Optional — Recommended)* Double-click **`Install-Upscalers.cmd`** once to fetch official, SHA-256-verified NVIDIA DLSS & AMD FSR 3.1.6 DLLs directly from NVIDIA and AMD.
3. Launch **`Shadder.exe`**, select your own legally dumped base game folder (`game_scarlett_master.exe`), and click **Launch**.
4. *(Optional)* Run **`Precompile-Pipelines.cmd`** once after your first boot to pre-compile all ~89,000 pipelines offline for near-zero in-game shader stutters.
5. Read **[HOW-TO-PLAY.txt](HOW-TO-PLAY.txt)** for `F9` / `F10` / `F11` overlay controls and troubleshooting.

> **Asset Policy:** This repository contains **zero game files, shaders, or proprietary upscaler DLLs** (see [`docs/asset-policy.md`](docs/asset-policy.md)). You must supply your own base game files.

---

## Key v7.0 Highlights (Zero Shader Recompile)

- **Spin-Paced Frame Generation (`dlssfg.rs` + `frame.rs`):** Microsecond `SPIN_LEAD` (250 us) FG pacing, `clamp_step(8..67 ms)`, 3:1 interval smoothing, 140 ms hitch threshold (no more 2x dropouts at 16–20 base FPS), and hybrid `precise_sleep` frame clock. Defaults to HUD-less **MVFG** (eliminates FSR 3.1.6's boxy camera-pan borders and rear-bumper trapezoid while saving 72 MB VRAM), with **FSR 3.1.6** and **DLSS-G (PR #554)** switchable live in F10.
- **NIS Negative-Lobe ChromaScrub (`NIS_Scaler.h` + `sharpen.rs`):** Eliminates neon green/red outlines on dusk/night water shorelines, docks, and power lines while keeping valid colors untouched, paired with luminance-only NVIDIA Image Scaling (`LARP_SHARPEN_MODE=nis`).
- **O(1) Driving Stutter Killers (`slotfree.rs`, `watch.rs`, `barriers.rs`, `resource.rs`):** Cursor-indexed slot freeing, zero-alloc VEH/write-watch fast paths, global D3D12 barrier deduplication (`dedup_globals`), and bounded per-thread placed-texture cache (`LARP_TEXTURE_AT_CACHE`).
- **6 GB / 8 GB / 12 GB VRAM & RAM Stability (`drivercache.rs`, `mips.rs`, `descriptor/stage.rs`, `cardmem.rs`):** Fixed the 1-minute driver-cache re-trim hang (`DEFAULT_LOW_MB = 0`), dynamic kept-mip ceiling (`target / 24`, ~196 MiB on 6 GB cards), exited-thread staging-slot leak fix (`Weak<Mutex<Mine>>` + `Drop`), and 12 GB alias-pool VRAM sharing (`SHARE_UNDER = 12 GiB`).
- **Native 1080p Swap Chain + Whole-Program Fat LTO + AVX2 BCPack + Zero-Stutter F9 HUD + Custom Window/Taskbar Icon + Offline `Precompile-Pipelines.cmd`**.

- **Critical 1-Minute Hang Fix (`drivercache.rs`):** Disabled aggressive periodic 60s driver-cache re-trimming by default (`DEFAULT_LOW_MB = 0`, opt-in via `LARP_DRIVER_CACHE_PRESSURE_MB`) to eliminate multi-second page-in stutters on 16 GB laptops.
- **O(1) Driving Stutter Killers (`slotfree.rs` + `watch.rs`):** Replaced O(N^2) per-frame view-slot rescanning and 150k/frame write-watch heap allocations with cursor-indexed queues and zero-alloc VEH/dirty-span fast paths.
- **Upstream PR #554 DLSS-G Ghosting Fix (`dlssfg.rs` + `streamline.rs`):** Stopped Streamline DLSS-G from double-counting camera motion when `camera_motion_included = 1` (eliminating trailing ghosts behind cars and foliage on RTX 40/50) and deduplicated Streamline log spam.
- **MVFG Anti-Tear & Anti-Flicker Frame Gen (`mvfg.rs` + `mvfg.hlsl`):** Default in-house motion-vector frame generator with HUD-less interface restoration, HDR10 PQ support, and NaN/divide-by-zero flicker hardening.
- **Per-Thread Placed-Texture Cache (`resource.rs`) & Kept-Mip Ceiling (`mips.rs`):** Lock-free TLS cache (`LARP_TEXTURE_AT_CACHE`, default ON) plus dynamic kept-mip ceiling (`target / 24`, ~196 MiB on 6 GB cards) to keep VRAM firmly green.
- **D3D12 & Display Polish:** `barriers.rs` global-barrier `ACCESS_COMMON` fix (D3D12 error 1331), `indirect.rs` `SPLIT = 4` for >1440p/4K, `frame_rate = off` uncapped option, `SW_RESTORE` borderless fix, and opt-in `LARP_REFLEX_SLEEP=skip`.
- **Whole-Program Fat LTO + Native Swap Chain + AVX2 BCPack + Zero-Stutter F9 HUD** carried forward from v6.6.

- **MVFG Anti-Tear Motion-Vector Frame Generation (`mvfg.rs` + `mvfg.hlsl`):** In-house 2x–4x compute frame generator ported from PS5 GTA 6 with depth-dilated motion vectors, pyramid disocclusion fill, anti-double-shadow / car-contact strip guards, and HUD-less interface re-compositing — eliminating the FSR 3.1.6 bottom-screen trapezoid tear and rear-bumper double shadow while driving fast on any GPU. (FSR 3.1.6 and DLSS FG remain selectable live in `F10`.)
- **Native-Sized Swap Chain (`host.rs`):** Keeps the swap chain at your exact output resolution (e.g. `1920x1080`) instead of expanding to 4K (`3840x2160`) for the UI overlay — eliminating the 4K stretch pass, freeing ~100–120 MB VRAM, and delivering a major FPS boost with zero visual loss.
- **Zero-Stutter F9 Performance HUD (`overlay/perf.rs`):** Replaced per-250 ms working-set page walks (`private_resident`) with O(1) `private_bytes`, eliminating periodic stutters while the overlay is open.
- **1.6x Faster Driving Texture Decompression (`bcpack/avx2.rs`):** AVX2 SIMD BCPack rANS decoder accelerates DirectStorage texture streaming during fast driving.
- **Session-Long RAM & CPU Polish:** Continuous 60 s driver shader-cache pressure trimming (`drivercache.rs`), 64 MiB shadow snapshot pool cap (saves up to 448 MiB RAM), 64 KiB `HostList` retention cap (4x leaner across ~940 lists), per-frame `WHOLE` map cleanup, hoisted RT `TRIANGLES` transform loads, release-gated `halves` atomics, and whole-program Fat LTO (`lto = "fat"`, `codegen-units = 1`).
- **6 GB Green-VRAM Tuning & Crisp Visuals:** Preserves v6.5's razor-sharp textures (`tex_lod_scale_global=1`, valid `0.2` CAS sharpening, auto-TAA off under DLSS/FSR) and rock-solid Map/Pause Menu while staying firmly in GREEN VRAM.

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

SHADDER v7.0 builds upon the open-source LARP ecosystem and community optimizations from:
- **Upstream LARP / CNF** (GPL-3.0)
- **DropItLikeItsHot** (`RicerBoy/DropItLikeItsHot` v1.2)
- **POLSKAGUROM** (`polackangry/POLSKAGUROM` v1.0.0)
- **DelusionFix** (`DelusionalWizard/DelusionFix` v1.3.4)
- **gamingwithhomie/larp** (`gamingwithhomie/larp` v1.2.0)
- **Gimzzy**

See [CREDITS.md](CREDITS.md) and [LICENSE](LICENSE) (GNU General Public License v3.0) for full details.
