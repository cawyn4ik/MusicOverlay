using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media;
using Windows.Media.Control;
using MusicOverlay.Models;
using Serilog;

namespace MusicOverlay.Services;

public class MediaService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _currentSession;
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _fallbackCts;
    private readonly WindowTitleDetector _windowTitleDetector;
    private readonly AlbumArtService _albumArtService;
    private bool _useWindowTitleFallback;

    private string _lastTitle = "";
    private string _lastArtist = "";
    private readonly SemaphoreSlim _emitSemaphore = new(1, 1);

    public event Action<TrackInfo>? TrackChanged;
    public event Action<TrackInfo>? ProgressUpdated;

    public MediaService(WindowTitleDetector windowTitleDetector, AlbumArtService albumArtService)
    {
        _windowTitleDetector = windowTitleDetector;
        _albumArtService = albumArtService;
        _windowTitleDetector.TrackChanged += OnWindowTitleTrackChanged;
    }

    public async Task InitializeAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            _cts = new CancellationTokenSource();

            _currentSession = _manager.GetCurrentSession();
            if (_currentSession != null)
            {
                Log.Information("SMTC session acquired on startup");
                SubscribeToSession(_currentSession);
                await EmitCurrentTrack();
            }
            else
            {
                Log.Information("No SMTC session on startup, will try fallback");
                TryFallback();
            }

            _ = PollProgressAsync(_cts.Token);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to initialize SMTC MediaService");
            TryFallback();
        }
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        if (_currentSession != null)
        {
            UnsubscribeFromSession(_currentSession);
        }

        _currentSession = sender.GetCurrentSession();

        if (_currentSession != null)
        {
            _fallbackCts?.Cancel();
            _useWindowTitleFallback = false;
            _windowTitleDetector.Stop();
            Log.Information("SMTC session changed — acquired new session");
            SubscribeToSession(_currentSession);
            _ = EmitCurrentTrack();
        }
        else
        {
            _ = DelayedFallbackAsync();
        }
    }

    private async Task DelayedFallbackAsync()
    {
        _fallbackCts?.Cancel();
        _fallbackCts = new CancellationTokenSource();
        try
        {
            await Task.Delay(2000, _fallbackCts.Token);
            if (!_fallbackCts.Token.IsCancellationRequested)
            {
                Log.Warning("SMTC session lost — switching to fallback after delay");
                TryFallback();
            }
        }
        catch (TaskCanceledException) { }
    }

    private void SubscribeToSession(GlobalSystemMediaTransportControlsSession session)
    {
        session.MediaPropertiesChanged += OnMediaPropertiesChanged;
        session.PlaybackInfoChanged += OnPlaybackInfoChanged;
    }

    private void UnsubscribeFromSession(GlobalSystemMediaTransportControlsSession session)
    {
        session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
        session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
    }

    private async void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        Log.Debug("SMTC media properties changed");
        await EmitCurrentTrack(sender);
    }

    private async void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        var info = sender.GetPlaybackInfo();
        if (info != null)
        {
            Log.Debug("SMTC playback status: {Status}", info.PlaybackStatus);
        }
        await EmitCurrentTrack(sender);
    }

    private async Task EmitCurrentTrack(GlobalSystemMediaTransportControlsSession? session = null)
    {
        session ??= _currentSession;
        if (session == null) return;

        await _emitSemaphore.WaitAsync();
        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            if (props == null) return;

            var playbackInfo = session.GetPlaybackInfo();
            var status = playbackInfo?.PlaybackStatus ?? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;

            var title = props.Title ?? "";
            var artist = props.Artist ?? "";

            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
                return;

            var normalizedTitle = title.Trim().ToLowerInvariant();
            var normalizedArtist = artist.Trim().ToLowerInvariant();

            if (normalizedTitle == _lastTitle && normalizedArtist == _lastArtist)
                return;

            _lastTitle = normalizedTitle;
            _lastArtist = normalizedArtist;

            var timeline = session.GetTimelineProperties();
            var position = timeline?.Position ?? TimeSpan.Zero;
            var duration = timeline?.EndTime ?? TimeSpan.Zero;

            var sw = Stopwatch.StartNew();
            BitmapImage? thumbnail = null;

            if (props.Thumbnail != null)
            {
                try
                {
                    var stream = await props.Thumbnail.OpenReadAsync();
                    var bitmap = new BitmapImage();
                    using var memStream = new MemoryStream();
                    using var inputStream = stream.AsStreamForRead();
                    await inputStream.CopyToAsync(memStream);
                    memStream.Position = 0;
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = memStream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    thumbnail = bitmap;
                    Log.Debug("EmitCurrentTrack: SMTC thumbnail loaded in {Elapsed}ms", sw.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "EmitCurrentTrack: SMTC thumbnail failed after {Elapsed}ms", sw.ElapsedMilliseconds);
                }
            }

            if (thumbnail == null)
            {
                Log.Debug("EmitCurrentTrack: No SMTC thumbnail, trying API");
                thumbnail = await _albumArtService.GetAlbumArtAsync(artist, title);
                if (thumbnail != null)
                    Log.Debug("EmitCurrentTrack: API result in {Elapsed}ms", sw.ElapsedMilliseconds);
                else
                    Log.Debug("EmitCurrentTrack: No art found after {Elapsed}ms", sw.ElapsedMilliseconds);
            }

            var track = new TrackInfo
            {
                Title = title,
                Artist = artist,
                IsPlaying = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                Source = "SMTC",
                Thumbnail = thumbnail ?? _albumArtService.GetPlaceholder(),
                Position = position,
                Duration = duration
            };

            Log.Information("Track changed via SMTC: \"{TrackTitle}\" by {TrackArtist}", track.Title, track.Artist);
            TrackChanged?.Invoke(track);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting SMTC media properties");
        }
        finally
        {
            _emitSemaphore.Release();
        }
    }

    private async Task PollProgressAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(1000, token);
                if (_currentSession != null && !_useWindowTitleFallback)
                {
                    var props = await _currentSession.TryGetMediaPropertiesAsync();
                    if (props != null)
                    {
                        var playbackInfo = _currentSession.GetPlaybackInfo();
                        var timeline = _currentSession.GetTimelineProperties();
                        var track = new TrackInfo
                        {
                            Title = props.Title ?? "",
                            Artist = props.Artist ?? "",
                            IsPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                            Source = "SMTC",
                            Position = timeline?.Position ?? TimeSpan.Zero,
                            Duration = timeline?.EndTime ?? TimeSpan.Zero
                        };
                        ProgressUpdated?.Invoke(track);
                    }
                }
                else if (_useWindowTitleFallback)
                {
                    var track = _windowTitleDetector.GetCurrentTrack();
                    if (track != null)
                    {
                        TrackChanged?.Invoke(track);
                    }
                }
            }
            catch (TaskCanceledException) { break; }
            catch (Exception ex)
            {
                Log.Debug(ex, "Progress poll error");
            }
        }
    }

    private void TryFallback()
    {
        _useWindowTitleFallback = true;
        Log.Information("Switched to WindowTitle fallback detector");
        _windowTitleDetector.Start();
    }

    private void OnWindowTitleTrackChanged(TrackInfo track)
    {
        Log.Information("Track changed via WindowTitle: \"{Title}\" by {Artist}", track.Title, track.Artist);
        TrackChanged?.Invoke(track);
    }

    public void ForceRefresh()
    {
        Log.Information("Force refresh triggered");
        _lastTitle = "";
        _lastArtist = "";
        if (_currentSession != null && !_useWindowTitleFallback)
        {
            _ = EmitCurrentTrack();
        }
        else
        {
            var track = _windowTitleDetector.GetCurrentTrack();
            if (track != null) TrackChanged?.Invoke(track);
        }
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _fallbackCts?.Cancel();
        _fallbackCts?.Dispose();
        if (_currentSession != null)
        {
            UnsubscribeFromSession(_currentSession);
        }
        if (_manager != null)
        {
            _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
        }
        _windowTitleDetector.TrackChanged -= OnWindowTitleTrackChanged;
        _windowTitleDetector.Stop();
    }
}
