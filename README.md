# SHADDER v9.0

**SHADDER v9.0** is an optimized Windows Direct3D 12 runtime & portable WPF launcher for running GTA VI cleanly on 6 GB+ GPUs (including RTX 3060 / 4050 / 4060 laptops and desktop NVIDIA / AMD GPUs), built on the `larp-dilih 1.2.4.2` + `larpcity 1.2.x` open-source core with whole-program **Fat LTO** (`codegen-units = 1`).

> **Download Ready-to-Play Build:** Grab **`SHADDER-v9.0-Windows.zip`** from [**GitHub Releases**](https://github.com/shadder6/SHADDER/releases).

---

## Quick Start (4 Steps — Read Before Launching!)

1. **Extract the FULL ZIP first** to a short folder path (for example `C:\SHADDER` or `D:\SHADDER`).
   - Do **not** run `Shadder.exe` from inside WinRAR, 7-Zip, or Windows Explorer's ZIP preview.
   - Make sure [Microsoft Visual C++ 2015-2022 Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe) and your latest **NVIDIA / AMD GPU driver** are installed.
2. **Run `Install-Upscalers.cmd` once** to download official, SHA-256-verified **NVIDIA DLSS 310.9.16**, **AMD FidelityFX FSR 3.1.6**, and **NVIDIA Streamline 2.14.16** directly from NVIDIA's and AMD's official GitHub repositories.
   - *RTX 20 / 30 users:* Accept Streamline (`Y`), then click **"Install / Update MFG Unlocker"** inside `Shadder.exe` -> *Display & DLSS* for smooth 2x DLSS Frame Generation!
3. **Open `Shadder.exe`**, browse to your own legally obtained `game_scarlett_master.exe`, and click **PLAY**.
   - Dual-GPU laptops are handled automatically (`Shadder.exe` registers High Performance dGPU preference and auto-detects NVIDIA vs AMD upscalers).
4. **First-launch dark screen is normal (1–4 minutes):** On your very first launch, the engine warms core GPU shader pipelines once (progress bar across the top). Do **not** close it — input unlocks automatically at 100%, and every future launch opens in seconds.
   - *(Optional)* Run **`Precompile-Pipelines.cmd`** once after your first boot to pre-build remaining shader blobs offline.

Read **[HOW-TO-PLAY.txt](HOW-TO-PLAY.txt)** for `F9` / `F10` / `F11` hotkeys and troubleshooting.

> **Asset Policy:** This repository and release ZIP contain **zero copyrighted game files and zero redistributed proprietary upscaler or MFG-Unlocker binaries** (see [`docs/asset-policy.md`](docs/asset-policy.md)). Official upscalers are downloaded directly from NVIDIA / AMD via `Install-Upscalers.cmd`.

---

## Highlights in SHADDER v9.0

### 1. Smooth Native FPS & Anti-Stutter Engine
- **DirectStorage Oldest-Batch-First + Costliest-First Scheduling (`dstorage.rs`):** Finishes texture streaming batches in exact ring retirement order (`LARP_DSTORAGE_ORDER=oldest`, 6 workers, 48 MB staging) so roads, buildings, and trees stream cleanly while driving fast.
- **Zero Card-Slab Overflow Stalls (`384 MB` Card Copy Slabs + `LARP_WC_KEEP=1` 64 MB + `LARP_PIPELINE_WAIT_MS=16`):** Eliminates frame-thread `CreateCommittedResource` and `VirtualAlloc`/`Free` stutters while obeying VRAM budget caps.
- **Zero-Visual-Risk GPU Optimizations:** Scoped buffer-copy barriers (`LARP_SCOPED_COPY_BARRIER=1`), batched legacy transitions (`LARP_BATCH_TRANSITIONS=1`), `BindFast` (`LARP_BIND_FAST=1`), `larp-reaper` background COM drops, 32-copy view cache, 85% empty texture-heap release, and Fat LTO.

### 2. Clean Console Visuals & Edge-to-Edge Fullscreen
- **Zero RGB Night/Water Outlines:** V4 Post-Composite SDR `EdgeFringeScrub` (`postfx.rs`) + Linear-HDR `CAS` `ChromaScrub` (`sharpen.rs`).
- **Zero Fast-Car Ghost Trails:** Uses **DLSS Preset M** (NVIDIA 2nd-gen Transformer tuned for Balanced/Performance) by default, with Preset K & E selectable.
- **Clean Shadows & All 154 `shader-replace` Files Bundled:** Eliminates grainy vehicle shadows, 16×16 staircase shadows, and NVIDIA stale user-data flickers (`USER_ZERO`).
- **In-Game `F10` SHADDER v9.0 Menu:** Unlocked live **Resolution** switcher, **Restart game**, and **Exit game** (cleanly wired to `lifecycle::end_title` + `WM_CLOSE` interception so Exit, Restart, Window `X`, and `Alt+F4` never hang).

### 3. Bulletproof Portable Launcher (`Shadder.exe`)
- **Embedded Artwork:** `hero.jpg`, `svi_icon.png`, and `shadder.ico` are embedded inside `Shadder.exe` and loaded via `MemoryStream` — never renders a black launcher background on any path or PC.
- **Fresh-PC Guards:** Detects unextracted ZIP runs, auto-detects NVIDIA vs AMD/Intel GPUs and installed upscaler DLLs, offers 1-click `Install-Upscalers.cmd` when missing, and shows clear startup error diagnostics + log viewer if launch fails.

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

## Credits & License
SHADDER v9.0 builds upon the open-source LARP / CNF / DropItLikeItsHot / larpcity community projects under the GNU General Public License v3.0. See [CREDITS.md](CREDITS.md) and [LICENSE](LICENSE).
