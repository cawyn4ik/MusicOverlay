using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Hardcodet.Wpf.TaskbarNotification;
using MusicOverlay.Models;
using MusicOverlay.Services;
using MusicOverlay.ViewModels;
using MusicOverlay.Views;
using Serilog;
using Serilog.Core;

namespace MusicOverlay;

public partial class App : Application
{
    private Mutex? _mutex;
    private TaskbarIcon? _trayIcon;
    private MediaService? _mediaService;
    private HotkeyService? _hotkeyService;
    private SettingsService? _settingsService;
    private OverlayViewModel? _overlayViewModel;
    private OverlayWindow? _overlayWindow;
    private SettingsWindow? _settingsWindow;
    private AlbumArtService? _albumArtService;
    private WindowTitleDetector? _windowTitleDetector;
    private System.Timers.Timer? _pauseHideTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        CrashReporter.Initialize();

        _mutex = new Mutex(true, "MusicOverlay-SingleInstance", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("MusicOverlay is already running.", "MusicOverlay",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _settingsService = new SettingsService();
        SetupLogging(_settingsService.Settings.LogLevel);

        Log.Information("=== MusicOverlay starting ===");
        Log.Information("Settings: Width={Width}, Opacity={Opacity}, Font={Font}",
            _settingsService.Settings.Width,
            _settingsService.Settings.Opacity, _settingsService.Settings.FontFamily);

        _albumArtService = new AlbumArtService();
        _windowTitleDetector = new WindowTitleDetector();

        _mediaService = new MediaService(_windowTitleDetector, _albumArtService);
        _overlayViewModel = new OverlayViewModel();

        _overlayWindow = new OverlayWindow();
        _overlayWindow.SetViewModel(_overlayViewModel);
        ApplySettingsToOverlay(_settingsService.Settings);

        _mediaService.TrackChanged += track =>
        {
            var sw = Stopwatch.StartNew();
            Dispatcher.BeginInvoke(() =>
            {
                Log.Debug("App.TrackChanged: Title=\"{Title}\" Artist=\"{Artist}\" Source={Source} HasArt={HasArt}",
                    track.Title, track.Artist, track.Source, track.Thumbnail != null);

                _overlayViewModel.ShowAlbumArt = _settingsService.Settings.ShowAlbumArt;
                _overlayViewModel.ShowProgressBar = _settingsService.Settings.ShowProgressBar;
                _overlayViewModel.UpdateTrack(track);

                Log.Debug("App.TrackChanged: UpdateTrack done in {Elapsed}ms, IsPlaying={IsPlaying}",
                    sw.ElapsedMilliseconds, track.IsPlaying);

                if (track.IsPlaying == false && _settingsService.Settings.HideOnPause && !_overlayWindow.IsWidgetModeEnabled())
                {
                    _pauseHideTimer?.Stop();
                    _pauseHideTimer?.Dispose();

                    var delay = _settingsService.Settings.HideOnPauseDelay;
                    Log.Debug("App.TrackChanged: Paused, scheduling hide in {Delay}ms", delay);
                    if (delay > 0)
                    {
                        _pauseHideTimer = new System.Timers.Timer(delay);
                        _pauseHideTimer.Elapsed += (s, a) =>
                        {
                            Dispatcher.Invoke(() =>
                            {
                                Log.Debug("App: Pause timer elapsed, hiding overlay");
                                _overlayWindow.ForceHide();
                            });
                        };
                        _pauseHideTimer.AutoReset = false;
                        _pauseHideTimer.Start();
                    }
                    else
                    {
                        Log.Debug("App.TrackChanged: Paused, hiding immediately");
                        _overlayWindow.ForceHide();
                    }
                }
            });
        };

        _mediaService.ProgressUpdated += track =>
        {
            Dispatcher.BeginInvoke(() =>
            {
                _overlayViewModel.UpdateProgress(track);
            });
        };

        _overlayWindow.Show();
        _overlayWindow.Hide();
        Log.Debug("App: Overlay window created and hidden");

        _ = _mediaService.InitializeAsync();

        RegisterHotkeys();

        SetupTrayIcon();

        Log.Information("MusicOverlay started successfully");
    }

    private void SetupLogging(string logLevel)
    {
        var level = logLevel.ToLowerInvariant() switch
        {
            "verbose" => Serilog.Events.LogEventLevel.Verbose,
            "debug" => Serilog.Events.LogEventLevel.Debug,
            "information" => Serilog.Events.LogEventLevel.Information,
            "warning" => Serilog.Events.LogEventLevel.Warning,
            "error" => Serilog.Events.LogEventLevel.Error,
            _ => Serilog.Events.LogEventLevel.Information
        };

        var logsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        Directory.CreateDirectory(logsDir);

        var config = new LoggerConfiguration()
            .MinimumLevel.Is(level)
            .WriteTo.File(
                Path.Combine(logsDir, "log-.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30);

#if DEBUG
        config.WriteTo.Debug();
#endif

        Log.Logger = config.CreateLogger();
    }

    private void SetupTrayIcon()
    {
        _trayIcon = new TaskbarIcon
        {
            Icon = CreateDefaultIcon(),
            ToolTipText = "MusicOverlay"
        };

        var contextMenu = new ContextMenu();

        var nowPlayingItem = new MenuItem
        {
            Header = "♫ Now Playing",
            IsEnabled = false
        };

        var settingsItem = new MenuItem
        {
            Header = "⚙ Settings"
        };
        settingsItem.Click += (s, e) => OpenSettings();

        var toggleItem = new MenuItem
        {
            Header = "👁 Show/Hide"
        };
        toggleItem.Click += (s, e) => ToggleOverlay();

        var refreshItem = new MenuItem
        {
            Header = "🎵 Force Update"
        };
        refreshItem.Click += (s, e) => ForceRefresh();

        var exitItem = new MenuItem
        {
            Header = "❌ Exit"
        };
        exitItem.Click += (s, e) => ExitApp();

        contextMenu.Items.Add(nowPlayingItem);
        contextMenu.Items.Add(new Separator());
        contextMenu.Items.Add(settingsItem);
        contextMenu.Items.Add(toggleItem);
        contextMenu.Items.Add(refreshItem);
        contextMenu.Items.Add(new Separator());
        contextMenu.Items.Add(exitItem);

        _trayIcon.ContextMenu = contextMenu;

        _trayIcon.TrayMouseDoubleClick += (s, e) => ToggleOverlay();
    }

    private void RegisterHotkeys()
    {
        _hotkeyService = new HotkeyService();
        _hotkeyService.Initialize(_overlayWindow);

        var settings = _settingsService!.Settings;

        Log.Debug("App: Registering hotkeys: Toggle={Toggle}, Refresh={Refresh}, Settings={Settings}, Quit={Quit}",
            settings.HotkeyToggle, settings.HotkeyRefresh, settings.HotkeySettings, settings.HotkeyQuit);

        _hotkeyService.Register(settings.HotkeyToggle, () =>
        {
            Log.Debug("App: Hotkey Toggle triggered");
            Dispatcher.Invoke(ToggleOverlay);
        });

        _hotkeyService.Register(settings.HotkeyRefresh, () =>
        {
            Log.Debug("App: Hotkey Refresh triggered");
            Dispatcher.Invoke(ForceRefresh);
        });

        _hotkeyService.Register(settings.HotkeySettings, () =>
        {
            Log.Debug("App: Hotkey Settings triggered");
            Dispatcher.Invoke(OpenSettings);
        });

        _hotkeyService.Register(settings.HotkeyQuit, () =>
        {
            Log.Debug("App: Hotkey Quit triggered");
            Dispatcher.Invoke(ExitApp);
        });
    }

    private void ReRegisterHotkeys()
    {
        Log.Debug("App: Re-registering hotkeys after settings change");
        _hotkeyService?.Dispose();
        RegisterHotkeys();
    }

    private void ToggleOverlay()
    {
        if (_overlayWindow == null) return;
        if (_overlayWindow.Visibility == Visibility.Visible)
        {
            Log.Debug("App: Toggle overlay -> hide");
            _overlayWindow.ForceHide();
        }
        else
        {
            Log.Debug("App: Toggle overlay -> force refresh");
            _mediaService?.ForceRefresh();
        }
    }

    private void ForceRefresh()
    {
        Log.Debug("App: Force refresh triggered");
        _mediaService?.ForceRefresh();
    }

    private void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            Log.Debug("App: Settings window already open, focusing");
            _settingsWindow.Focus();
            return;
        }

        Log.Debug("App: Opening settings window");
        var vm = new SettingsViewModel(_settingsService!.Settings);
        vm.SettingsApplied += newSettings =>
        {
            Log.Information("App: Settings applied: Width={Width}, Opacity={Opacity}",
                newSettings.Width, newSettings.Opacity);
            ApplySettingsToOverlay(newSettings);
            ReRegisterHotkeys();
        };

        _settingsWindow = new SettingsWindow(vm);
        _settingsWindow.Closed += (s, a) =>
        {
            Log.Debug("App: Settings window closed");
            _settingsWindow = null;
            _overlayWindow.DisableDragMode();
        };
        _settingsWindow.Show();

        _overlayWindow.EnableDragMode();
    }

    private void ApplySettingsToOverlay(AppSettings settings)
    {
        if (_overlayWindow == null) return;

        Log.Debug("App.ApplySettings: pos={Pos} offset={Offset} opacity={Opacity} duration={Duration} width={Width}",
            settings.HorizontalPosition, settings.VerticalOffset, settings.Opacity,
            settings.DisplayDuration, settings.Width);

        _overlayWindow.UpdateVerticalOffset(settings.VerticalOffset);
        _overlayWindow.UpdateHorizontalPosition(settings.HorizontalPosition);
        _overlayWindow.UpdateOverlayOpacity(settings.Opacity);
        _overlayWindow.UpdateDisplayDuration(settings.DisplayDuration);
        _overlayWindow.UpdateClickThrough(true);
        _overlayWindow.UpdateWidgetMode(settings.WidgetMode);
        _overlayWindow.UpdateOverlayWidth(settings.Width);
        _overlayWindow.UpdateHorizontalPosition(settings.HorizontalPosition);

        _overlayViewModel.OverlayWidth = settings.Width;
        _overlayViewModel.ShowAlbumArt = settings.ShowAlbumArt;
        _overlayViewModel.ShowProgressBar = settings.ShowProgressBar;
        _overlayViewModel.FontFamily = settings.FontFamily;
        _overlayViewModel.TitleFontSize = settings.TitleFontSize;
        _overlayViewModel.ArtistFontSize = settings.ArtistFontSize;
        _overlayViewModel.SmartGradientOpacity = settings.SmartGradientOpacity;
    }

    private void ExitApp()
    {
        var settings = _settingsService?.Settings;
        if (settings?.ConfirmOnExit == true)
        {
            var result = MessageBox.Show("Are you sure you want to exit MusicOverlay?",
                "MusicOverlay", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                Log.Debug("App: Exit cancelled by user");
                return;
            }
        }

        Log.Information("MusicOverlay shutting down");
        _mediaService?.Dispose();
        _hotkeyService?.Dispose();
        _trayIcon?.Dispose();
        _albumArtService?.Dispose();
        _windowTitleDetector?.Stop();
        Log.CloseAndFlush();
        Shutdown();
    }

    private static System.Drawing.Icon CreateDefaultIcon()
    {
        using var bmp = new System.Drawing.Bitmap(16, 16);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        g.Clear(System.Drawing.Color.Transparent);
        g.DrawString("♪", new System.Drawing.Font("Segoe UI", 11, System.Drawing.FontStyle.Bold),
            System.Drawing.Brushes.White, 0, 0);
        var hicon = bmp.GetHicon();
        var icon = System.Drawing.Icon.FromHandle(hicon);
        DestroyIcon(hicon);
        return icon;
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
