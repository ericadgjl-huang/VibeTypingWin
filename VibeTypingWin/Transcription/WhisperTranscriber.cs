using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Whisper.net;
using VibeTypingWin.Settings;

namespace VibeTypingWin.Transcription;

/// <summary>
/// Manages Whisper model loading and transcription using Whisper.net (whisper.cpp C# bindings).
/// Uses the Breeze-ASR-25 GGML model optimized for Taiwanese Mandarin.
/// </summary>
public class WhisperTranscriber : IDisposable
{
    private static readonly Lazy<WhisperTranscriber> _instance = new(() => new WhisperTranscriber());
    public static WhisperTranscriber Instance => _instance.Value;

    private WhisperFactory? _factory;
    private bool _isModelReady;

    /// <summary>HuggingFace download URL for the GGML model.</summary>
    private const string ModelRepoBase =
        "https://huggingface.co/alan314159/Breeze-ASR-25-whispercpp/resolve/main/";

    public bool IsModelReady => _isModelReady;

    /// <summary>
    /// Check if the model file exists locally.
    /// </summary>
    public bool IsModelDownloaded()
    {
        var settings = AppSettings.Instance;
        return File.Exists(settings.ModelFilePath);
    }

    /// <summary>
    /// Download the GGML model from HuggingFace with progress reporting.
    /// </summary>
    public async Task DownloadModelAsync(
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var settings = AppSettings.Instance;
        var modelDir = settings.ModelDirectory;
        var modelPath = settings.ModelFilePath;
        var modelFileName = settings.ModelFileName;

        Directory.CreateDirectory(modelDir);

        var url = ModelRepoBase + modelFileName;
        Debug.WriteLine($"VibeTyping: Downloading model from {url}...");

        using var httpClient = new HttpClient();
        using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? -1;
        var tempPath = modelPath + ".tmp";

        await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

        var buffer = new byte[81920];
        long totalRead = 0;
        int bytesRead;

        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            totalRead += bytesRead;

            if (totalBytes > 0)
            {
                var fraction = (double)totalRead / totalBytes;
                progress?.Report(fraction);
            }
        }

        fileStream.Close();

        // Rename temp file to final path
        if (File.Exists(modelPath))
            File.Delete(modelPath);
        File.Move(tempPath, modelPath);

        Debug.WriteLine($"VibeTyping: Model downloaded to {modelPath} ({totalRead} bytes)");
    }

    /// <summary>
    /// Load the Whisper model from the local path.
    /// </summary>
    public void LoadModel()
    {
        if (_isModelReady) return;

        var settings = AppSettings.Instance;
        var modelPath = settings.ModelFilePath;

        if (!File.Exists(modelPath))
            throw new FileNotFoundException($"Model not found: {modelPath}");

        Debug.WriteLine($"VibeTyping: Loading Whisper model from {modelPath}...");

        _factory = WhisperFactory.FromPath(modelPath);
        _isModelReady = true;

        Debug.WriteLine("VibeTyping: Whisper model loaded successfully");
    }

    /// <summary>
    /// Full setup: download if needed (with progress), then load.
    /// </summary>
    public async Task SetupModelAsync(
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsModelDownloaded())
        {
            await DownloadModelAsync(progress, cancellationToken);
        }
        else
        {
            progress?.Report(1.0);
        }

        LoadModel();
    }

    /// <summary>
    /// Transcribe audio samples (16kHz mono Float32) to text.
    /// </summary>
    public async Task<string> TranscribeAsync(float[] audioSamples)
    {
        if (_factory == null)
        {
            try
            {
                LoadModel();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"VibeTyping: Failed to load model: {ex.Message}");
                return "";
            }
        }

        if (_factory == null)
        {
            Debug.WriteLine("VibeTyping: WhisperFactory not available");
            return "";
        }

        try
        {
            using var processor = _factory.CreateBuilder()
                .WithLanguage("zh")
                .Build();

            var result = new System.Text.StringBuilder();

            await foreach (var segment in processor.ProcessAsync(audioSamples))
            {
                result.Append(segment.Text);
            }

            return result.ToString().Trim();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"VibeTyping: Transcription error: {ex.Message}");
            return "";
        }
    }

    public void Dispose()
    {
        _factory?.Dispose();
    }
}
