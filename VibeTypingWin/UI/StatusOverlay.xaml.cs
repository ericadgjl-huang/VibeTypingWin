using System.Runtime.InteropServices;
using System.Windows;

namespace VibeTypingWin.UI;

public enum RecordingState
{
    Recording,
    Transcribing,
    Correcting
}

/// <summary>
/// A floating overlay that shows the current recording/processing state near the cursor.
/// </summary>
public partial class StatusOverlay : Window
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    public StatusOverlay()
    {
        InitializeComponent();
    }

    public void Show(RecordingState state)
    {
        switch (state)
        {
            case RecordingState.Recording:
                StatusIcon.Text = "🎤";
                StatusText.Text = "錄音中...";
                SpinIndicator.Visibility = Visibility.Collapsed;
                break;
            case RecordingState.Transcribing:
                StatusIcon.Text = "📝";
                StatusText.Text = "辨識中...";
                SpinIndicator.Visibility = Visibility.Visible;
                break;
            case RecordingState.Correcting:
                StatusIcon.Text = "✨";
                StatusText.Text = "校正中...";
                SpinIndicator.Visibility = Visibility.Visible;
                break;
        }

        PositionNearCursor();
        Show();
    }

    public void Dismiss()
    {
        SpinIndicator.Visibility = Visibility.Collapsed;
        Hide();
    }

    private void PositionNearCursor()
    {
        if (GetCursorPos(out var point))
        {
            // Convert physical pixels to WPF device-independent units
            var source = PresentationSource.FromVisual(this);
            double dpiScaleX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
            double dpiScaleY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

            Left = point.X * dpiScaleX + 15;
            Top = point.Y * dpiScaleY - 50;
        }
    }
}
