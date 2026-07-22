using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Serilog;

namespace MusicOverlay.Services;

public class HotkeyService : IDisposable
{
    private readonly Dictionary<int, Action> _actions = new();
    private readonly Dictionary<string, int> _registered = new();
    private int _currentId;
    private HwndSource? _source;

    public event Action<string>? HotkeyPressed;

    public void Initialize(Window window)
    {
        _source = PresentationSource.FromVisual(window) as HwndSource;
        if (_source == null)
        {
            var helper = new WindowInteropHelper(window);
            _source = HwndSource.FromHwnd(helper.EnsureHandle());
        }
        _source?.AddHook(WndProc);
    }

    public bool Register(string hotkey, Action action)
    {
        if (string.IsNullOrWhiteSpace(hotkey) || hotkey == "None")
            return false;

        var parts = hotkey.Split('+');
        uint mod = 0;
        uint key = 0;

        foreach (var part in parts)
        {
            var p = part.Trim().ToLowerInvariant();
            switch (p)
            {
                case "ctrl": mod |= 0x0002; break;
                case "shift": mod |= 0x0004; break;
                case "alt": mod |= 0x0001; break;
                case "win": mod |= 0x0008; break;
                default:
                    key = (uint)KeyCode(p);
                    break;
            }
        }

        if (key == 0) return false;

        var id = ++_currentId;
        var hwnd = _source?.Handle ?? IntPtr.Zero;
        if (hwnd == IntPtr.Zero) return false;

        if (RegisterHotKey(hwnd, id, mod, key))
        {
            _actions[id] = action;
            _registered[hotkey] = id;
            Log.Information("Hotkey registered: {Hotkey} (ID={Id})", hotkey, id);
            return true;
        }
        else
        {
            Log.Warning("Failed to register hotkey: {Hotkey}", hotkey);
            return false;
        }
    }

    public void Unregister(string hotkey)
    {
        if (_registered.TryGetValue(hotkey, out var id))
        {
            UnregisterHotKey(_source?.Handle ?? IntPtr.Zero, id);
            _actions.Remove(id);
            _registered.Remove(hotkey);
            Log.Information("Hotkey unregistered: {Hotkey}", hotkey);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (_actions.TryGetValue(id, out var action))
            {
                action();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private static int KeyCode(string key) => key.ToLowerInvariant() switch
    {
        "m" => 0x4D,
        "f" => 0x46,
        "s" => 0x53,
        "q" => 0x51,
        "a" => 0x41,
        "b" => 0x42,
        "c" => 0x43,
        "d" => 0x44,
        "e" => 0x45,
        "g" => 0x47,
        "h" => 0x48,
        "i" => 0x49,
        "j" => 0x4A,
        "k" => 0x4B,
        "l" => 0x4C,
        "n" => 0x4E,
        "o" => 0x4F,
        "p" => 0x50,
        "r" => 0x52,
        "t" => 0x54,
        "u" => 0x55,
        "v" => 0x56,
        "w" => 0x57,
        "x" => 0x58,
        "y" => 0x59,
        "z" => 0x5A,
        "0" => 0x30, "1" => 0x31, "2" => 0x32, "3" => 0x33, "4" => 0x34,
        "5" => 0x35, "6" => 0x36, "7" => 0x37, "8" => 0x38, "9" => 0x39,
        "f1" => 0x70, "f2" => 0x71, "f3" => 0x72, "f4" => 0x73,
        "f5" => 0x74, "f6" => 0x75, "f7" => 0x76, "f8" => 0x77,
        "f9" => 0x78, "f10" => 0x79, "f11" => 0x7A, "f12" => 0x7B,
        "space" => 0x20, "enter" => 0x0D, "escape" => 0x1B,
        "up" => 0x26, "down" => 0x28, "left" => 0x25, "right" => 0x27,
        _ => 0
    };

    private const int WM_HOTKEY = 0x0312;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public void Dispose()
    {
        foreach (var kvp in _registered)
        {
            UnregisterHotKey(_source?.Handle ?? IntPtr.Zero, kvp.Value);
        }
        _actions.Clear();
        _registered.Clear();
    }
}
