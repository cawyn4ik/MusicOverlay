using System;
using System.Collections.Generic;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicOverlay.Models;

namespace MusicOverlay.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private bool _isLoading;

    public IReadOnlyList<string> AvailableThemes { get; } = new[] { "Minimal", "Neon", "Glass" };
    public IReadOnlyList<string> AvailableProviders { get; } = new[] { "Auto", "Deezer", "iTunes", "None" };
    public IReadOnlyList<string> AvailableLogLevels { get; } = new[] { "Verbose", "Debug", "Information", "Warning", "Error" };
    public IReadOnlyList<string> AvailablePositions { get; } = new[] { "Left", "Center", "Right" };
    public IReadOnlyList<string> AvailableFonts { get; } = new[] 
    {
        "Segoe UI", "Arial", "Consolas", "Verdana", "Tahoma",
        "Trebuchet MS", "Georgia", "Times New Roman", "Courier New", "Lucida Console"
    };

    [ObservableProperty]
    private string _theme;

    [ObservableProperty]
    private int _displayDuration;

    [ObservableProperty]
    private int _overlayWidth;

    [ObservableProperty]
    private int _verticalOffset;

    [ObservableProperty]
    private string _horizontalPosition;

    [ObservableProperty]
    private double _opacity;

    [ObservableProperty]
    private string _fontFamily;

    [ObservableProperty]
    private int _titleFontSize;

    [ObservableProperty]
    private int _artistFontSize;

    [ObservableProperty]
    private bool _showAlbumArt;

    [ObservableProperty]
    private bool _showProgressBar;

    [ObservableProperty]
    private bool _widgetMode;

    [ObservableProperty]
    private bool _hideOnPause;

    [ObservableProperty]
    private int _hideOnPauseDelay;

    [ObservableProperty]
    private bool _detectByWindowTitle;

    [ObservableProperty]
    private string _yandexMusicProcessName;

    [ObservableProperty]
    private bool _enableAlbumArtSearch;

    [ObservableProperty]
    private string _albumArtProvider;

    [ObservableProperty]
    private bool _enableSmartGradient;

    [ObservableProperty]
    private double _smartGradientOpacity;

    [ObservableProperty]
    private string _logLevel;

    [ObservableProperty]
    private string _hotkeyToggle;

    [ObservableProperty]
    private string _hotkeyRefresh;

    [ObservableProperty]
    private string _hotkeySettings;

    [ObservableProperty]
    private string _hotkeyQuit;

    [ObservableProperty]
    private bool _confirmOnExit;

    public event Action<AppSettings>? SettingsApplied;

    public SettingsViewModel(AppSettings settings)
    {
        _settings = settings;
        _isLoading = true;
        Theme = "";
        YandexMusicProcessName = "";
        AlbumArtProvider = "Auto";
        LogLevel = "Information";
        HorizontalPosition = "Center";
        FontFamily = "Segoe UI";
        HotkeyToggle = "";
        HotkeyRefresh = "";
        HotkeySettings = "";
        HotkeyQuit = "";
        LoadFromSettings();
        _isLoading = false;
        PropertyChanged += OnAnyPropertyChanged;
    }

    private void LoadFromSettings()
    {
        _isLoading = true;
        Theme = CleanComboBoxValue(_settings.Theme);
        DisplayDuration = _settings.DisplayDuration;
        OverlayWidth = _settings.Width;
        VerticalOffset = _settings.VerticalOffset;
        HorizontalPosition = CleanComboBoxValue(_settings.HorizontalPosition);
        Opacity = _settings.Opacity;
        FontFamily = CleanComboBoxValue(_settings.FontFamily);
        TitleFontSize = _settings.TitleFontSize;
        ArtistFontSize = _settings.ArtistFontSize;
        ShowAlbumArt = _settings.ShowAlbumArt;
        ShowProgressBar = _settings.ShowProgressBar;
        WidgetMode = _settings.WidgetMode;
        HideOnPause = _settings.HideOnPause;
        HideOnPauseDelay = _settings.HideOnPauseDelay;
        DetectByWindowTitle = _settings.DetectByWindowTitle;
        YandexMusicProcessName = _settings.YandexMusicProcessName;
        EnableAlbumArtSearch = _settings.EnableAlbumArtSearch;
        AlbumArtProvider = CleanComboBoxValue(_settings.AlbumArtProvider);
        EnableSmartGradient = _settings.EnableSmartGradient;
        SmartGradientOpacity = _settings.SmartGradientOpacity;
        LogLevel = CleanComboBoxValue(_settings.LogLevel);
        HotkeyToggle = _settings.HotkeyToggle;
        HotkeyRefresh = _settings.HotkeyRefresh;
        HotkeySettings = _settings.HotkeySettings;
        HotkeyQuit = _settings.HotkeyQuit;
        ConfirmOnExit = _settings.ConfirmOnExit;
        _isLoading = false;
    }

    private void OnAnyPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_isLoading) return;
        if (e.PropertyName == nameof(ApplyCommand)) return;
        Apply();
    }

    private string CleanComboBoxValue(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        
        const string prefix = "System.Windows.Controls.ComboBoxItem: ";
        if (value.StartsWith(prefix))
        {
            return value.Substring(prefix.Length);
        }
        return value;
    }

    [RelayCommand]
    private void Apply()
    {
        _settings.Theme = Theme;
        _settings.DisplayDuration = DisplayDuration;
        _settings.Width = OverlayWidth;
        _settings.VerticalOffset = VerticalOffset;
        _settings.HorizontalPosition = HorizontalPosition;
        _settings.Opacity = Opacity;
        _settings.FontFamily = FontFamily;
        _settings.TitleFontSize = TitleFontSize;
        _settings.ArtistFontSize = ArtistFontSize;
        _settings.ShowAlbumArt = ShowAlbumArt;
        _settings.ShowProgressBar = ShowProgressBar;
        _settings.WidgetMode = WidgetMode;
        _settings.HideOnPause = HideOnPause;
        _settings.HideOnPauseDelay = HideOnPauseDelay;
        _settings.DetectByWindowTitle = DetectByWindowTitle;
        _settings.YandexMusicProcessName = YandexMusicProcessName;
        _settings.EnableAlbumArtSearch = EnableAlbumArtSearch;
        _settings.AlbumArtProvider = AlbumArtProvider;
        _settings.EnableSmartGradient = EnableSmartGradient;
        _settings.SmartGradientOpacity = SmartGradientOpacity;
        _settings.LogLevel = LogLevel;
        _settings.HotkeyToggle = HotkeyToggle;
        _settings.HotkeyRefresh = HotkeyRefresh;
        _settings.HotkeySettings = HotkeySettings;
        _settings.HotkeyQuit = HotkeyQuit;
        _settings.ConfirmOnExit = ConfirmOnExit;
        _settings.Save();

        SettingsApplied?.Invoke(_settings);
    }

    [RelayCommand]
    private void Cancel()
    {
        LoadFromSettings();
    }

    [RelayCommand]
    private void ResetDefaults()
    {
        var defaults = new AppSettings();
        Theme = defaults.Theme;
        DisplayDuration = defaults.DisplayDuration;
        OverlayWidth = defaults.Width;
        VerticalOffset = defaults.VerticalOffset;
        HorizontalPosition = defaults.HorizontalPosition;
        Opacity = defaults.Opacity;
        FontFamily = defaults.FontFamily;
        TitleFontSize = defaults.TitleFontSize;
        ArtistFontSize = defaults.ArtistFontSize;
        ShowAlbumArt = defaults.ShowAlbumArt;
        ShowProgressBar = defaults.ShowProgressBar;
        WidgetMode = defaults.WidgetMode;
        HideOnPause = defaults.HideOnPause;
        HideOnPauseDelay = defaults.HideOnPauseDelay;
        DetectByWindowTitle = defaults.DetectByWindowTitle;
        YandexMusicProcessName = defaults.YandexMusicProcessName;
        EnableAlbumArtSearch = defaults.EnableAlbumArtSearch;
        AlbumArtProvider = defaults.AlbumArtProvider;
        EnableSmartGradient = defaults.EnableSmartGradient;
        SmartGradientOpacity = defaults.SmartGradientOpacity;
        LogLevel = defaults.LogLevel;
        HotkeyToggle = defaults.HotkeyToggle;
        HotkeyRefresh = defaults.HotkeyRefresh;
        HotkeySettings = defaults.HotkeySettings;
        HotkeyQuit = defaults.HotkeyQuit;
        ConfirmOnExit = defaults.ConfirmOnExit;
    }
}
