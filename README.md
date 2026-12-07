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

- **FSR 3.1.6 default frame generation, better paced (`dlssfg.rs`, `frame.rs`):** FSR stays the default (HUD-less MVFG and DLSS-G are switchable live in F10). FSR's frame-time input now uses DelusionFix's tested 8-67 ms clamp, generated frames are paced with a 250 us spin lead, the frame clock uses a hybrid `precise_sleep`, and interpolation is skipped only across true hitches (over 60 ms *and* well above the recent step, or over 140 ms) so steady 50-60 ms frames keep their generated frames and one-off spikes do not smear behind cars.
- **Visual fixes (`NIS_Scaler.h`, `sharpen.rs`, `dlss.rs`):** neon green/red outlines on dusk/night water, docks and wires are removed by a linear-HDR negative-lobe ChromaScrub in front of the sharpener (AMD CAS at 0.2 by default, NIS available with `LARP_SHARPEN_MODE=nis`). DLSS now never receives NaN/Inf jitter, motion-vector scale, pre-exposure or frame delta (from larp-dilih 1.2.3).
- **Console-like look restored:** the launcher no longer forces `lod_scale = 0.75` / `grass_lod = 0.75` (the title's own LOD scale is used); the swap chain is sized from the title's largest plane again (4K UI plane), as in v6.5, so the interface is crisp and the map/pause menus compose as before. `LARP_NATIVE_SWAPCHAIN=1` keeps the swap chain at the picture's size (about 100 MB less VRAM, softer interface).
- **Driving & scheduling stutter killers (`slotfree.rs`, `watch.rs`, `barriers.rs`, `resource.rs`, `recordside.rs`, `placement.rs`):** cursor-indexed slot freeing, zero-alloc write-watch/VEH fast paths, global D3D12 barrier deduplication, bounded per-thread placed-texture cache (`LARP_TEXTURE_AT_CACHE`), and render/recording thread priority & wakeup-boost protection (`LARP_RECORD_SIDE`, `LARP_PRIORITY_BOOST`) from Gimzzy v3.0.0 / dilih 1.2.3.
- **CPU frame-overhead reductions (`host.rs`, `query.rs`, `blobs.rs`, `dstorage.rs`):** doubled in-flight GPU completion queue (`LATE_MOST=512` from `project-luna` to eliminate frame-drain waits), lock-free closed-query fast exit (~7,500 skipped mutex locks/frame from `DelusionFix 1.5.2`), thread-local scratch buffer reuse in DirectStorage decompression (`dstorage.rs`), and bounded pipeline-blob writer queue (`blobs.rs`).
- **6/8/12 GB VRAM and RAM stability (`drivercache.rs`, `mips.rs`, `descriptor/stage.rs`, `cardmem.rs`):** no more 1-minute driver-cache re-trim hang, kept-mip ceiling (about 196 MiB on 6 GB cards), exited-thread staging-slot leak fix, 12 GB alias-pool sharing.
- **Whole-Program Fat LTO + AVX2 BCPack + zero-stutter F9 HUD + GTA VI window/taskbar icon + fixed offline `Precompile-Pipelines.cmd`** (removed `LARP_DRIVER_CACHE_TRIM=1` so pre-compilation completes cleanly).

### Also included (carried from v6.6/v6.7, all cache-neutral)
- Upstream PR #554 DLSS-G ghosting fix and Streamline log de-duplication (`dlssfg.rs`, `streamline.rs`); HUD-less MVFG with HDR10 PQ + NaN/div-by-zero hardening (`mvfg.rs`, `mvfg.hlsl`).
- D3D12 barrier `ACCESS_COMMON` fix (error 1331), indirect dispatch `SPLIT = 4` for above 1440p, `frame_rate = off` choice, `SW_RESTORE` before borderless maximize, opt-in `LARP_REFLEX_SLEEP=skip` (not recommended on 60 Hz laptops: it causes Present-queue stalls).
- Zero-stutter F9 HUD (`private_bytes`), AVX2 BCPack decoding, 64 MiB shadow snapshot pool cap, 64 KiB list retention cap, hoisted RT transform loads, Whole-Program Fat LTO.
- Keeps the existing shader/pipeline cache: nothing in `larp-shader`, `shader_cache.rs` or `shaders/replace` changed, so an existing cache keeps its 100% hit rate.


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
- **DropItLikeItsHot** (`RicerBoy/DropItLikeItsHot` v1.2.3)
- **POLSKAGUROM** (`polackangry/POLSKAGUROM` v1.1.0)
- **DelusionFix** (`DelusionalWizard/DelusionFix` v1.5.2)
- **project-luna** (`ScikuVRC/project-luna`)
- **gamingwithhomie/larp** (`gamingwithhomie/larp` v1.2.2)
- **Gimzzy** (v3.0.0)

See [CREDITS.md](CREDITS.md) and [LICENSE](LICENSE) (GNU General Public License v3.0) for full details.
