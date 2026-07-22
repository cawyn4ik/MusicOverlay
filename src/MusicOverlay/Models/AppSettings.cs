using System.IO;
using Newtonsoft.Json;

namespace MusicOverlay.Models;

public class AppSettings
{
    public string Theme { get; set; } = "Minimal";
    public int DisplayDuration { get; set; } = 4000;
    public int Width { get; set; } = 360;
    public int VerticalOffset { get; set; } = 20;
    public string HorizontalPosition { get; set; } = "Center";
    public double Opacity { get; set; } = 0.9;
    public string FontFamily { get; set; } = "Segoe UI";
    public int TitleFontSize { get; set; } = 16;
    public int ArtistFontSize { get; set; } = 13;
    public bool ShowAlbumArt { get; set; } = true;
    public bool ShowProgressBar { get; set; } = true;
    public bool WidgetMode { get; set; } = false;
    public bool HideOnPause { get; set; } = true;
    public int HideOnPauseDelay { get; set; } = 0;

    public bool DetectByWindowTitle { get; set; } = true;
    public string YandexMusicProcessName { get; set; } = "YandexMusic";

    public bool EnableAlbumArtSearch { get; set; } = true;
    public string AlbumArtProvider { get; set; } = "Auto";

    public bool EnableSmartGradient { get; set; } = false;
    public double SmartGradientOpacity { get; set; } = 0.85;

    public string LogLevel { get; set; } = "Information";

    public string HotkeyToggle { get; set; } = "Ctrl+Shift+M";
    public string HotkeyRefresh { get; set; } = "Ctrl+Shift+F";
    public string HotkeySettings { get; set; } = "Ctrl+Shift+S";
    public string HotkeyQuit { get; set; } = "Ctrl+Shift+Q";
    public bool ConfirmOnExit { get; set; } = false;

    public static string FilePath =>
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                return JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var json = JsonConvert.SerializeObject(this, Formatting.Indented);
            File.WriteAllText(FilePath, json);
        }
        catch { }
    }
}
