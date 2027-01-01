# SHADDER Native 1 — License & Open-Source Attribution

**SHADDER Native 1** is distributed under the **GNU General Public License v3.0 or later** ([LICENSE](LICENSE)).

The full Native 1 source tree corresponding to each release is distributed in `SHADDER-Native-1-Source.rar` on the [Releases](https://github.com/shadder6/SHADDER/releases/tag/native-1) page alongside third-party license files in `licenses/`.

---

## Upstream Native & Compatibility Runtime Projects (GPL-3.0-or-later)
SHADDER Native 1 builds upon and incorporates open-source fixes and renderer work from the GPL-3.0 GTA VI PC compatibility ecosystem, including:

- **Tequila** (`recompdev/tequila`) — Native Direct PC D3D12 runtime, shader pipeline & stability base
- **Darner** (`C-GDev`) — Native PC renderer architecture, pack builder (`render.pack`) & shader overrides
- **Hustler** (`CoinTosser`) — Native PC execution & shader pack foundation
- **VODKA / Vodka Continued** (`skuza-oss`, `ClemEsBot1`) — Shader & stability fixes (including 256-frame reflection grain & low-VA/CPU worker fixes)
- **Nerr** (`larp-nerr`), **Xiaohu** (`larpxiaohu`), **Beer** (`Beer-XOF`), **Fidelity** (`808squigg`), **Shiraz** (`2archiver`), **QFV** (`lewisdoesstuff`) — Cherry-picked VRAM, RT, streaming, and compatibility fixes

---

## Bundled Mods & Tools
- **Kerosene** — In-game mod menu (`licenses/Kerosene-LICENSE.txt`, `licenses/THIRD-PARTY.txt`)
- **ViceHook** (`0x000NULL/vicehook`, MIT) — Mod loader & plugin host (`licenses/ViceHook-LICENSE.txt`, `licenses/ViceHook-NOTICE.md`)
- **GTA VI Self Radio / Spotify Radio** — Local car radio integration base (`licenses/GTA-VI-Spotify-Radio-LICENSE.txt`)

---

## Third-Party Libraries & Components
- **D3D12 Memory Allocator (AMD, MIT)**
- **libdeflate (MIT)** — Fast zlib/DEFLATE decompression
- **Opus (BSD-3-Clause)** — Audio decoding
- **AMD FidelityFX CAS / FSR (MIT)**
- **NVIDIA Image Scaling / Streamline / DLSS SDK**
- **Intel XeSS SDK**
- **SDL 3 (zlib)** — Controller input support (`licenses/SDL3-LICENSE.txt`)
- **VI-Ultrawide (MIT)** — Aspect ratio & ultrawide patches

---

No copyrighted game executables or game assets are distributed by SHADDER. Users must supply their own legally owned game files.
