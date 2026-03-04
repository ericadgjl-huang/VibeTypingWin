using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VibeTypingWin.Settings;

/// <summary>
/// Centralized settings persisted as JSON in %APPDATA%/VibeTyping/settings.json.
/// </summary>
public class AppSettings
{
    private static readonly Lazy<AppSettings> _instance = new(() => Load());
    public static AppSettings Instance => _instance.Value;

    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VibeTyping");

    private static readonly string SettingsPath =
        Path.Combine(SettingsDir, "settings.json");

    // ── LLM Settings ──

    public string LLMEndpoint { get; set; } = "https://api.openai.com";
    public string LLMApiKey { get; set; } = "";
    public string LLMModel { get; set; } = "gpt-4o-mini";
    public bool IsLLMCorrectionEnabled { get; set; } = true;

    // ── Audio Settings ──

    public double SilenceDuration { get; set; } = 1.5;

    // ── Model Settings ──

    /// <summary>
    /// Leave empty to use default: %APPDATA%/VibeTyping/Models/
    /// </summary>
    public string CustomModelFolder { get; set; } = "";

    /// <summary>
    /// GGML model filename to use (e.g. "ggml-model-q5_k.bin").
    /// </summary>
    public string ModelFileName { get; set; } = "ggml-model-q5_k.bin";

    // ── Hotkey Settings ──

    /// <summary>
    /// Virtual key code for the trigger key (default: VK_OEM_2 = '/' key = 0xBF).
    /// </summary>
    public int TriggerVirtualKey { get; set; } = 0xBF; // VK_OEM_2 = '/'

    /// <summary>
    /// Modifier flags for RegisterHotKey (MOD_CONTROL=0x0002).
    /// </summary>
    public int TriggerModifiers { get; set; } = 0x0002; // MOD_CONTROL

    // ── Paths ──

    [JsonIgnore]
    public string ModelDirectory =>
        string.IsNullOrWhiteSpace(CustomModelFolder)
            ? Path.Combine(SettingsDir, "Models")
            : CustomModelFolder;

    [JsonIgnore]
    public string ModelFilePath => Path.Combine(ModelDirectory, ModelFileName);

    // ── Persistence ──

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"VibeTyping: Failed to load settings: {ex.Message}");
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            var json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(SettingsPath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"VibeTyping: Failed to save settings: {ex.Message}");
        }
    }
}
