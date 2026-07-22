using System;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using MusicOverlay.Models;
using MusicOverlay.Services;
using Serilog;

namespace MusicOverlay.ViewModels;

public partial class OverlayViewModel : ObservableObject
{
    private readonly ColorExtractorService _colorExtractor;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _artist = "";

    [ObservableProperty]
    private string _durationStr = "0:00";

    [ObservableProperty]
    private string _positionStr = "0:00";

    [ObservableProperty]
    private double _progressPercent;

    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private bool _showAlbumArt = true;

    [ObservableProperty]
    private bool _showProgressBar = true;

    [ObservableProperty]
    private System.Windows.Media.ImageSource? _albumArt;

    [ObservableProperty]
    private string _sourceLabel = "";

    [ObservableProperty]
    private Thickness _margin = new(0, -200, 0, 0);

    [ObservableProperty]
    private string _fontFamily = "Segoe UI";

    [ObservableProperty]
    private int _titleFontSize = 16;

    [ObservableProperty]
    private int _artistFontSize = 13;

    [ObservableProperty]
    private int _overlayWidth = 360;

    [ObservableProperty]
    private Color _dominantBackgroundColor = Color.FromRgb(30, 30, 30);

    public event Action? RequestSlideIn;

    private TrackInfo? _lastTrack;
    private bool _isAnimating;
    private double _smartGradientOpacity = 0.85;
    private Color _rawBackgroundColor = Color.FromRgb(30, 30, 30);
    private TimeSpan _lastReportedPosition;
    private DateTime _lastPositionUpdate = DateTime.MinValue;

    public double SmartGradientOpacity
    {
        get => _smartGradientOpacity;
        set
        {
            if (SetProperty(ref _smartGradientOpacity, value))
            {
                ApplyGradientOpacity();
            }
        }
    }

    private void ApplyGradientOpacity()
    {
        DominantBackgroundColor = Color.FromArgb(
            (byte)(_smartGradientOpacity * 255),
            _rawBackgroundColor.R, _rawBackgroundColor.G, _rawBackgroundColor.B);
    }

    public OverlayViewModel()
    {
        _colorExtractor = new ColorExtractorService();
    }

    public void UpdateTrack(TrackInfo track)
    {
        var trackChanged = _lastTrack == null || 
                          _lastTrack.Title != track.Title || 
                          _lastTrack.Artist != track.Artist;
        
        _lastTrack = track;
        Title = track.Title;
        Artist = track.Artist;

        if (trackChanged)
        {
            _lastReportedPosition = track.Position;
            _lastPositionUpdate = DateTime.UtcNow;
        }
        IsPlaying = track.IsPlaying;
        SourceLabel = track.Source;

        Log.Debug("VM.UpdateTrack: trackChanged={Changed} isAnimating={Anim} hasArt={HasArt} dur={Dur}s pos={Pos}s",
            trackChanged, _isAnimating, track.Thumbnail != null,
            track.Duration.TotalSeconds.ToString("F1"), track.Position.TotalSeconds.ToString("F1"));

        if (track.Thumbnail != null)
        {
            AlbumArt = track.Thumbnail;
            
            var (backgroundColor, _) = _colorExtractor.ExtractColors(track.Thumbnail as System.Windows.Media.Imaging.BitmapImage);
            _rawBackgroundColor = backgroundColor;
            ApplyGradientOpacity();
            Log.Debug("VM.UpdateTrack: SmartGradient applied: bg={BgColor}", backgroundColor);
        }

        if (track.Duration.TotalSeconds > 0)
        {
            DurationStr = FormatTimeSpan(track.Duration);
            PositionStr = FormatTimeSpan(track.Position);
            ProgressPercent = Math.Min(track.Position.TotalSeconds / track.Duration.TotalSeconds * 100.0, 100.0);
            Log.Debug("VM.UpdateTrack: Progress={Progress:F1}% pos={Pos} dur={Dur}",
                ProgressPercent, PositionStr, DurationStr);
        }

        if (trackChanged && !_isAnimating)
        {
            _isAnimating = true;
            Log.Debug("VM.UpdateTrack: Requesting slide-in");
            RequestSlideIn?.Invoke();
        }
    }

    public void UpdateProgress(TrackInfo track)
    {
        if (track.Duration.TotalSeconds > 0)
        {
            var currentPosition = track.Position;
            var displayPosition = currentPosition;

            if (track.IsPlaying)
            {
                if (_lastPositionUpdate != DateTime.MinValue && _lastReportedPosition == currentPosition)
                {
                    var elapsed = DateTime.UtcNow - _lastPositionUpdate;
                    var interpolated = _lastReportedPosition + elapsed;
                    if (interpolated <= track.Duration)
                        displayPosition = interpolated;
                }
                else
                {
                    _lastReportedPosition = currentPosition;
                    _lastPositionUpdate = DateTime.UtcNow;
                }
            }

            PositionStr = FormatTimeSpan(displayPosition);
            ProgressPercent = Math.Min(displayPosition.TotalSeconds / track.Duration.TotalSeconds * 100.0, 100.0);
            Log.Debug("VM.UpdateProgress: {Pos} / {Dur} ({Pct:F1}%)",
                PositionStr, FormatTimeSpan(track.Duration), ProgressPercent);
        }
        IsPlaying = track.IsPlaying;
    }

    public void OnSlideInComplete()
    {
        _isAnimating = false;
    }

    public void OnSlideOutComplete()
    {
        IsVisible = false;
        _isAnimating = false;
    }

    public void SetVisibility(bool visible)
    {
        IsVisible = visible;
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        return ts.TotalHours >= 1
            ? ts.ToString(@"h\:mm\:ss")
            : ts.ToString(@"m\:ss");
    }
}
