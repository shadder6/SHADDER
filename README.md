# SHADDER Reloaded (v8.0)

**SHADDER Reloaded (v8.0)** is a ground-up rebase of the SHADDER Windows Direct3D 12 runtime & WPF launcher onto the #1 community-benchmarked **`larp-dilih 1.2.3`** core (`33.6 FPS`, `3.6 long frames/min`, `39.9 ms p99` — 14x smoother than GIMZZY v3.0 and 27x smoother than LarpNerr v2.0), fused with every verified 6 GB VRAM survival, visual-cleanliness, and micro-stutter breakthrough from **LARP-Hybrid v12.0**, **DelusionFix v1.6.0**, **GIMZZY v3.0**, **LarpNerr v2.0**, and **Project Luna**.

> **Download Ready-to-Play Build:** Grab **`SHADDER-Reloaded-Windows.zip`** from [**GitHub Releases**](https://github.com/shadder6/SHADDER/releases).

---

## Quick Start (For Players)

1. Download **`SHADDER-Reloaded-Windows.zip`** from [**Releases**](https://github.com/shadder6/SHADDER/releases) and extract it to a short folder path (for example `D:\Shadder`).
2. *(Optional — Recommended)* Double-click **`Install-Upscalers.cmd`** once to fetch official, SHA-256-verified NVIDIA DLSS & AMD FSR 3.1.6 DLLs directly from NVIDIA and AMD.
3. Launch **`Shadder.exe`**, select your own legally dumped base game folder (`game_scarlett_master.exe`), and click **Launch**.
   - Dual-GPU laptops are now handled **automatically** (`Shadder.exe` registers `GpuPreference=2;` in Windows DirectX preferences and passes `LARP_D3D12_ADAPTER=NVIDIA` for NVIDIA GPUs).
4. *(Optional — Zero In-Game Compile Stutter)* Run **`Precompile-Pipelines.cmd`** once after your first boot (choose `[1] Fast` for used + compute pipelines or `[2] Full` for all listed pipelines) to pre-build shader blobs offline.
5. Read **[HOW-TO-PLAY.txt](HOW-TO-PLAY.txt)** for `F9` / `F10` / `F11` overlay controls and troubleshooting.

> **Asset Policy:** This repository contains **zero game files, shaders, or proprietary upscaler DLLs** (see [`docs/asset-policy.md`](docs/asset-policy.md)). You must supply your own base game files.

---

## What's New in SHADDER Reloaded (v8.0)

### 1. Rebased on `larp-dilih 1.2.3` (#1 Smoothness & Clean Visuals Core)
- **Zero red/green visual corruption & clean wave32 shadows:** Built directly on DILIH 1.2.3's `larp-shader` wave32 fixes, burst-adaptive `LARP_COPY_SLABS=1` + `LARP_ONE_MAKER=1`, `LARP_BUFFER_AHEAD=1`, `LARP_RECORD_SIDE=1` (`priority` mode — huge boost on 8C/16T AMD Ryzen CPUs), `LARP_PRIORITY_BOOST=keep`, `LARP_DENORMALS=flush`, `LARP_MEMORY_SAVER=1`, and `AVX2` BCPack.
- **No leaky/regressive switches:** Intentionally avoids `LARP_HEAP_AHEAD=1` (100–120 MB/min leak), `LARP_MEMORY_EXPERIMENT=1`, `LARP_WC_KEEP=1` on <=16 GB systems (stale-page hazard), and `LARP_REFLEX_SLEEP=skip`.

### 2. Visual Perfection (Console Crispness, Zero Glitches)
- **NVIDIA Static Sampler Prime (`pipeline/samplers.rs` from Hybrid v12):** Fixes blocky shadows and dark/glitched skin on 2nd+ launches on NVIDIA Windows drivers.
- **Default `LARP_INTERP_HIGH_HALF=1` (`interphigh.rs`):** Eliminates blocky/pixelated smoke, fire, and blood rectangles (`LARP_INTERP_HIGH_HALF=0` opts out).
- **Motion-Blur Floor + Auto Game-TAA Bypass (`settings.rs`):** Keeps `MOTION_BLUR_LEAST` when motion blur is off (eliminates boxy/black screen outlines and trailing shadows) and automatically disables the title's redundant soft TAA pass whenever DLSS or FSR is active (`LARP_KEEP_GAME_TAA=1` opts out) for crisp console textures.
- **Linear-HDR ChromaScrub + AMD CAS (`sharpen.rs`):** Scrubs NaN/Inf and negative-lobe neon green outlines before sharpening.
- **Shallow-Water Target GPU Clear (`copyback.rs`, `texevents.rs`):** Zeroes shallow-water simulation targets on GPU (`LARP_WATER_CLEAR=1`) to eliminate water foam ring artifacts around the player.
- **Bink & XAsync Fixes (`bink.rs`, `xasync.rs`):** Fixes skip-intro mission crash, green TV screens, and `XAsync` shutdown/use-after-free races.

### 3. Driving Smoothness & Frame-Generation Pacing
- **Smooth FG Recovery Pacer (`dlssfg.rs` from DelusionFix 1.6.0):** Clamped `8..67 ms` (`15–125 FPS`) 3:1 EMA `smooth_step`, `schedule_pictures` + `anchor_deadlines` recovery scheduling, `250 us` spin lead, and `discard_recording` on command-list reset/drop — eliminates alternating cadence judder and car tail-flickering with **FSR 3.1.6 2x** (default).
- **Hybrid `precise_sleep` + `LARP_EVEN_PACING=1` (`frame.rs`):** Sub-millisecond frame pacing without wasting CPU cycles.
- **1-Slot DLSS/FSR Context Reuse + History Reset Guard (`dlss.rs`, `fsr.rs`):** Eliminates ~1.2 s synchronous NGX/FFX recreation hitches on frame resets and guarantees clean history reset after any skipped dispatch.
- **120 s World-Load Watchdog Feed (`pipeline/make.rs`):** Prevents false 30 s watchdog exits while loading dense areas on 6 GB / 16 GB PCs.

### 4. 6 GB VRAM Survival & 16 GB RAM Discipline
- **Low-VRAM Tier (`< 10 GiB` auto-detected):** 32 MiB texture heap slabs (`texheap.rs`), `STRATEGY_MIN_MEMORY` D3D12MA best-fit (`d3d12ma/shim.cpp`), 256 MiB carded copy-slab cap (`copyslab.rs`), 384 MiB shadow card cap & 768 MiB window cap (`shadow.rs`), 250 ms sparse tile trim (`sparse.rs`), dynamic kept-mip ceiling (`mips.rs`), and 5 s idle upload arena trim (`staging.rs`, `heapfeed.rs`).
- **Lock-Contention & CPU Overhead Reductions:**
  - `RwLock<Views>` + inline 64-bit `FxHasher` `FastMap` + read-check `forget()` (`descriptor.rs`)
  - `RwLock` RT `MAP` + cached `empty_gpu`/`counts_gpu` VAs + targeted `uav_barrier_for` (`rt.rs`)
  - Global barrier deduplication (`barriers.rs`), upload coalescing (`heapfeed.rs`), AVX2 128 B/iter `changed_runs_avx2` (`shadow.rs`)
  - Zero-overhead global allocator stub (`heapcount.rs`), 1 MiB TLS scratch in BCPack & DirectStorage (`bcpack.rs`, `dstorage/store.rs`), bounded blob writer queue (`blobs.rs`), and Whole-Program **Fat LTO** (`codegen-units = 1`).
- **Clean `settings.ini` Authority:** `Shadder.exe` scrubs stale inherited `LARP_*` env vars before launch and leaves `frame_rate` & graphics options controlled by `settings.ini` so live `F10` menu changes always work.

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

SHADDER Reloaded builds upon the open-source LARP ecosystem and community optimizations from:
- **Upstream LARP / CNF** (GPL-3.0)
- **DropItLikeItsHot** (`RicerBoy/DropItLikeItsHot` v1.2.3)
- **LARP-Hybrid** (`ancodctrl/LARP-Hybrid` v12.0)
- **DelusionFix** (`DelusionalWizard/DelusionFix` v1.6.0)
- **GIMZZY** (v3.0.0)
- **LarpNerr** (v2.0)
- **Project Luna** (`ScikuVRC/project-luna`)

See [CREDITS.md](CREDITS.md) and [LICENSE](LICENSE) (GNU General Public License v3.0) for full details.
