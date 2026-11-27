using System;
using System.IO;
using SpectraDiscJockeyPro.Core.Models;
using SpectraDiscJockeyPro.Core.Services;
using Xunit;

namespace SpectraDiscJockeyPro.Tests;

public sealed class DjProTests
{
    [Fact]
    public void HostService_DiscoversEndpoints_And_PersistsSettings()
    {
        using var host = new DjStudioHostService();
        var endpoints = host.DiscoverEndpoints();
        Assert.NotNull(endpoints);

        var settings = host.Presets.LoadAppSettings();
        Assert.NotNull(settings);
        Assert.InRange(settings.MixRecordingBitDepth, 16, 32);

        var ep = new RealtekEndpointInfo
        {
            FriendlyName = "Headphones (Oculus Virtual Audio Device)",
            DeviceDescription = "Oculus Virtual Audio Device",
            DeviceState = 1,
            IsDefaultMultimedia = true
        };
        Assert.Equal("Headphones (Oculus Virtual Audio Device) [Default]", ep.DisplayLabel);
        Assert.Equal(ep.DisplayLabel, ep.ToString());
    }

    [Fact]
    public void Native192kHz_LoadAsIs_BitExact_MasterGain_Sync_Cues_And_StopToStart()
    {
        using var mixer = new DjMixerEngineService();
        mixer.PureNativeQualityMode = true;
        mixer.Crossfader = 0.0;
        mixer.MasterGainDb = 0.0;

        const int sr = 192000;
        const int frames = 4096;
        float[] leftA = new float[frames];
        float[] rightA = new float[frames];
        float[] leftB = new float[frames];
        float[] rightB = new float[frames];

        for (int i = 0; i < frames; i++)
        {
            leftA[i] = 0.75f * MathF.Sin(2f * MathF.PI * 440f * i / sr);
            rightA[i] = -0.60f * MathF.Cos(2f * MathF.PI * 880f * i / sr);
            leftB[i] = 0.85f;
            rightB[i] = 0.85f;
        }

        var trackA = new DjLoadedTrack
        {
            FilePath = @"C:\Music\DeckA_192k.wav",
            Artist = "Spectra",
            Title = "BitPure 192",
            SampleRate = sr,
            TotalFrames = frames,
            DetectedBpm = 138.00,
            FirstBeatSec = 0.0,
            MusicalKey = "Am",
            Left = leftA,
            Right = rightA
        };

        var trackB = new DjLoadedTrack
        {
            FilePath = @"C:\Music\DeckB_192k.wav",
            Artist = "Spectra",
            Title = "Sync Target",
            SampleRate = sr,
            TotalFrames = frames,
            DetectedBpm = 128.00,
            FirstBeatSec = 0.0,
            MusicalKey = "Am",
            Left = leftB,
            Right = rightB
        };

        // Pitch must reset cleanly to 0.00% on new track load
        mixer.DeckA.PitchPercent = -4.23;
        mixer.LoadTrackToDeck(DjDeckId.DeckA, trackA);
        Assert.Equal(0.0, mixer.DeckA.PitchPercent, 6);

        // Verify 1:1 bit-exact pass-through in Load As-Is mode
        mixer.DeckA.IsPlaying = true;
        float[] outL = new float[512];
        float[] outR = new float[512];
        mixer.MixStereoBuffer(outL, outR, 512, sr);

        for (int i = 0; i < 512; i++)
        {
            Assert.Equal(leftA[i], outL[i], 6);
            Assert.Equal(rightA[i], outR[i], 6);
        }

        // Verify ALT+Click Main CUE set & Normal Click CUE jump-and-pause
        mixer.DeckA.PlayheadFrame = 1200;
        Assert.True(mixer.TriggerMainCue(DjDeckId.DeckA, setCuePoint: true));
        Assert.Equal(1200L, trackA.CueFrame);

        mixer.DeckA.PlayheadFrame = 2500;
        mixer.DeckA.IsPlaying = true;
        Assert.True(mixer.TriggerMainCue(DjDeckId.DeckA, setCuePoint: false));
        Assert.False(mixer.DeckA.IsPlaying);
        Assert.Equal(1200.0, mixer.DeckA.PlayheadFrame, 3);

        // Verify Square Stop-to-Start rewinds to 0:00.0
        mixer.StopAndReturnToStart(DjDeckId.DeckA);
        Assert.False(mixer.DeckA.IsPlaying);
        Assert.Equal(0.0, mixer.DeckA.PlayheadFrame, 5);

        // Verify full 64-bit Beat-Sync precision (128.00 BPM -> 138.00 BPM)
        mixer.LoadTrackToDeck(DjDeckId.DeckB, trackB);
        mixer.SyncDeck(DjDeckId.DeckB);
        Assert.Equal(138.00, mixer.DeckB.EffectiveBpm, 5);

        // Verify Center MSTR Master Gain (-6.0206 dB = 0.5x) prevents dual-deck clipping while keeping per-deck VU at 0.85
        for (int i = 0; i < frames; i++)
        {
            leftA[i] = 0.85f;
            rightA[i] = 0.85f;
        }
        mixer.DeckA.PitchPercent = 0.0;
        mixer.DeckB.PitchPercent = 0.0;
        mixer.DeckA.PlayheadFrame = 0;
        mixer.DeckB.PlayheadFrame = 0;
        mixer.DeckA.IsPlaying = true;
        mixer.DeckB.IsPlaying = true;
        mixer.MasterGainDb = -6.0206;

        mixer.MixStereoBuffer(outL, outR, 256, sr);
        Assert.InRange(outL[10], 0.84f, 0.86f);
        Assert.InRange(mixer.DeckA.PeakLeft, 0.84f, 0.86f);
        Assert.InRange(mixer.DeckB.PeakLeft, 0.84f, 0.86f);
    }

