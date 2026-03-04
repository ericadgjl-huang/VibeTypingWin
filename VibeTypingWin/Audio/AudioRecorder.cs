using System;
using System.Collections.Generic;
using NAudio.Wave;

namespace VibeTypingWin.Audio;

/// <summary>
/// Records audio from the microphone using NAudio.
/// Captures audio and converts to 16kHz mono Float32 for Whisper.
/// </summary>
public class AudioRecorder : IDisposable
{
    private WaveInEvent? _waveIn;
    private readonly List<float> _audioSamples = new();
    private readonly SilenceDetector _silenceDetector = new();
    private Action? _silenceCallback;
    private bool _isRecording;

    /// <summary>Target sample rate expected by Whisper.</summary>
    private const int TargetSampleRate = 16000;

    /// <summary>
    /// Start recording from the default microphone.
    /// </summary>
    public void StartRecording(Action onSilenceDetected)
    {
        if (_isRecording) return;

        _audioSamples.Clear();
        _silenceDetector.Reset();
        _silenceCallback = onSilenceDetected;
        _isRecording = true;

        // Record at 16kHz mono 16-bit PCM and convert to float
        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(TargetSampleRate, 16, 1),
            BufferMilliseconds = 100
        };

        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.RecordingStopped += OnRecordingStopped;

        try
        {
            _waveIn.StartRecording();
            System.Diagnostics.Debug.WriteLine("VibeTyping: Audio recording started (16kHz mono)");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"VibeTyping: Failed to start recording: {ex.Message}");
            _isRecording = false;
        }
    }

    /// <summary>
    /// Stop recording and return all collected audio samples as Float32.
    /// </summary>
    public float[] StopRecording()
    {
        _isRecording = false;
        _silenceDetector.Reset();

        if (_waveIn != null)
        {
            _waveIn.StopRecording();
            _waveIn.DataAvailable -= OnDataAvailable;
            _waveIn.RecordingStopped -= OnRecordingStopped;
            _waveIn.Dispose();
            _waveIn = null;
        }

        var samples = _audioSamples.ToArray();
        _audioSamples.Clear();
        return samples;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        // Convert 16-bit PCM bytes to float samples
        int sampleCount = e.BytesRecorded / 2; // 16-bit = 2 bytes per sample
        var floatSamples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            short sample = BitConverter.ToInt16(e.Buffer, i * 2);
            floatSamples[i] = sample / 32768f;
        }

        _audioSamples.AddRange(floatSamples);

        // Check for silence
        if (_silenceDetector.DetectSilence(floatSamples))
        {
            _silenceCallback?.Invoke();
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null)
        {
            System.Diagnostics.Debug.WriteLine($"VibeTyping: Recording error: {e.Exception.Message}");
        }
    }

    public void Dispose()
    {
        _waveIn?.Dispose();
    }
}
