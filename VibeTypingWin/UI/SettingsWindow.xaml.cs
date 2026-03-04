using System;
using System.Windows;
using System.Windows.Input;
using VibeTypingWin.Input;
using VibeTypingWin.Settings;

namespace VibeTypingWin.UI;

/// <summary>
/// Settings window with two tabs: ASR settings and LLM correction settings.
/// </summary>
public partial class SettingsWindow : Window
{
    private bool _isCapturingHotkey;
    private readonly AppSettings _settings;

    /// <summary>Fired when hotkey is changed so App can re-register it.</summary>
    public event Action<uint, uint>? HotkeyChanged;

    public SettingsWindow()
    {
        InitializeComponent();
        _settings = AppSettings.Instance;
        LoadSettings();
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnWindowClosing;
    }

    private void LoadSettings()
    {
        SilenceSlider.Value = _settings.SilenceDuration;
        SilenceValueText.Text = $"{_settings.SilenceDuration:F1} 秒";
        ModelFolderBox.Text = _settings.CustomModelFolder;
        ModelFileCombo.Text = _settings.ModelFileName;
        EnableLLMCheck.IsChecked = _settings.IsLLMCorrectionEnabled;
        EndpointBox.Text = _settings.LLMEndpoint;
        ApiKeyBox.Password = _settings.LLMApiKey;
        ModelNameBox.Text = _settings.LLMModel;
        HotkeyDisplay.Text = HotkeyManager.GetDisplayString(
            (uint)_settings.TriggerModifiers, (uint)_settings.TriggerVirtualKey);
        UpdateLLMPanelState();
    }

    private void SaveSettings()
    {
        _settings.SilenceDuration = SilenceSlider.Value;
        _settings.CustomModelFolder = ModelFolderBox.Text;
        _settings.ModelFileName = ModelFileCombo.Text;
        _settings.IsLLMCorrectionEnabled = EnableLLMCheck.IsChecked ?? true;
        _settings.LLMEndpoint = EndpointBox.Text;
        _settings.LLMApiKey = ApiKeyBox.Password;
        _settings.LLMModel = ModelNameBox.Text;
        _settings.Save();
    }

    private void SilenceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (SilenceValueText != null)
            SilenceValueText.Text = $"{e.NewValue:F1} 秒";
    }

    private void EnableLLMCheck_Changed(object sender, RoutedEventArgs e)
    {
        UpdateLLMPanelState();
    }

    private void UpdateLLMPanelState()
    {
        if (LLMSettingsPanel != null)
        {
            LLMSettingsPanel.IsEnabled = EnableLLMCheck.IsChecked ?? false;
            LLMSettingsPanel.Opacity = (EnableLLMCheck.IsChecked ?? false) ? 1.0 : 0.5;
        }
    }

    private void HotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isCapturingHotkey)
        {
            _isCapturingHotkey = false;
            HotkeyButton.Content = "變更快捷鍵";
            return;
        }

        _isCapturingHotkey = true;
        HotkeyButton.Content = "按下快捷鍵...";
        HotkeyDisplay.Text = "等待輸入...";
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_isCapturingHotkey) return;

        // Escape cancels
        if (e.Key == Key.Escape)
        {
            _isCapturingHotkey = false;
            HotkeyButton.Content = "變更快捷鍵";
            HotkeyDisplay.Text = HotkeyManager.GetDisplayString(
                (uint)_settings.TriggerModifiers, (uint)_settings.TriggerVirtualKey);
            e.Handled = true;
            return;
        }

        // Require at least one modifier
        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            return;
        }

        // Convert to Win32 modifiers
        uint win32Modifiers = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) win32Modifiers |= HotkeyManager.MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Alt)) win32Modifiers |= HotkeyManager.MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Shift)) win32Modifiers |= HotkeyManager.MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Windows)) win32Modifiers |= HotkeyManager.MOD_WIN;

        // Get the actual key (not modifier keys themselves)
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.LeftCtrl || key == Key.RightCtrl ||
            key == Key.LeftAlt || key == Key.RightAlt ||
            key == Key.LeftShift || key == Key.RightShift ||
            key == Key.LWin || key == Key.RWin)
        {
            e.Handled = true;
            return;
        }

        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);

        _settings.TriggerModifiers = (int)win32Modifiers;
        _settings.TriggerVirtualKey = (int)vk;
        _settings.Save();

        HotkeyDisplay.Text = HotkeyManager.GetDisplayString(win32Modifiers, vk);
        _isCapturingHotkey = false;
        HotkeyButton.Content = "變更快捷鍵";

        HotkeyChanged?.Invoke(win32Modifiers, vk);
        e.Handled = true;
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveSettings();
    }
}
