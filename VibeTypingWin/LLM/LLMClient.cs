using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using VibeTypingWin.Settings;

namespace VibeTypingWin.LLM;

/// <summary>
/// OpenAI-compatible API client for post-transcription text correction.
/// </summary>
public class LLMClient
{
    private static readonly Lazy<LLMClient> _instance = new(() => new LLMClient());
    public static LLMClient Instance => _instance.Value;

    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// Send the raw transcription to an LLM for correction.
    /// Falls back to the original text on any error.
    /// </summary>
    public async Task<string> CorrectTranscriptionAsync(string rawText)
    {
        var settings = AppSettings.Instance;
        var baseUrl = settings.LLMEndpoint.TrimEnd('/');
        var url = $"{baseUrl}/v1/chat/completions";

        try
        {
            var prompt = CorrectionPrompt.Build(rawText);

            var requestBody = new
            {
                model = settings.LLMModel,
                messages = new[]
                {
                    new { role = "system", content = prompt.System },
                    new { role = "user", content = prompt.User }
                },
                temperature = 0.3,
                max_tokens = Math.Max(rawText.Length * 3, 200)
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", settings.LLMApiKey);

            var response = await _httpClient.PostAsync(url, content);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                System.Diagnostics.Debug.WriteLine(
                    $"VibeTyping: LLM API returned {(int)response.StatusCode}: {errorBody}");
                return rawText;
            }

            var responseJson = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(responseJson);

            if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("message", out var message) &&
                message.TryGetProperty("content", out var contentElement))
            {
                var corrected = contentElement.GetString()?.Trim();
                return string.IsNullOrEmpty(corrected) ? rawText : corrected;
            }

            System.Diagnostics.Debug.WriteLine("VibeTyping: Unexpected LLM response format");
            return rawText;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"VibeTyping: LLM request failed: {ex.Message}");
            return rawText;
        }
    }
}
