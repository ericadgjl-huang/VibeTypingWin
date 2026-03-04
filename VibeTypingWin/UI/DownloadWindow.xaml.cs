using System.Windows;
using System.Windows.Media;

namespace VibeTypingWin.UI;

/// <summary>
/// A window that shows model download progress with a progress bar and status text.
/// </summary>
public partial class DownloadWindow : Window
{
    public DownloadWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Update progress (0.0 ~ 1.0). Must be called on UI thread.
    /// </summary>
    public void UpdateProgress(double fraction)
    {
        DownloadProgress.Value = fraction;
        PercentLabel.Text = $"{(int)(fraction * 100)}%";

        if (fraction >= 1.0)
        {
            StatusLabel.Text = "下載完成，正在載入模型...";
        }
    }

    /// <summary>
    /// Show a loading state after download completes.
    /// </summary>
    public void ShowLoadingModel()
    {
        DownloadProgress.IsIndeterminate = true;
        StatusLabel.Text = "正在載入模型，請稍候...";
        PercentLabel.Text = "";
    }

    /// <summary>
    /// Show an error message.
    /// </summary>
    public void ShowError(string message)
    {
        DownloadProgress.Visibility = Visibility.Collapsed;
        PercentLabel.Visibility = Visibility.Collapsed;
        StatusLabel.Text = message;
        StatusLabel.Foreground = System.Windows.Media.Brushes.Red;
    }

    public void Dismiss()
    {
        Close();
    }
}
