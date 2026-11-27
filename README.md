<div align="center">
  <img src="assets/social-preview.jpg" alt="Spectra Disc Jockey Pro — Dual-Deck Bit-Pure 192 kHz DJ Mixing Studio" width="100%" />
  <br /><br />
  <p>
    <a href="https://github.com/Creator-NL/SpectraDiscJockeyPro/releases"><img src="https://img.shields.io/badge/Download-v1.0.0%20Setup%20%26%20Portable-22E8FF?style=for-the-badge" alt="Download Release v1.0.0" /></a>
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-22E87A?style=for-the-badge" alt="MIT License" /></a>
    <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-151C36?style=for-the-badge" alt="Windows x64" />
    <img src="https://img.shields.io/badge/Audio-Bit--Pure%20192%20kHz%20WASAPI-FF4D6D?style=for-the-badge" alt="192 kHz Bit-Pure" />
    <img src="https://img.shields.io/badge/Telemetry-Zero%20%2F%20100%25%20Offline-FF2BD6?style=for-the-badge" alt="Zero Telemetry" />
  </p>

  <p><em>Crafted by <a href="https://github.com/Creator-NL">Creator-NL / Biohazard Corp</a></em></p>
</div>

---

## What Is Spectra Disc Jockey Pro?

**Spectra Disc Jockey Pro** is a free, open-source, standalone **Dual-Deck Bit-Pure `192 kHz` DJ Mixing Studio** for Windows 10 & Windows 11 (`x64`).

