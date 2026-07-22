using MusicOverlay.Models;
using Serilog;

namespace MusicOverlay.Services;

public class SettingsService
{
    public AppSettings Settings { get; private set; }

    public SettingsService()
    {
        Settings = AppSettings.Load();
        Log.Information("Settings loaded from {Path}", AppSettings.FilePath);
    }

    public void Save()
    {
        Settings.Save();
        Log.Information("Settings saved to {Path}", AppSettings.FilePath);
    }

    public void Reload()
    {
        Settings = AppSettings.Load();
        Log.Information("Settings reloaded from {Path}", AppSettings.FilePath);
    }
}
