using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MusicOverlay.Models;

using Serilog;

namespace MusicOverlay.Services;

public class WindowTitleDetector
{
    private CancellationTokenSource? _cts;
    private TrackInfo? _lastTrack;
    private readonly List<Regex> _patterns = new()
    {
        new Regex(@"♫\s*(?<title>.+?)\s*[—–-]\s*(?<artist>.+)"),
        new Regex(@"(?<title>.+?)\s*[—–-]\s*(?<artist>.+?)\s*[♫♪]"),
        new Regex(@"Now Playing:\s*(?<title>.+?)\s*[—–-]\s*(?<artist>.+)"),
        new Regex(@"(?<artist>.+?)\s*[—–-]\s*(?<title>.+?)\s*\|\s*Яндекс\.Музыка"),
        new Regex(@"(?<title>.+?)\s*•\s*(?<artist>.+?)\s*[—–-].*"),
        new Regex(@"(?<artist>.+?)\s*[—–-]\s*(?<title>.+)"),
    };

    public event Action<TrackInfo>? TrackChanged;

    public void Start()
    {
        if (_cts != null) return;
        Log.Debug("WindowTitleDetector: Starting polling");
        _cts = new CancellationTokenSource();
        _ = PollAsync(_cts.Token);
    }

    public void Stop()
    {
        Log.Debug("WindowTitleDetector: Stopping polling");
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async Task PollAsync(CancellationToken token)
    {
        Log.Debug("WindowTitleDetector: Poll loop started");
        while (!token.IsCancellationRequested)
        {
            try
            {
                var track = GetCurrentTrack();
                if (track != null)
                {
                    if (_lastTrack == null ||
                        _lastTrack.Title != track.Title ||
                        _lastTrack.Artist != track.Artist)
                    {
                        Log.Debug("WindowTitleDetector: Track changed: \"{Title}\" by {Artist}", track.Title, track.Artist);
                        _lastTrack = track;
                        TrackChanged?.Invoke(track);
                    }
                }
                await Task.Delay(1500, token);
            }
            catch (TaskCanceledException) { break; }
            catch (Exception ex)
            {
                Log.Debug(ex, "WindowTitle poll error");
            }
        }
    }

    public TrackInfo? GetCurrentTrack()
    {
        var title = GetActiveWindowTitle();
        if (string.IsNullOrWhiteSpace(title)) return null;

        foreach (var pattern in _patterns)
        {
            var match = pattern.Match(title);
            if (match.Success)
            {
                var trackTitle = match.Groups["title"].Value.Trim();
                var artist = match.Groups["artist"].Value.Trim();
                if (!string.IsNullOrWhiteSpace(trackTitle) && !string.IsNullOrWhiteSpace(artist))
                {
                    return new TrackInfo
                    {
                        Title = trackTitle,
                        Artist = artist,
                        Source = "WindowTitle",
                        IsPlaying = true
                    };
                }
            }
        }

        Log.Debug("Unrecognized window title format: {Title}", title);
        return null;
    }

    private static string GetActiveWindowTitle()
    {
        var sb = new StringBuilder(512);
        var hwnd = GetForegroundWindow();
        if (hwnd != IntPtr.Zero)
        {
            GetWindowText(hwnd, sb, sb.Capacity);
        }
        return sb.ToString();
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int nMaxCount);
}