    [Fact]
    public void LinkwitzRiley24dB_Stems_Isolate_Vocal_Instru_Bass_And_Kills()
    {
        using var mixer = new DjMixerEngineService();
        mixer.PureNativeQualityMode = true;

        const int sr = 96000;
        const int frames = 24000; // 250 ms warm-up + steady-state measurement
        float[] left = new float[frames];
        float[] right = new float[frames];

        // Composite mix: 60 Hz Sub-Bass (center) + 1000 Hz Lead Vocal (center) + 9000 Hz Wide Stereo Hi-Hat (out-of-phase side)
        for (int i = 0; i < frames; i++)
        {
            float bass = 0.35f * MathF.Sin(2f * MathF.PI * 60f * i / sr);
            float vocal = 0.35f * MathF.Sin(2f * MathF.PI * 1000f * i / sr);
            float hat = 0.25f * MathF.Sin(2f * MathF.PI * 9000f * i / sr);
            left[i] = bass + vocal + hat;
            right[i] = bass + vocal - hat;
        }

        var track = new DjLoadedTrack
        {
            FilePath = @"C:\Music\StemsTest.wav",
            Artist = "Spectra",
            Title = "LR4 Stems",
            SampleRate = sr,
            TotalFrames = frames,
            DetectedBpm = 130.0,
            Left = left,
            Right = right
        };

        mixer.LoadTrackToDeck(DjDeckId.DeckA, track);
        float[] outL = new float[8192];
        float[] outR = new float[8192];

        // 1. Bass Stem Solo: keeps 60 Hz, rejects 1000 Hz & 9000 Hz
        mixer.DeckA.PadBassActive = true;
        mixer.DeckA.PlayheadFrame = 0;
        mixer.DeckA.IsPlaying = true;
        mixer.MixStereoBuffer(outL, outR, 8192, sr);
        double bass60InBassStem = GoertzelMag(outL, 4096, 4096, 60.0, sr);
        double voc1kInBassStem = GoertzelMag(outL, 4096, 4096, 1000.0, sr);
        Assert.True(bass60InBassStem > 0.25, $"Expected strong 60 Hz in Bass stem, got {bass60InBassStem}");
        Assert.True(voc1kInBassStem < 0.02, $"Expected <2% 1 kHz bleed in Bass stem, got {voc1kInBassStem}");

        // 2. Vocal Stem Solo: keeps 1000 Hz center vocal, rejects 60 Hz bass & 9000 Hz hi-hat
        mixer.DeckA.PadBassActive = false;
        mixer.DeckA.PadVocalActive = true;
        mixer.DeckA.PlayheadFrame = 0;
        mixer.DeckA.IsPlaying = true;
        mixer.MixStereoBuffer(outL, outR, 8192, sr);
        double bass60InVocal = GoertzelMag(outL, 4096, 4096, 60.0, sr);
        double voc1kInVocal = GoertzelMag(outL, 4096, 4096, 1000.0, sr);
        double hat9kInVocal = GoertzelMag(outL, 4096, 4096, 9000.0, sr);
        Assert.True(voc1kInVocal > 0.25, $"Expected strong 1 kHz vocal, got {voc1kInVocal}");
        Assert.True(bass60InVocal < 0.03, $"Expected deep 60 Hz rejection in Vocal stem, got {bass60InVocal}");
        Assert.True(hat9kInVocal < 0.04, $"Expected deep 9 kHz hi-hat rejection in Vocal stem, got {hat9kInVocal}");

        // 3. Instru Stem (Vocal Remover): preserves 100% of 60 Hz bass & 9000 Hz stereo hi-hats while cancelling 1000 Hz center vocal
        mixer.DeckA.PadVocalActive = false;
        mixer.DeckA.PadInstruActive = true;
        mixer.DeckA.PlayheadFrame = 0;
        mixer.DeckA.IsPlaying = true;
        mixer.MixStereoBuffer(outL, outR, 8192, sr);
        double bass60InInstru = GoertzelMag(outL, 4096, 4096, 60.0, sr);
        double voc1kInInstru = GoertzelMag(outL, 4096, 4096, 1000.0, sr);
        double hat9kInInstru = GoertzelMag(outL, 4096, 4096, 9000.0, sr);
        Assert.True(bass60InInstru > 0.28, $"Expected full 60 Hz bass in Instru stem, got {bass60InInstru}");
        Assert.True(hat9kInInstru > 0.18, $"Expected stereo 9 kHz preserved in Instru stem, got {hat9kInInstru}");
        Assert.True(voc1kInInstru < 0.03, $"Expected center 1 kHz vocal cancelled in Instru stem, got {voc1kInInstru}");
    }

