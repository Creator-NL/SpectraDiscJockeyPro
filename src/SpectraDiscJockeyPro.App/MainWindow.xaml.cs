using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SpectraDiscJockeyPro.Core.Models;
using SpectraDiscJockeyPro.Core.Services;

namespace SpectraDiscJockeyPro.App;

public partial class MainWindow : Window
{
    private readonly DjStudioHostService _studio = new();
    private readonly DispatcherTimer _meterTimer;

    private List<RealtekEndpointInfo> _playbackEndpoints = new();
    private RealtekEndpointInfo? _activePlaybackEndpoint;
    private AppUserSettings _appSettings = new();

    private bool _suppressUiEvents;
    private static volatile bool _globalTooltipsEnabled = true;
    private static bool _tooltipClassHandlerRegistered;

    public MainWindow()
    {
        _suppressUiEvents = true;
        InitializeComponent();

        _appSettings = _studio.Presets.LoadAppSettings();
        _globalTooltipsEnabled = _appSettings.TooltipsEnabled;

        // Global class-level tooltip gate: intercepts ToolTipService.ToolTipOpeningEvent (RoutingStrategy.Direct)
        // across every control, slider, canvas knob, and popup window when Show Helpful Tooltips is unchecked.
        EnsureGlobalTooltipGateRegistered();

        InitializeVisualizer();
        InitializeDjStudio();
        ApplyAppSettingsToHeaderUi();
        _suppressUiEvents = false;

        _meterTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(45)
        };
        _meterTimer.Tick += MeterTimer_Tick;

