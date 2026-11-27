# Changelog — Spectra Disc Jockey Pro

## [1.0.0] — 2026-11-27

### Initial Standalone Release
- **Dedicated Single-Window Pro DJ Console**: Extracted the complete Dual-Deck DJ Mixing Studio from `Spectra Realtek Studio v1.1.1` into a standalone, hardware-agnostic Windows 10/11 (`win-x64`) DJ application (`SpectraDiscJockeyPro`).
- **Universal Windows Audio Support**: Connects to any active Windows CoreAudio / WASAPI playback device (internal sound cards, USB DACs, DJ controllers, Bluetooth, headphones, HDMI) with a dedicated studio header bar featuring live output switching, `Set Default`, system volume/mute, and stereo peak meters.
- **Bit-Pure `192 kHz` Dual-Deck Engine**: Includes `Load As-Is (Pure Native)` `1:1` bit-exact playback, `16x` waveform zoom, `2-PT` manual BPM calibrator, collapsible waveform toolbar, `24 dB/oct` Linkwitz-Riley 3-band isolator EQ, 4-subband Mid/Side Stems (`Vocal`, `Instru`, `Bass`, `Kick Kill`, `HiHat Kill`, `Stems FX`), center `MSTR` 2-deck master gain knob, square `■` Stop-to-Start buttons, drift-proof `0.01%` pitch faders with reset-on-load, `ALT + Click` cue setting & fader protection, and Neon Cyan/Crimson Grab-Glow faders.
- **Integrated Companion Tools**: Direct one-click `● REC MIX` lossless WAV mix recording (`16/24/32-bit`), `✂ Sample Studio` zero-crossing loop editor popup, floating `60 FPS` `📊 Visualizer` window, process-wide distraction-free tooltip hiding, and automatic first-run DJ track cache seeding from `Spectra Realtek Studio`.
