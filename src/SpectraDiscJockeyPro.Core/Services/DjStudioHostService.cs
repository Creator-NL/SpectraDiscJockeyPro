using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;
using SpectraDiscJockeyPro.Core.Interop;
using SpectraDiscJockeyPro.Core.Models;

namespace SpectraDiscJockeyPro.Core.Services;

/// <summary>
/// Lightweight settings &amp; user preference persistence for Spectra Disc Jockey Pro.
/// </summary>
public sealed class DjSettingsService
{
    private readonly string _settingsFilePath;

    public DjSettingsService()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appDir = Path.Combine(localAppData, "SpectraDiscJockeyPro");
        Directory.CreateDirectory(appDir);
        _settingsFilePath = Path.Combine(appDir, "settings.json");

        // On first launch, seed DJ custom folders & DJ preferences from SpectraRealtekStudio if present
        if (!File.Exists(_settingsFilePath))
        {
            try
            {
                string studioSettings = Path.Combine(localAppData, "SpectraRealtekStudio", "settings.json");
                if (File.Exists(studioSettings))
                {
                    File.Copy(studioSettings, _settingsFilePath, overwrite: false);
                }
            }
            catch
            {
                // Ignore if unavailable
            }
        }
    }

    public AppUserSettings LoadAppSettings()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                var loaded = JsonSerializer.Deserialize<AppUserSettings>(json);
                if (loaded != null)
                    return loaded;
            }
        }
        catch
        {
            // Fall back to clean defaults
        }

        return new AppUserSettings();
    }

    public void SaveAppSettings(AppUserSettings settings)
    {
        try
        {
            string json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
            // Ignore transient IO locks
        }
    }
}

/// <summary>
/// Universal Windows 10/11 Audio &amp; Dual-Deck Pro DJ Studio Host Service.
/// Works on ALL Windows audio hardware (Realtek, USB DACs, DJ Controllers, Focusrite, Bluetooth, HDMI)
/// with zero hardware-vendor restrictions.
/// </summary>
public sealed class DjStudioHostService : IDisposable
{
    private const string MmDevicesBaseKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio";

    public CoreAudioInterop CoreAudio { get; } = new();
    public PolicyConfigInterop PolicyConfig { get; } = new();
    public DjSettingsService Presets { get; } = new();
    public SpeakerTestToneService TestTones { get; } = new();
    public UpdateCheckService Updates { get; } = new();
    public WasapiLoopbackAnalyzer Visualizer { get; } = new();
    public AudioRecorderService Recorder { get; } = new();
    public DjTrackDecoderService DjDecoder { get; } = new();
    public DjMixerEngineService DjMixer { get; } = new();

    /// <summary>
    /// Discovers all active Windows playback (Render) and recording (Capture) audio endpoints across all sound cards.
    /// </summary>
    public List<RealtekEndpointInfo> DiscoverEndpoints()
    {
        var list = new List<RealtekEndpointInfo>();
        string? defRenderMm = CoreAudio.TryGetDefaultEndpointId(AudioEndpointFlow.Render, 1);
        string? defRenderComm = CoreAudio.TryGetDefaultEndpointId(AudioEndpointFlow.Render, 2);
        string? defCaptureMm = CoreAudio.TryGetDefaultEndpointId(AudioEndpointFlow.Capture, 1);
        string? defCaptureComm = CoreAudio.TryGetDefaultEndpointId(AudioEndpointFlow.Capture, 2);

        ScanActiveFlowEndpoints(AudioEndpointFlow.Render, "0.0.0.00000000", defRenderMm, defRenderComm, list);
        ScanActiveFlowEndpoints(AudioEndpointFlow.Capture, "0.0.1.00000000", defCaptureMm, defCaptureComm, list);

        return list
            .OrderBy(e => e.DataFlow)
            .ThenByDescending(e => e.IsDefaultMultimedia)
            .ThenBy(e => e.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public bool SetDefaultEndpoint(string endpointId)
    {
        if (string.IsNullOrWhiteSpace(endpointId))
            return false;

        return PolicyConfig.TrySetDefaultEndpoint(endpointId);
    }

    private static void ScanActiveFlowEndpoints(
        AudioEndpointFlow flow,
        string prefix,
        string? defMmId,
        string? defCommId,
        List<RealtekEndpointInfo> list)
    {
        string subPath = $@"{MmDevicesBaseKey}\{(flow == AudioEndpointFlow.Render ? "Render" : "Capture")}";
        try
        {
            using var flowKey = Registry.LocalMachine.OpenSubKey(subPath, false);
            if (flowKey == null)
                return;

            foreach (string guidName in flowKey.GetSubKeyNames())
            {
                using var epKey = flowKey.OpenSubKey(guidName, false);
                if (epKey == null)
                    continue;

                uint state = 0;
                if (epKey.GetValue("DeviceState") is int dsInt)
                    state = unchecked((uint)dsInt);

                // Include only active, connected Windows audio endpoints (DEVICE_STATE_ACTIVE == 1)
                if (state != 1u)
                    continue;

                using var propsKey = epKey.OpenSubKey("Properties", false);
                if (propsKey == null)
                    continue;

                string connectorName = propsKey.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2")?.ToString() ?? string.Empty;
                string adapterName = propsKey.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6")?.ToString() ?? string.Empty;

                string fullLabel = !string.IsNullOrWhiteSpace(connectorName) && !string.IsNullOrWhiteSpace(adapterName)
                    ? $"{connectorName} ({adapterName})"
                    : !string.IsNullOrWhiteSpace(connectorName)
                        ? connectorName
                        : !string.IsNullOrWhiteSpace(adapterName)
                            ? adapterName
                            : guidName;

                string endpointId = $"{prefix}.{guidName}";
                list.Add(new RealtekEndpointInfo
                {
                    EndpointId = endpointId,
                    GuidPart = guidName,
                    FriendlyName = fullLabel,
                    DeviceDescription = adapterName,
                    DataFlow = flow,
                    DeviceState = state,
                    IsRealtek = adapterName.Contains("Realtek", StringComparison.OrdinalIgnoreCase),
                    IsDefaultMultimedia = string.Equals(endpointId, defMmId, StringComparison.OrdinalIgnoreCase),
                    IsDefaultCommunications = string.Equals(endpointId, defCommId, StringComparison.OrdinalIgnoreCase)
                });
            }
        }
        catch
        {
            // Ignore restricted registry reads
        }
    }

    public void Dispose()
    {
        TestTones.Stop();
        Visualizer.Dispose();
        Recorder.Dispose();
        DjMixer.Dispose();
    }
}
