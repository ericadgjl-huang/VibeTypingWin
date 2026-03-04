using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace VibeTypingWin.Input;

/// <summary>
/// Manages global hotkey registration using Win32 RegisterHotKey API.
/// </summary>
public class HotkeyManager : IDisposable
{
    // Win32 API
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ID = 9001;

    // Modifier constants
    public const uint MOD_ALT = 0x0001;
    public const uint MOD_CONTROL = 0x0002;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_WIN = 0x0008;
    public const uint MOD_NOREPEAT = 0x4000;

    private IntPtr _windowHandle;
    private HwndSource? _source;
    private bool _isRegistered;

    /// <summary>Fired when the global hotkey is pressed.</summary>
    public event Action? HotkeyPressed;

    /// <summary>
    /// Register the global hotkey. Must be called after the WPF window has a handle.
    /// </summary>
    public void Register(Window window, uint modifiers, uint virtualKey)
    {
        var helper = new WindowInteropHelper(window);
        _windowHandle = helper.EnsureHandle();
        _source = HwndSource.FromHwnd(_windowHandle);
        _source?.AddHook(WndProc);

        if (RegisterHotKey(_windowHandle, HOTKEY_ID, modifiers | MOD_NOREPEAT, virtualKey))
        {
            _isRegistered = true;
            Debug.WriteLine($"VibeTyping: Hotkey registered (mod=0x{modifiers:X}, vk=0x{virtualKey:X})");
        }
        else
        {
            Debug.WriteLine("VibeTyping: Failed to register hotkey (may already be in use)");
        }
    }

    /// <summary>
    /// Unregister and re-register with new key combination.
    /// </summary>
    public void UpdateHotkey(uint modifiers, uint virtualKey)
    {
        if (_isRegistered)
        {
            UnregisterHotKey(_windowHandle, HOTKEY_ID);
            _isRegistered = false;
        }

        if (RegisterHotKey(_windowHandle, HOTKEY_ID, modifiers | MOD_NOREPEAT, virtualKey))
        {
            _isRegistered = true;
            Debug.WriteLine($"VibeTyping: Hotkey updated (mod=0x{modifiers:X}, vk=0x{virtualKey:X})");
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            HotkeyPressed?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_isRegistered)
        {
            UnregisterHotKey(_windowHandle, HOTKEY_ID);
            _isRegistered = false;
        }
        _source?.RemoveHook(WndProc);
    }

    /// <summary>
    /// Get human-readable display string for a hotkey combination.
    /// </summary>
    public static string GetDisplayString(uint modifiers, uint virtualKey)
    {
        var parts = new System.Collections.Generic.List<string>();
        if ((modifiers & MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((modifiers & MOD_ALT) != 0) parts.Add("Alt");
        if ((modifiers & MOD_SHIFT) != 0) parts.Add("Shift");
        if ((modifiers & MOD_WIN) != 0) parts.Add("Win");
        parts.Add(GetKeyName(virtualKey));
        return string.Join("+", parts);
    }

    private static string GetKeyName(uint vk)
    {
        return vk switch
        {
            0xBF => "/",
            >= 0x30 and <= 0x39 => ((char)vk).ToString(), // 0-9
            >= 0x41 and <= 0x5A => ((char)vk).ToString(), // A-Z
            >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",       // F1-F24
            0x0D => "Enter",
            0x20 => "Space",
            0x09 => "Tab",
            0x1B => "Esc",
            0x08 => "Backspace",
            0xBE => ".",
            0xBC => ",",
            0xBA => ";",
            0xDE => "'",
            0xDB => "[",
            0xDD => "]",
            0xDC => "\\",
            0xBD => "-",
            0xBB => "=",
            0xC0 => "`",
            _ => $"Key(0x{vk:X2})"
        };
    }
}
