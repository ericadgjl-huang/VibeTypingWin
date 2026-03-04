using System;
using VibeTypingWin.Settings;

namespace VibeTypingWin.Audio;

/// <summary>
/// Energy-based voice activity detector that detects when the user stops speaking.
/// Only triggers after speech has been detected first, to avoid false positives on ambient noise.
/// </summary>
public class SilenceDetector
{
    private readonly float _silenceThreshold = 0.01f;
    private readonly double _silenceDurationThreshold;
    private DateTime? _silenceStartTime;
    private bool _hasSpeechStarted;

    public SilenceDetector()
    {
        _silenceDurationThreshold = AppSettings.Instance.SilenceDuration;
    }

    /// <summary>
    /// Returns true when silence is detected after speech has occurred.
    /// </summary>
    public bool DetectSilence(float[] samples)
    {
        if (samples.Length == 0) return false;

        // Calculate RMS
        float sumSquares = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            sumSquares += samples[i] * samples[i];
        }
        float rms = MathF.Sqrt(sumSquares / samples.Length);

        if (rms > _silenceThreshold)
        {
            _hasSpeechStarted = true;
            _silenceStartTime = null;
            return false;
        }

        // Only trigger after speech has actually started
        if (!_hasSpeechStarted) return false;

        _silenceStartTime ??= DateTime.UtcNow;

        if (_silenceStartTime.HasValue &&
            (DateTime.UtcNow - _silenceStartTime.Value).TotalSeconds >= _silenceDurationThreshold)
        {
            return true;
        }

        return false;
    }

    public void Reset()
    {
        _silenceStartTime = null;
        _hasSpeechStarted = false;
    }
}
