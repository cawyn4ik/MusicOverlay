using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using MusicOverlay.ViewModels;
using Serilog;

namespace MusicOverlay.Views;

public partial class OverlayWindow : Window
{
    private Storyboard? _slideInStoryboard;
    private Storyboard? _slideOutStoryboard;
    private OverlayViewModel? _viewModel;
    private System.Timers.Timer? _hideTimer;
    private double _userOpacity = 1.0;
    private int _overlayWidth = 360;
    private bool _widgetModeEnabled;
    private bool _isDragMode;
    private bool _isDragging;
    private Point _dragStartPoint;

    public OverlayWindow()
    {
        InitializeComponent();
        Log.Debug("OverlayWindow: Constructor");
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Log.Debug("OverlayWindow: Loaded, setting layered window styles");
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);

        LoadAnimation();
    }

    private void LoadAnimation()
    {
        _slideInStoryboard = (Storyboard)Resources["SlideInStoryboard"];
        _slideOutStoryboard = (Storyboard)Resources["SlideOutStoryboard"];

        _slideInStoryboard.Completed -= OnSlideInCompleted;
        _slideInStoryboard.Completed += OnSlideInCompleted;

        _slideOutStoryboard.Completed -= OnSlideOutCompleted;
        _slideOutStoryboard.Completed += OnSlideOutCompleted;
        Log.Debug("OverlayWindow: Animations loaded");
    }

    private void OnSlideInCompleted(object? sender, EventArgs e)
    {
        Log.Debug("OverlayWindow: SlideIn completed");
        _viewModel?.OnSlideInComplete();
        MainBorder.Opacity = _userOpacity;
        StartHideTimer();
    }

    private void OnSlideOutCompleted(object? sender, EventArgs e)
    {
        Log.Debug("OverlayWindow: SlideOut completed");
        _viewModel?.OnSlideOutComplete();
    }

    public void SetViewModel(OverlayViewModel viewModel)
    {
        if (DataContext == viewModel) return;
        Log.Debug("OverlayWindow: Setting ViewModel");
        DataContext = viewModel;
        _viewModel = viewModel;
        _viewModel.RequestSlideIn += OnRequestSlideIn;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        _hideTimer?.Stop();
        _hideTimer?.Dispose();
        _hideTimer = new System.Timers.Timer(4000);
        _hideTimer.Elapsed += (s, a) =>
        {
            Dispatcher.Invoke(() =>
            {
                if (_viewModel?.IsPlaying == true)
                {
                    Log.Debug("OverlayWindow: Hide timer elapsed, sliding out");
                    OnRequestSlideOut();
                }
            });
        };
        _hideTimer.AutoReset = false;
    }

    public void UpdateDisplayDuration(int ms)
    {
        Log.Debug("OverlayWindow: DisplayDuration={Ms}ms", ms);
        if (_hideTimer != null)
        {
            _hideTimer.Interval = ms > 0 ? ms : 1;
        }
    }

    public void UpdateClickThrough(bool enabled)
    {
        Log.Debug("OverlayWindow: ClickThrough={Enabled}", enabled);
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        if (enabled)
        {
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW));
            MainBorder.IsHitTestVisible = false;
        }
        else
        {
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr((exStyle & ~(WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW)) | WS_EX_LAYERED));
            MainBorder.IsHitTestVisible = true;
        }
    }

    public void UpdateWidgetMode(bool enabled)
    {
        Log.Debug("OverlayWindow: WidgetMode={Enabled}", enabled);
        _widgetModeEnabled = enabled;
        if (enabled)
        {
            _hideTimer?.Stop();
        }
        else if (_viewModel?.IsVisible == true && _viewModel?.IsPlaying == true)
        {
            StartHideTimer();
        }
    }

    public bool IsWidgetModeEnabled() => _widgetModeEnabled;

    public void EnableDragMode()
    {
        _isDragMode = true;
        UpdateClickThrough(false);
        MainBorder.Cursor = Cursors.SizeAll;
        Show();
        Topmost = true;
        Log.Information("OverlayWindow: Drag mode enabled");
    }

    public void DisableDragMode()
    {
        _isDragMode = false;
        UpdateClickThrough(true);
        MainBorder.Cursor = Cursors.Arrow;
        if (_viewModel != null && _viewModel.IsVisible)
            Show();
        else
            Hide();
        Log.Information("OverlayWindow: Drag mode disabled");
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragMode) return;
        _isDragging = true;
        _dragStartPoint = e.GetPosition(this);
        MainBorder.CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragMode || !_isDragging) return;
        var currentPos = e.GetPosition(this);
        var diff = currentPos - _dragStartPoint;
        Left += diff.X;
        Top += diff.Y;
        e.Handled = true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragMode) return;
        _isDragging = false;
        Mouse.Capture(null);
        e.Handled = true;
    }

    public void UpdateVerticalOffset(int offset)
    {
        Log.Debug("OverlayWindow: VerticalOffset={Offset}", offset);
        Top = offset;
    }

    public void UpdateHorizontalPosition(string position)
    {
        var screenWidth = SystemParameters.PrimaryScreenWidth;
        var borderWidth = _overlayWidth > 0 ? _overlayWidth : 360;
        var offset = (screenWidth - borderWidth) / 2;

        switch (position.ToLowerInvariant())
        {
            case "left":
                Left = -offset;
                break;
            case "right":
                Left = offset;
                break;
            default:
                Left = 0;
                break;
        }
        Log.Debug("OverlayWindow: Position={Position} screenW={ScreenW} borderW={BorderW} Left={Left}",
            position, screenWidth, borderWidth, Left);
    }

    public void UpdateOverlayWidth(int width)
    {
        _overlayWidth = width;
    }

    public void UpdateOverlayOpacity(double opacity)
    {
        Log.Debug("OverlayWindow: Opacity={Opacity}", opacity);
        _userOpacity = opacity;
        MainBorder.Opacity = opacity;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlayViewModel.IsVisible) && _viewModel != null)
        {
            Log.Debug("OverlayWindow: IsVisible changed to {IsVisible}", _viewModel.IsVisible);
            if (_viewModel.IsVisible)
                Show();
            else
                Hide();
        }
    }

    private void OnRequestSlideIn()
    {
        Log.Debug("OverlayWindow: SlideIn requested");
        _hideTimer?.Stop();
        MainBorder.Opacity = 0;
        Show();
        Topmost = true;
        MainBorder.BeginStoryboard(_slideInStoryboard);
    }

    private void OnRequestSlideOut()
    {
        Log.Debug("OverlayWindow: SlideOut requested");
        if (_slideOutStoryboard == null) return;
        _hideTimer?.Stop();
        MainBorder.BeginStoryboard(_slideOutStoryboard);
    }

    public void ForceHide()
    {
        Log.Debug("OverlayWindow: ForceHide");
        _hideTimer?.Stop();
        _viewModel?.OnSlideOutComplete();
        Hide();
    }

    private void StartHideTimer()
    {
        if (_widgetModeEnabled) return;
        var interval = _hideTimer?.Interval ?? 0;
        Log.Debug("OverlayWindow: Starting hide timer ({Interval}ms)", interval);
        _hideTimer?.Start();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_TOOLWINDOW = 0x80;

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "GetWindowLongPtr")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowLongPtr")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
}
