using System;
using NAudio.Wave;
using Serilog;

namespace MusicOverlay.Services;

public class AudioAnalyzerService : IDisposable
{
    private WasapiLoopbackCapture? _capture;
    private bool _isRunning;

    public event Action<double>? BassLevelChanged;

    public void Start()
    {
        if (_isRunning) return;

        try
        {
            _capture = new WasapiLoopbackCapture();
            _capture.DataAvailable += OnDataAvailable;
            _capture.RecordingStopped += OnRecordingStopped;
            _capture.StartRecording();
            _isRunning = true;
            Log.Information("Audio analyzer started");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to start audio analyzer");
        }
    }

    public void Stop()
    {
        if (!_isRunning) return;

        try
        {
            _capture?.StopRecording();
            _isRunning = false;
            Log.Information("Audio analyzer stopped");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to stop audio analyzer");
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded == 0) return;

        var bassLevel = CalculateBassLevel(e.Buffer, e.BytesRecorded);
        BassLevelChanged?.Invoke(bassLevel);
    }

    private double CalculateBassLevel(byte[] buffer, int bytesRecorded)
    {
        var sampleCount = bytesRecorded / 4;
        if (sampleCount == 0) return 0;

        var samples = new float[sampleCount];
        Buffer.BlockCopy(buffer, 0, samples, 0, bytesRecorded);

        double sum = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            sum += Math.Abs(samples[i]);
        }

        var level = sum / sampleCount;
        return Math.Min(level * 10, 1.0);
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        _isRunning = false;
        if (e.Exception != null)
        {
            Log.Warning(e.Exception, "Audio recording stopped with error");
        }
    }

    public void Dispose()
    {
        Stop();
        _capture?.Dispose();
    }
}
