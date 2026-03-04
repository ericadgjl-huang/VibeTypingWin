using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace VibeTypingWin.Input;

/// <summary>
/// Injects text into the currently focused application using clipboard + simulated Ctrl+V.
/// Saves and restores the original clipboard content.
/// </summary>
public static class TextInjector
{
    // Win32 SendInput API
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_V = 0x56;

    /// <summary>
    /// Inject text into the focused application.
    /// </summary>
    public static void InjectText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        try
        {
            // Must run on STA thread for clipboard operations
            var thread = new Thread(() =>
            {
                try
                {
                    // Save original clipboard
                    var originalData = System.Windows.Clipboard.GetDataObject();
                    string? originalText = null;
                    if (originalData?.GetDataPresent(System.Windows.DataFormats.Text) == true)
                    {
                        originalText = originalData.GetData(System.Windows.DataFormats.Text) as string;
                    }

                    // Set new text to clipboard
                    System.Windows.Clipboard.SetText(text);
                    Thread.Sleep(50); // Small delay for clipboard to update

                    // Simulate Ctrl+V
                    SimulateCtrlV();
                    Thread.Sleep(100); // Wait for paste to complete

                    // Restore original clipboard (optional)
                    if (originalText != null)
                    {
                        Thread.Sleep(200);
                        System.Windows.Clipboard.SetText(originalText);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"VibeTyping: Text injection error: {ex.Message}");
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join(3000); // Wait at most 3 seconds
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VibeTyping: Text injection failed: {ex.Message}");
        }
    }

    private static void SimulateCtrlV()
    {
        var inputs = new INPUT[]
        {
            // Ctrl down
            new()
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wVk = VK_CONTROL, dwFlags = 0 }
                }
            },
            // V down
            new()
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wVk = VK_V, dwFlags = 0 }
                }
            },
            // V up
            new()
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wVk = VK_V, dwFlags = KEYEVENTF_KEYUP }
                }
            },
            // Ctrl up
            new()
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT { wVk = VK_CONTROL, dwFlags = KEYEVENTF_KEYUP }
                }
            }
        };

        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }
}
