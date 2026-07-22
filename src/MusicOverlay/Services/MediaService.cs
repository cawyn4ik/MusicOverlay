using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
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

            if (title == _lastTitle && artist == _lastArtist)
                return;

            _lastTitle = title;
            _lastArtist = artist;

            var track = new TrackInfo
            {
                Title = title,
                Artist = artist,
                IsPlaying = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                Source = "SMTC",
                Thumbnail = null
            };

            Log.Information("Track changed via SMTC: \"{Title}\" by {Artist}", track.Title, track.Artist);
            TrackChanged?.Invoke(track);

            _ = LoadAlbumArtAsync(track, props.Thumbnail);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error getting SMTC media properties");
        }
    }

    private async Task LoadAlbumArtAsync(TrackInfo track, Windows.Storage.Streams.IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail != null)
        {
            try
            {
                var stream = await thumbnail.OpenReadAsync();
                var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                using var memStream = new MemoryStream();
                using var inputStream = stream.AsStreamForRead();
                await inputStream.CopyToAsync(memStream);
                memStream.Position = 0;
                bitmap.BeginInit();
                bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.StreamSource = memStream;
                bitmap.EndInit();
                bitmap.Freeze();
                track.Thumbnail = bitmap;
                Log.Debug("Album art loaded from SMTC thumbnail");
                TrackChanged?.Invoke(track);
                return;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to load SMTC thumbnail");
            }
        }

        var art = await _albumArtService.GetAlbumArtAsync(track.Artist, track.Title);
        if (art != null)
        {
            track.Thumbnail = art;
            TrackChanged?.Invoke(track);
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
                        var track = new TrackInfo
                        {
                            Title = props.Title ?? "",
                            Artist = props.Artist ?? "",
                            IsPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                            Source = "SMTC"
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
