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

- **FSR 3.1.6 default frame generation, smooth recovery & clean pacing (`dlssfg.rs`, `frame.rs`):** FSR 3.1.6 stays the default (HUD-less MVFG and DLSS-G are switchable live in F10). Uses a 4-slot depth/motion-vector input-copy ring (`COPY_SETS=4` from `larp-dilih 1.2.3`), DelusionFix 1.6.0's smoothed `8..67 ms` (`15–125 fps`) `smooth_step` interval + `schedule_pictures` recovery pacing (eliminating alternating `15 (20) fps` cadence judder while driving), 250 us generated-frame spin lead, and hybrid `precise_sleep`.
- **Visual fixes & PS5 crispness (`settings.rs`, `shader_replace.rs`, `NIS_Scaler.h`, `sharpen.rs`, `dlss.rs`, Launcher):** ports CNF / DelusionFix 1.6.0's `motion_blur_floor` (`MOTION_BLUR_LEAST`) to prevent blocky/black outlines and rectangular viewport borders when motion blur is off; leaves out `191ecaed66eea3b1` (`CS_ShadowRenderTiledCascades`) by default (#180 16x16 blocky shadow tiles) while keeping `rt_directional_shadows >= medium` + `rt_dynamic_shadows` on in `reduced` RT (`shadow_soft_shadows=low`); removes neon green outlines via linear-HDR ChromaScrub + **AMD CAS (0.4 default)**; and pairs **DLSS Balanced (`Preset M`)** with **`--stream-budget 2800`** + **`lod_scale=0.85` / `grass_lod=0.75`** + **`texture_streaming_quality=high`** so streamed open-world/interior/phone textures stay crisp without starving 6 GB VRAM.
- **Native-sized swap chain & console LOD (`host.rs`, Launcher):** the launcher preserves the title's console `lod_scale` and `grass_lod` for authentic draw distance, while keeping the swap chain at native output size (`1920x1080` at 1080p) by default (matching v6.9's 8.2 ms prep & saving ~100 MB VRAM on 6 GB laptops; `LARP_4K_UI_SWAPCHAIN=1` restores 4K UI stretch).
- **Driving & scheduling stutter killers (`slotfree.rs`, `watch.rs`, `barriers.rs`, `resource.rs`, `recordside.rs`, `placement.rs`):** cursor-indexed slot freeing, zero-alloc write-watch/VEH fast paths, global D3D12 barrier deduplication, bounded per-thread placed-texture cache (`LARP_TEXTURE_AT_CACHE`), Windows wakeup priority boost protection (`LARP_PRIORITY_BOOST=keep`) & denormal flush (`LARP_DENORMALS=flush`), with `LARP_RECORD_SIDE` opt-in (`=1`) so 8-core CPUs don't over-subscribe all 16 threads at prio 15.
- **CPU frame-overhead & 16 GB RAM reductions (`host.rs`, `query.rs`, `blobs.rs`, `dstorage.rs`):** doubled in-flight GPU completion queue (`LATE_MOST=512` from `project-luna`), **`LARP_MEMORY_SAVER=1`** (`ram_idle_ms` 5s/3s GC from `dilih 1.2.3` to curb 16 GB laptop RAM pressure), lock-free closed-query fast exit (`query.rs`, ~7,500 skipped mutex locks/frame from `DelusionFix 1.5.2`), thread-local scratch buffer reuse in DirectStorage decompression (`dstorage.rs`), and bounded pipeline-blob writer queue (`blobs.rs`).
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