        Loaded += MainWindow_Loaded;
        StateChanged += MainWindow_StateChanged;
        Closing += MainWindow_Closing;
    }

    private static void EnsureGlobalTooltipGateRegistered()
    {
        if (_tooltipClassHandlerRegistered)
            return;

        _tooltipClassHandlerRegistered = true;
        EventManager.RegisterClassHandler(
            typeof(FrameworkElement),
            ToolTipService.ToolTipOpeningEvent,
            new ToolTipEventHandler(OnClassToolTipOpening),
            handledEventsToo: true);
        EventManager.RegisterClassHandler(
            typeof(FrameworkContentElement),
            ToolTipService.ToolTipOpeningEvent,
            new ToolTipEventHandler(OnClassToolTipOpening),
            handledEventsToo: true);
    }

    private static void OnClassToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (!_globalTooltipsEnabled)
        {
            e.Handled = true;
        }
    }

    private static void ApplyTooltipStateAcrossOpenWindows(bool enabled)
    {
        _globalTooltipsEnabled = enabled;
        if (Application.Current == null)
            return;

        foreach (Window win in Application.Current.Windows)
        {
            SetElementTooltipsRecursive(win, enabled);
        }
    }

    private static void SetElementTooltipsRecursive(DependencyObject? root, bool enabled)
    {
        if (root == null)
            return;

        ToolTipService.SetIsEnabled(root, enabled);
        if (!enabled && root is FrameworkElement fe && fe.ToolTip is ToolTip openTt && openTt.IsOpen)
        {
            openTt.IsOpen = false;
        }

        if (root is Visual || root is System.Windows.Media.Media3D.Visual3D)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                SetElementTooltipsRecursive(VisualTreeHelper.GetChild(root, i), enabled);
            }
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        RefreshPlaybackEndpoints();
        InitializeDjFolderTree();
        ApplyTooltipStateAcrossOpenWindows(_appSettings.TooltipsEnabled);

        _djIsActiveTab = true;
        EnsureDjBitmaps();
        RenderDjStaticOverviews();
        _djTimer?.Start();
        _meterTimer.Start();

        if (_appSettings.ShowIdleHints)
        {
            SetStatus($"Ready — Output: {_activePlaybackEndpoint?.FriendlyName ?? "Windows Default"} • Load tracks into Deck A & Deck B to mix!");
        }
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            _djTimer?.Stop();
            if (_visPopoutWindow == null)
                StopVisualizer();
        }
        else
        {
            _djTimer?.Start();
            if (_visPopoutWindow != null && !_visPaused)
                StartVisualizer();
        }
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _meterTimer.Stop();
        _djTimer?.Stop();
        _djAnalyzeCts?.Cancel();
        CloseVisualizerPopoutOnAppExit();
        StopVisualizer();

        if (_studio.Recorder.IsRecording)
        {
            _studio.Recorder.StopRecording(keepMonitoring: false);
        }

        _studio.Dispose();
    }

    private void ApplyAppSettingsToHeaderUi()
    {
        bool prev = _suppressUiEvents;
        _suppressUiEvents = true;
        if (MnuShowTooltips != null)
            MnuShowTooltips.IsChecked = _appSettings.TooltipsEnabled;
        if (MnuShowIdleHints != null)
            MnuShowIdleHints.IsChecked = _appSettings.ShowIdleHints;

        int bits = _appSettings.MixRecordingBitDepth;
        if (bits != 16 && bits != 24 && bits != 32)
            bits = 24;
        if (MnuRec16Bit != null) MnuRec16Bit.IsChecked = bits == 16;
        if (MnuRec24Bit != null) MnuRec24Bit.IsChecked = bits == 24;
        if (MnuRec32Float != null) MnuRec32Float.IsChecked = bits == 32;
        _suppressUiEvents = prev;
    }

    // =========================================================================
    // UNIVERSAL WINDOWS AUDIO OUTPUT SELECTOR & MASTER VOLUME / METERS
    // =========================================================================

    private void RefreshPlaybackEndpoints()
    {
        string? prevId = _activePlaybackEndpoint?.EndpointId;
        var all = _studio.DiscoverEndpoints();
        _playbackEndpoints = all.Where(ep => ep.DataFlow == AudioEndpointFlow.Render).ToList();

        _suppressUiEvents = true;
        CmbPlaybackDevices.ItemsSource = _playbackEndpoints;
        _activePlaybackEndpoint = _playbackEndpoints.FirstOrDefault(ep => string.Equals(ep.EndpointId, prevId, StringComparison.OrdinalIgnoreCase))
            ?? _playbackEndpoints.FirstOrDefault(ep => ep.IsDefaultMultimedia)
            ?? _playbackEndpoints.FirstOrDefault();
        CmbPlaybackDevices.SelectedItem = _activePlaybackEndpoint;
        _suppressUiEvents = false;

        ApplyActivePlaybackEndpoint();
    }

    private void ApplyActivePlaybackEndpoint()
    {
        string? epId = _activePlaybackEndpoint?.EndpointId;
        _studio.DjMixer.SetMasterEndpoint(epId);
        OnActivePlaybackEndpointChangedForVisualizer();

        if (!string.IsNullOrWhiteSpace(epId))
        {
            if (_studio.PolicyConfig.TryGetDeviceFormat(epId, out var wfx) && wfx.nSamplesPerSec > 0)
            {
                int bits = wfx.wValidBitsPerSample > 0 ? wfx.wValidBitsPerSample : wfx.wBitsPerSample;
                TxtActiveFormatBadge.Text = $"Bit-Pure 192 kHz • Output Mix {wfx.nSamplesPerSec / 1000.0:0.#} kHz / {bits}-bit";
            }

            if (_studio.CoreAudio.TryGetEndpointVolume(epId, out float masterPct, out _, out _, out bool muted))
            {
                _suppressUiEvents = true;
                SldHeaderMasterVol.Value = Math.Round(masterPct);
                TxtHeaderMasterPct.Text = $"{(int)Math.Round(masterPct)}%";
                ChkHeaderMasterMute.IsChecked = muted;
                _suppressUiEvents = false;
            }
        }
    }

    private void CmbPlaybackDevices_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
            return;

        if (CmbPlaybackDevices.SelectedItem is RealtekEndpointInfo ep)
        {
            _activePlaybackEndpoint = ep;
            ApplyActivePlaybackEndpoint();
            SetStatus($"Switched DJ audio output to: {ep.FriendlyName}");
        }
    }

    private void BtnSetDefaultPlayback_Click(object sender, RoutedEventArgs e)
    {
        if (_activePlaybackEndpoint == null)
            return;

        if (_studio.SetDefaultEndpoint(_activePlaybackEndpoint.EndpointId))
        {
            string name = _activePlaybackEndpoint.FriendlyName;
            RefreshPlaybackEndpoints();
            SetStatus($"Set '{name}' as Windows Default Playback Device.");
        }
        else
        {
            SetStatus("Could not change Windows default playback endpoint.");
        }
    }

    private void BtnRefreshEndpoints_Click(object sender, RoutedEventArgs e)
    {
        RefreshPlaybackEndpoints();
        SetStatus($"Detected {_playbackEndpoints.Count} active Windows audio output device(s).");
    }

    private void SldHeaderMasterVol_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUiEvents || _activePlaybackEndpoint == null || !IsLoaded)
            return;

        float pct = (float)Math.Clamp(SldHeaderMasterVol.Value, 0.0, 100.0);
        TxtHeaderMasterPct.Text = $"{(int)Math.Round(pct)}%";
        _studio.CoreAudio.TrySetEndpointMasterVolume(_activePlaybackEndpoint.EndpointId, pct, ChkHeaderMasterMute.IsChecked == true);
    }

    private void ChkHeaderMasterMute_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || _activePlaybackEndpoint == null || !IsLoaded)
            return;

        bool mute = ChkHeaderMasterMute.IsChecked == true;
        float pct = (float)Math.Clamp(SldHeaderMasterVol.Value, 0.0, 100.0);
        _studio.CoreAudio.TrySetEndpointMasterVolume(_activePlaybackEndpoint.EndpointId, pct, mute);
        SetStatus(mute ? $"Muted output '{_activePlaybackEndpoint.FriendlyName}'." : $"Unmuted output '{_activePlaybackEndpoint.FriendlyName}'.");
    }

    private void MeterTimer_Tick(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
            return;

        if (_activePlaybackEndpoint != null)
        {
            if (_studio.CoreAudio.TryGetPeakMeter(_activePlaybackEndpoint.EndpointId, out _, out float peakL, out float peakR))
            {
                PbHeaderPeakL.Value = Math.Clamp(peakL * 100.0, 0.0, 100.0);
                PbHeaderPeakR.Value = Math.Clamp(peakR * 100.0, 0.0, 100.0);
            }
        }

        // Update live ● REC MIX badge & button state when recording a DJ mix
        if (_studio.Recorder.IsRecording)
        {
            var recSnap = _studio.Recorder.GetSnapshot();
            string elapsed = $"{(int)recSnap.Elapsed.TotalMinutes:00}:{recSnap.Elapsed.Seconds:00}";
            double mb = recSnap.BytesWritten / (1024.0 * 1024.0);
            TxtRecLiveBadge.Text = $"● REC MIX {elapsed} ({mb:0.0} MB)";
            TxtRecLiveBadge.Visibility = Visibility.Visible;
            if (BtnDjRecMix != null)
            {
                BtnDjRecMix.Content = $"■ STOP ({elapsed})";
                BtnDjRecMix.BorderBrush = (Brush)FindResource("Red");
            }
        }
        else if (TxtRecLiveBadge.Visibility == Visibility.Visible)
        {
            TxtRecLiveBadge.Visibility = Visibility.Collapsed;
            if (BtnDjRecMix != null)
            {
                BtnDjRecMix.Content = "● REC MIX";
                BtnDjRecMix.BorderBrush = (Brush)FindResource("Magenta");
            }
        }
    }

    // =========================================================================
    // DIRECT ONE-CLICK LIVE DJ MIX WAV RECORDER & SAMPLE STUDIO LAUNCHER
    // =========================================================================

    public string GetRecordingOutputFolder()
    {
        if (!string.IsNullOrWhiteSpace(_appSettings.RecordingOutputFolder))
        {
            try
            {
                Directory.CreateDirectory(_appSettings.RecordingOutputFolder);
                return _appSettings.RecordingOutputFolder;
            }
            catch
            {
            }
        }

        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "SpectraRecordings");
        try { Directory.CreateDirectory(fallback); } catch { }
        return fallback;
    }

    private void ToggleLiveMixRecording()
    {
        if (!_studio.Recorder.IsRecording)
        {
            string? epId = _activePlaybackEndpoint?.EndpointId
                ?? _studio.CoreAudio.TryGetDefaultEndpointId(AudioEndpointFlow.Render, 1);
            if (string.IsNullOrWhiteSpace(epId))
            {
                SetStatus("Cannot start Mix Recording: no active Windows playback output found.");
                return;
            }

            string folder = GetRecordingOutputFolder();
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            string outPath = Path.Combine(folder, $"Spectra_DJ_Mix_{stamp}.wav");

            RecordingBitFormat fmt = _appSettings.MixRecordingBitDepth switch
            {
                16 => RecordingBitFormat.Pcm16,
                32 => RecordingBitFormat.Float32,
                _ => RecordingBitFormat.Pcm24
            };

            string sourceLabel = _activePlaybackEndpoint?.FriendlyName ?? "DJ Master Output";
            if (_studio.Recorder.StartRecording(epId, isLoopback: true, sourceName: sourceLabel, outputFilePath: outPath, bitFormat: fmt, out string err))
            {
                SetStatus($"● Recording Live DJ Mix ({(int)fmt}-bit lossless WAV) → {Path.GetFileName(outPath)}");
            }
            else
            {
                SetStatus($"Could not start DJ Mix Recording: {err}");
            }
        }
        else
        {
            var clip = _studio.Recorder.StopRecording(keepMonitoring: false);
            if (BtnDjRecMix != null)
            {
                BtnDjRecMix.Content = "● REC MIX";
                BtnDjRecMix.BorderBrush = (Brush)FindResource("Magenta");
            }
            TxtRecLiveBadge.Visibility = Visibility.Collapsed;

            if (clip != null)
            {
                SetStatus($"✓ Saved Live DJ Mix: {clip.FileName} ({clip.DurationLabel} • {clip.SizeLabel}) in {GetRecordingOutputFolder()}");
                if (string.Equals(_djCurrentFolderPath, GetRecordingOutputFolder(), StringComparison.OrdinalIgnoreCase))
                {
                    LoadDjFolderTracks(_djCurrentFolderPath);
                }
            }
            else
            {
                SetStatus("Stopped DJ Mix Recording.");
            }
        }
    }

    private void BtnOpenSampleEditor_Click(object sender, RoutedEventArgs e)
    {
        string? initialFile = null;
        if (GridDjTracks?.SelectedItem is DjLibraryTrackItem selectedItem && File.Exists(selectedItem.FilePath))
        {
            initialFile = selectedItem.FilePath;
        }
        else if (_studio.DjMixer.DeckA.Track != null && File.Exists(_studio.DjMixer.DeckA.Track.FilePath))
        {
            initialFile = _studio.DjMixer.DeckA.Track.FilePath;
        }

        var editorWin = new AudioSampleEditorWindow(
            initialFile,
            GetRecordingOutputFolder(),
            _activePlaybackEndpoint?.EndpointId)
        {
            Owner = this
        };
        editorWin.ClipSaved += (clip, _) =>
        {
            SetStatus($"✓ Saved edited sample/loop: {clip.FileName} ({clip.DurationLabel})");
            if (string.Equals(_djCurrentFolderPath, Path.GetDirectoryName(clip.FilePath), StringComparison.OrdinalIgnoreCase))
            {
                LoadDjFolderTracks(_djCurrentFolderPath);
            }
        };
        ApplyTooltipStateAcrossOpenWindows(_appSettings.TooltipsEnabled);
        editorWin.Show();
    }

    private void BtnOpenRecordingsFolder_Click(object sender, RoutedEventArgs e)
    {
        string dir = GetRecordingOutputFolder();
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open folder: {ex.Message}");
        }
    }

    private async void BtnTestEqTone_Click(object sender, RoutedEventArgs e)
    {
        SetStatus("Playing harmonic test chord on active output...");
        await _studio.TestTones.PlayChannelTestToneAsync(SpeakerTestChannel.AllStereoSweep);
    }

    // =========================================================================
    // SETTINGS CONTEXT MENU & ABOUT / UPDATES
    // =========================================================================

    private void BtnSettingsMenu_Click(object sender, RoutedEventArgs e)
    {
        if (BtnSettingsMenu.ContextMenu != null)
        {
            ApplyAppSettingsToHeaderUi();
            BtnSettingsMenu.ContextMenu.PlacementTarget = BtnSettingsMenu;
            BtnSettingsMenu.ContextMenu.IsOpen = true;
        }
    }

    private void MnuShowTooltips_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents)
            return;

        bool enabled = MnuShowTooltips.IsChecked;
        _appSettings.TooltipsEnabled = enabled;
        _studio.Presets.SaveAppSettings(_appSettings);
        ApplyTooltipStateAcrossOpenWindows(enabled);
        SetStatus(enabled
            ? "Helpful tooltips enabled."
            : "All tooltips hidden across DJ decks, mixer knobs & popups for distraction-free mixing.");
    }

    private void MnuShowIdleHints_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents)
            return;

        _appSettings.ShowIdleHints = MnuShowIdleHints.IsChecked;
        _studio.Presets.SaveAppSettings(_appSettings);
        if (!_appSettings.ShowIdleHints && TxtVisIdleHint != null)
            TxtVisIdleHint.Visibility = Visibility.Collapsed;
        SetStatus(_appSettings.ShowIdleHints ? "Startup & visualizer hints enabled." : "Startup & visualizer hints hidden.");
    }

    private void MnuRecBitDepth_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents || sender is not MenuItem mi || mi.Tag is not string s || !int.TryParse(s, out int bits))
            return;

        _appSettings.MixRecordingBitDepth = bits;
        _studio.Presets.SaveAppSettings(_appSettings);
        ApplyAppSettingsToHeaderUi();
        SetStatus($"Mix Recording WAV format set to {(bits == 32 ? "32-bit IEEE Float" : $"{bits}-bit PCM")}.");
    }

    private void MnuChooseRecFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Choose folder where recorded Live DJ Mixes and Sample Loops are saved",
            SelectedPath = GetRecordingOutputFolder(),
            UseDescriptionForTitle = true
        };

        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && Directory.Exists(dlg.SelectedPath))
        {
            _appSettings.RecordingOutputFolder = dlg.SelectedPath;
            _studio.Presets.SaveAppSettings(_appSettings);
            InitializeDjFolderTree();
            SetStatus($"Mix Recordings folder set to: {dlg.SelectedPath}");
        }
    }

    private void MnuResetDjMasterGain_Click(object sender, RoutedEventArgs e)
    {
        _studio.DjMixer.MasterGainDb = 0.0;
        _appSettings.DjMasterGainDb = 0.0;
        _studio.Presets.SaveAppSettings(_appSettings);
        UpdateAllDjKnobsVisual();
        SetStatus("Reset 2-Deck Master Output Gain (MSTR) to 0.0 dB Unity.");
    }

    private async void MnuCheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        Version cur = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        SetStatus("Checking GitHub Releases for Spectra Disc Jockey Pro updates...");
        var res = await _studio.Updates.CheckForUpdatesAsync(cur);
        if (!res.Success)
        {
            SetStatus($"Update check: {res.ErrorMessage}");
            MessageBox.Show(this, res.ErrorMessage, "Check for Updates", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (res.UpdateAvailable)
        {
            SetStatus($"Update available: {res.LatestVersion}");
            if (MessageBox.Show(this,
                    $"A newer version ({res.LatestVersion}) is available!\n\n{res.ReleaseTitle}\n\nOpen the GitHub release page now?",
                    "Update Available", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo(res.ReleaseUrl) { UseShellExecute = true }); } catch { }
            }
        }
        else
        {
            SetStatus($"You are running the latest version ({res.CurrentVersion}).");
            MessageBox.Show(this, $"You are running the latest version of Spectra Disc Jockey Pro ({res.CurrentVersion}).",
                "Up to Date", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void MnuAbout_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            this,
            "Spectra Disc Jockey Pro v1.0.0\n" +
            "Dedicated Dual-Deck Bit-Pure 192 kHz DJ Mixing Studio for Windows 10/11\n\n" +
            "• Pure Native 'Load As-Is' Playback (44.1 / 48 / 88.2 / 96 / 192 kHz)\n" +
            "• Works on ALL Windows Sound Cards, USB DACs, DJ Controllers & Headphones\n" +
            "• 24 dB/oct Linkwitz-Riley 3-Band Isolator EQ & 4-Band Mid/Side Stems\n" +
            "• 16x Sample-Accurate Waveform Zoom, 2-Point BPM Calibrator & Beat-Sync Loops\n" +
            "• One-Click Lossless WAV Mix Recorder, Sample & Loop Studio + 60 FPS Visualizer\n\n" +
            "100% Local • Zero Telemetry • MIT Open-Source License",
            "About Spectra Disc Jockey Pro",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    // =========================================================================
    // SHARED UI HELPERS
    // =========================================================================

    public void SetStatus(string message)
    {
        if (TxtStatusBar != null)
        {
            TxtStatusBar.Text = message;
        }
    }
}