    [Fact]
    public void SampleEditor_ZeroCrossingSnap_Trim_Undo_And_24BitWavExport()
    {
        using var editor = new AudioSampleEditorService();
        const int sr = 96000;
        const int frames = 9600;
        float[] left = new float[frames];
        float[] right = new float[frames];

        for (int i = 0; i < frames; i++)
        {
            float s = 0.8f * MathF.Sin(2f * MathF.PI * 200f * i / sr);
            left[i] = s;
            right[i] = s;
        }

        editor.LoadRawBuffer(left, right, sr, "LoopTest.wav");
        Assert.Equal(sr, editor.SampleRate);
        Assert.Equal(frames, editor.TotalFrames);

        editor.SetSelectionRange(1213, 6017, applyZeroCrossingSnap: true);
        Assert.True(Math.Abs(left[editor.SelectionStartFrame]) < 0.05f);

        int selLen = editor.SelectionLengthFrames;
        string tmpDir = Path.Combine(Path.GetTempPath(), "SpectraDjProTests_" + Guid.NewGuid().ToString("N"));
        string wavPath = Path.Combine(tmpDir, "ExportedLoop.wav");

        try
        {
            var clip = editor.SaveSelectionToWav(wavPath, RecordingBitFormat.Pcm24);
            Assert.True(File.Exists(wavPath));
            Assert.True(clip.FileSizeBytes > 44);

            Assert.True(DjTrackDecoderService.TryDecodeWavNative(wavPath, out float[] decL, out _, out int decSr, preserveNativeSampleRate: true));
            Assert.Equal(sr, decSr);
            Assert.Equal(selLen, decL.Length);

            Assert.True(editor.TrimBeforeStart());
            Assert.True(editor.TotalFrames < frames);
            Assert.True(editor.Undo());
            Assert.Equal(frames, editor.TotalFrames);
        }
        finally
        {
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true); } catch { }
        }
    }

    private static double GoertzelMag(float[] samples, int start, int count, double targetHz, int sampleRate)
    {
        double k = count * targetHz / sampleRate;
        double w = 2.0 * Math.PI * k / count;
        double cosine = Math.Cos(w);
        double coeff = 2.0 * cosine;
        double q0, q1 = 0.0, q2 = 0.0;
        for (int i = 0; i < count; i++)
        {
            q0 = coeff * q1 - q2 + samples[start + i];
            q2 = q1;
            q1 = q0;
        }
        double real = q1 - q2 * cosine;
        double imag = q2 * Math.Sin(w);
        return (2.0 * Math.Sqrt(real * real + imag * imag)) / count;
    }
}
