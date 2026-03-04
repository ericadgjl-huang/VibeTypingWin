using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using VibeTypingWin.Audio;
using VibeTypingWin.Input;
using VibeTypingWin.LLM;
using VibeTypingWin.Settings;
using VibeTypingWin.Transcription;
using VibeTypingWin.UI;
using Application = System.Windows.Application;

namespace VibeTypingWin;

/// <summary>
/// Application entry point. Manages system tray, global hotkey, and recording workflow.
/// </summary>
public partial class App : Application
{
    private NotifyIcon? _notifyIcon;
    private HotkeyManager? _hotkeyManager;
    private AudioRecorder? _audioRecorder;
    private StatusOverlay? _statusOverlay;
    private SettingsWindow? _settingsWindow;
    private Window? _hiddenWindow; // Required for hotkey registration

    private bool _isRecording;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Create a hidden window for hotkey message processing
        _hiddenWindow = new Window
        {
            Width = 0, Height = 0,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Visibility = Visibility.Hidden
        };
        _hiddenWindow.Show();
        _hiddenWindow.Hide();

        SetupSystemTray();
        SetupHotkey();

        // Auto-download and load model on launch
        _ = SetupModelOnLaunchAsync();
    }

    // ─── System Tray ───

    private void SetupSystemTray()
    {
        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("VibeTyping 設定...", null, (_, _) => OpenSettings());
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add("結束", null, (_, _) => ExitApplication());

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application, // Default icon; replace with custom .ico
            Text = "VibeTyping — 語音輸入",
            Visible = true,
            ContextMenuStrip = contextMenu
        };

        _notifyIcon.DoubleClick += (_, _) => OpenSettings();
    }

    // ─── Hotkey ───

    private void SetupHotkey()
    {
        var settings = AppSettings.Instance;
        _hotkeyManager = new HotkeyManager();
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;
        _hotkeyManager.Register(
            _hiddenWindow!,
            (uint)settings.TriggerModifiers,
            (uint)settings.TriggerVirtualKey);
    }

    private void OnHotkeyPressed()
    {
        Dispatcher.Invoke(() => ToggleRecording());
    }

    // ─── Recording Toggle ───

    private void ToggleRecording()
    {
        if (_isRecording)
            StopRecordingAndTranscribe();
        else
            StartRecording();
    }

    private void StartRecording()
    {
        _isRecording = true;
        _audioRecorder = new AudioRecorder();
        ShowStatusOverlay(RecordingState.Recording);
        Debug.WriteLine("VibeTyping: Recording started");

        _audioRecorder.StartRecording(() =>
        {
            Dispatcher.Invoke(() =>
            {
                if (_isRecording)
                {
                    Debug.WriteLine("VibeTyping: Silence detected, auto-stopping");
                    StopRecordingAndTranscribe();
                }
            });
        });
    }

    private async void StopRecordingAndTranscribe()
    {
        if (!_isRecording || _audioRecorder == null) return;

        _isRecording = false;
        var audioSamples = _audioRecorder.StopRecording();
        _audioRecorder.Dispose();
        _audioRecorder = null;

        Debug.WriteLine($"VibeTyping: Recording stopped, {audioSamples.Length} samples collected");

        if (audioSamples.Length == 0)
        {
            Debug.WriteLine("VibeTyping: No audio samples collected");
            HideStatusOverlay();
            return;
        }

        // Step 1: Transcribe with Whisper
        ShowStatusOverlay(RecordingState.Transcribing);

        var rawText = await WhisperTranscriber.Instance.TranscribeAsync(audioSamples);
        Debug.WriteLine($"VibeTyping: Raw transcription: {rawText}");

        if (string.IsNullOrEmpty(rawText))
        {
            HideStatusOverlay();
            return;
        }

        // Step 2: LLM correction (if enabled)
        string finalText;
        var settings = AppSettings.Instance;
        if (settings.IsLLMCorrectionEnabled && !string.IsNullOrEmpty(settings.LLMApiKey))
        {
            ShowStatusOverlay(RecordingState.Correcting);
            finalText = await LLMClient.Instance.CorrectTranscriptionAsync(rawText);
            Debug.WriteLine($"VibeTyping: Corrected text: {finalText}");
        }
        else
        {
            finalText = rawText;
        }

        // Step 3: Inject text into active application
        HideStatusOverlay();
        TextInjector.InjectText(finalText);
        Debug.WriteLine($"VibeTyping: Text injected: {finalText}");
    }

    // ─── Status Overlay ───

    private void ShowStatusOverlay(RecordingState state)
    {
        if (_statusOverlay == null)
        {
            _statusOverlay = new StatusOverlay();
        }
        _statusOverlay.Show(state);
    }

    private void HideStatusOverlay()
    {
        _statusOverlay?.Dismiss();
    }

    // ─── Model Setup ───

    private async Task SetupModelOnLaunchAsync()
    {
        var transcriber = WhisperTranscriber.Instance;
        bool needsDownload = !transcriber.IsModelDownloaded();

        DownloadWindow? downloadWindow = null;

        if (needsDownload)
        {
            downloadWindow = new DownloadWindow();
            downloadWindow.Show();
        }

        try
        {
            var progress = new Progress<double>(fraction =>
            {
                Dispatcher.Invoke(() => downloadWindow?.UpdateProgress(fraction));
            });

            await transcriber.SetupModelAsync(progress);

            if (needsDownload && downloadWindow != null)
            {
                downloadWindow.ShowLoadingModel();
                await Task.Delay(800);
            }

            Dispatcher.Invoke(() =>
            {
                downloadWindow?.Dismiss();
                Debug.WriteLine("VibeTyping: Model setup complete, ready for use");

                if (_notifyIcon != null)
                    _notifyIcon.Text = "VibeTyping — 就緒";
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VibeTyping: Model setup failed: {ex.Message}");
            Dispatcher.Invoke(() =>
            {
                if (downloadWindow != null)
                {
                    downloadWindow.ShowError($"模型下載失敗：{ex.Message}");
                    // Keep visible for 3 seconds
                    _ = Task.Delay(3000).ContinueWith(_ =>
                        Dispatcher.Invoke(() => downloadWindow.Dismiss()));
                }
            });
        }
    }

    // ─── Settings ───

    private void OpenSettings()
    {
        if (_settingsWindow != null && _settingsWindow.IsVisible)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow();
        _settingsWindow.HotkeyChanged += (modifiers, vk) =>
        {
            _hotkeyManager?.UpdateHotkey(modifiers, vk);
        };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    // ─── Exit ───

    private void ExitApplication()
    {
        if (_isRecording && _audioRecorder != null)
        {
            _audioRecorder.StopRecording();
            _audioRecorder.Dispose();
        }

        _hotkeyManager?.Dispose();

        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }

        WhisperTranscriber.Instance.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkeyManager?.Dispose();
        _notifyIcon?.Dispose();
        base.OnExit(e);
    }
}