Born from the DJ studio engine inside [Spectra Realtek Studio](https://github.com/Creator-NL/SpectraRealtekStudio), **Spectra Disc Jockey Pro** strips away hardware-specific tabs and works **universally on every Windows audio device** — internal sound cards, USB DACs, DJ controllers, studio audio interfaces, headphones, Bluetooth speakers, VR audio devices, and HDMI outputs — with **zero accounts, zero subscriptions, zero ads, and zero telemetry**.

---

## Download & Install (No .NET Installation Needed)

Grab the latest self-contained Windows 10/11 (`x64`) binaries from the **[GitHub Releases](https://github.com/Creator-NL/SpectraDiscJockeyPro/releases)** page:

| Package | File | Description |
| :--- | :--- | :--- |
| **Windows Installer** | `SpectraDiscJockeyPro-v1.0.0-Setup.exe` | Modern Inno Setup 6 installer with Start Menu & optional Desktop shortcut (installs cleanly without admin rights and coexists side-by-side with `Spectra Realtek Studio`). |
| **Portable Edition** | `SpectraDiscJockeyPro-v1.0.0-Portable.zip` | Extract anywhere and launch `SpectraDiscJockeyPro.App.exe` immediately — zero installation required. |
| **Checksums** | `SHA256SUMS.txt` | Verified SHA-256 checksums for both packages. |

---

## Audio Signal & Mixing Architecture

```mermaid
flowchart LR
    CRATE["Local Music & Music Video Crate\nMP3 • FLAC • WAV (16/24/32f) • M4A • OGG • MP4/MKV"]
    DEC["Bit-Pure Media Foundation & Native WAV Decoder\n44.1 / 48 / 88.2 / 96 / 192 kHz + Auto-BPM & Key Cache"]
    DECKA["Deck A (Cyan)\n60 FPS Vinyl • 0.01% Pitch • SYNC • Loop • Hot Cues"]
    DECKB["Deck B (Crimson)\n60 FPS Vinyl • 0.01% Pitch • SYNC • Loop • Hot Cues"]
    DSP["24 dB/oct LR4 Isolator EQ & 4-Band Mid/Side Stems\nVocal • Instru • Bass • Kick Kill • HiHat Kill • Stems FX + 3-Slot FX"]
    MIX["2-Ch Pro Mixer\nSaved Track Gain • Center MSTR Headroom • Grab-Glow Faders • Crossfader"]
    OUT["Universal Windows WASAPI Output\nAny Sound Card • USB DAC • Headphones • DJ Controller"]
    COMP["Companion Studio Tools\n● REC MIX Lossless WAV • ✂ Sample & Loop Editor • 📊 60 FPS Pop-Out Visualizer"]

    CRATE --> DEC
    DEC --> DECKA
    DEC --> DECKB
    DECKA --> DSP
    DECKB --> DSP
    DSP --> MIX
    MIX --> OUT
    OUT --> COMP
```

---

## Complete Pro DJ Feature Set

### Bit-Pure `Load As-Is` Audio Engine (`44.1 kHz` — `192 kHz`)
- **Zero Unnecessary Resampling**: When `Load As-Is (Pure Native)` is checked, tracks load at their exact original sample rate (up to `192 kHz`) with **1:1 bit-exact `0.0 dB` unity pass-through** when untouched and 4-point Hermite cubic interpolation during pitch, sync, and vinyl scratching.
- **Wide Format Support**: Plays `MP3`, `FLAC`, `WAV` (`16/24/32-bit float`), `M4A`, `AAC`, `OGG`, `WMA`, `OPUS`, `AIFF`, plus audio streams directly from `MP4`, `MKV`, `WEBM`, `MOV`, and `AVI` music videos.
- **Universal Windows Output Bar**: Switch seamlessly between any active Windows playback endpoint, set Windows Default Device, adjust output volume/mute, and watch live stereo peak meters directly from the studio header.

### 60 FPS Dual Stacked Beat-Matching Waveforms & `16x` Zoom
- **Sample-Accurate `16x` Waveform Zoom**: Hover over the top dual waveforms and scroll the mouse wheel (or click `🔍−` / `1.0x` / `🔍+`) to zoom from `0.4x` wide phrase overview up to `16.0x` sample-accurate transient detail.
- **Manual `2-PT` BPM Calibrator & Draggable Beat Markers**: Click `2-PT` on Deck A or B to drop two draggable markers across `1`, `4`, `8`, or `16` beats — or double-click any beat marker to align beat 1 visually — and lock/save permanently to the track cache.
- **Collapsible Waveform Toolbar (`»` / `« ☰`)**: Collapse the top action bar into a single compact icon button so your dual beat waveforms stay 100% unobstructed while mixing.

### 2-Channel Pro Mixer (`24 dB/oct` LR4 Isolator & Anti-Clip `MSTR`)
- **Auto-Saved Per-Track `GAIN` (`-24` to `+12 dB`)**: Automatically remembers and restores your preferred gain trim for every song (`0.1 dB` mouse-wheel precision, double-click to reset).
- **Center `MSTR` Master Output Gain Knob**: Trim the combined Deck A + Deck B mix headroom smoothly to prevent clipping during double-drops while keeping Deck A & Deck B VU meters 100% independent.
- **`HIGH` / `MID` / `LOW` `24 dB/oct` Linkwitz-Riley (LR4) Total-Kill EQ + Swept Color `FILTER`**: True club-grade phase-coherent crossovers down to `-∞ dB` total kill plus resonant Low-Pass / High-Pass filter sweeps.
- **Studio Grab-Glow Faders with Anti-Spike Guard**: Channel volume faders glow Neon Cyan / Crimson when grabbed; bar clicks require **`ALT + Click`** to jump to Max/Min so an accidental click never spikes volume mid-mix.

### Real-Time 6-Pad Stems, 3-Slot FX Rack & Turntable Performance Controls
- **6 Live Stem & Isolator Pads**:
  - **`Vocal`**: 4-subband adaptive Mid/Side acapella extractor with `24 dB/oct` bass (`< 210 Hz`) and cymbal (`> 4.3 kHz`) rejection.
  - **`Instru`**: Center vocal remover preserving `100%` of kick/sub-bass, stereo synths, and hi-hats.
  - **`Bass`**: Pure `< 210 Hz` LR4 sub-bass & kick isolator (stackable with `Vocal` for Vocal + Bass!).
  - **`Kick Kill`** (`< 210 Hz = -∞ dB`), **`HiHat Kill`** (`> 2.9 kHz = -∞ dB`), and click-free BPM-synced **`Stems FX`** trance gate.
- **3-Slot Per-Deck FX Rack**: Stereo **`FLANGER`**, Hall **`REVERB`**, and BPM-swept **`WAHWAH`** with individual wet/dry sliders.
- **Turntable Precision**: 60 FPS interactive **`VINYL`** scratch platters + **`SLIP`** mode, square **`■` Stop-to-Start** buttons, drift-proof **`0.01%` Pitch Faders** (auto-resetting to `+0.00%` on track load), full 64-bit **`SYNC`**, beat-quantized **`BEAT LOOP`** (`1/2` to `16` beats + manual `IN`/`OUT`), **`MT` Master Tempo (Keylock)**, and persistent **`CUE` & `CUE 1–4`** hot cues.

### Built-In Live Mix Recorder, Sample & Loop Studio, and Pop-Out 60 FPS Visualizer
- **One-Click `● REC MIX`**: Streams your live DJ set via WASAPI Loopback directly to lossless `16-bit PCM`, `24-bit PCM` (default), or `32-bit IEEE Float` WAV files (`Spectra_DJ_Mix_yyyy-MM-dd_HH-mm-ss.wav`).
- **`✂ Sample Studio` Popup Editor**: Trim intros/outros, snap click-free zero-crossing loop points, audition loops seamlessly in real time, fade/normalize, undo/redo, and export lossless WAV loops.
- **Floating `📊 Visualizer` Window**: Resizable 60 FPS `8192-pt` FFT audio visualizer (`10` visualization modes, `8` color palettes + custom 3-stop gradients, `Always-On-Top` pin, `0%` CPU when closed).

---

## Quick Controls Cheat Sheet

| Control | Action |
| :--- | :--- |
| **Top Waveforms** | Scroll Mouse Wheel to **Zoom (`0.4x` – `16.0x`)** • Drag to scrub • Double-click a beat marker to drag beat start |
| **`CUE` & `CUE 1–4`** | **`ALT + Click`** to set & save cue point • **Click** to jump to cue (paused, ready for `▶ PLAY`) • **Right-Click** hot cue to clear |
| **Channel Volume Faders** | Drag thumb to mix • **`ALT + Click`** above/below thumb to snap to Max / Min |
| **Pitch Fader (`0.01%`)** | Hover & Scroll Wheel (`±0.01%`, `Shift + Wheel = ±0.10%`) • `Shift + Drag` for ultra-fine drag • Click `%` readout or Double-Click to reset to `+0.00%` |
| **Mixer Rotary Knobs (`HIGH`, `MID`, `LOW`, `GAIN`, `MSTR`, `FILTER`)** | Vertical Drag • Mouse Wheel (`0.1 dB` per notch) • Double-Click to reset to `0.0 dB` / Center |
| **Distraction-Free Mixing** | Click `⚙` → uncheck **Show Helpful Tooltips** to hide 100% of tooltips across all decks, knobs, and popups • Press `Esc` to exit Focus / Calibration mode |

---

## Seamless Import from Spectra Realtek Studio

On first launch, if `%LocalAppData%\SpectraRealtekStudio` exists on your PC, **Spectra Disc Jockey Pro** automatically imports a read-only copy of your already-calibrated BPMs, beat markers, saved track gains, hot cues, and custom DJ crate folders into its own independent `%LocalAppData%\SpectraDiscJockeyPro` profile — leaving `Spectra Realtek Studio` completely untouched.

---

## Building from Source

Requires **.NET 8.0 SDK** on Windows 10/11 (`win-x64`) and optional **Inno Setup 6** for building the Windows installer:

```powershell
# Run automated xUnit tests, publish self-contained win-x64 binaries, and build ZIP + Setup.exe
.\build-package.ps1 -Version 1.0.0
```

Artifacts are written to `.\dist\`:
- `SpectraDiscJockeyPro-v1.0.0-Setup.exe`
- `SpectraDiscJockeyPro-v1.0.0-Portable.zip`
- `SHA256SUMS.txt`

---

## License

Released under the [MIT License](LICENSE). Zero telemetry, zero ads, 100% local execution.
