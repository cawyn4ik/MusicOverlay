using System;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using MusicOverlay.Models;
using MusicOverlay.Services;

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

    [ObservableProperty]
    private Color _dynamicTitleColor = Colors.White;

    [ObservableProperty]
    private Color _dynamicArtistColor = Colors.White;

    public event Action? RequestSlideIn;

    private TrackInfo? _lastTrack;
    private bool _isAnimating;
    private bool _enableSmartGradient = false;

    public bool EnableSmartGradient
    {
        get => _enableSmartGradient;
        set => SetProperty(ref _enableSmartGradient, value);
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
        IsPlaying = track.IsPlaying;
        SourceLabel = track.Source;

        if (track.Thumbnail != null)
        {
            AlbumArt = track.Thumbnail;
            
            if (_enableSmartGradient)
            {
                var (backgroundColor, textColor) = _colorExtractor.ExtractColors(track.Thumbnail as System.Windows.Media.Imaging.BitmapImage);
                DominantBackgroundColor = backgroundColor;
                DynamicTitleColor = textColor;
                DynamicArtistColor = Color.FromArgb(200, textColor.R, textColor.G, textColor.B);
            }
        }

        if (track.Duration.TotalSeconds > 0)
        {
            DurationStr = FormatTimeSpan(track.Duration);
            PositionStr = FormatTimeSpan(track.Position);
            ProgressPercent = Math.Min(track.Position.TotalSeconds / track.Duration.TotalSeconds * 100.0, 100.0);
        }

        if (!_isAnimating)
        {
            _isAnimating = true;
            RequestSlideIn?.Invoke();
        }
    }

    public void UpdateProgress(TrackInfo track)
    {
        if (track.Duration.TotalSeconds > 0)
        {
            PositionStr = FormatTimeSpan(track.Position);
            ProgressPercent = Math.Min(track.Position.TotalSeconds / track.Duration.TotalSeconds * 100.0, 100.0);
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
