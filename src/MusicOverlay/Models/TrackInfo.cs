using System.Windows.Media.Imaging;

namespace MusicOverlay.Models;

public class TrackInfo
{
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public BitmapImage? Thumbnail { get; set; }
    public TimeSpan Duration { get; set; }
    public TimeSpan Position { get; set; }
    public bool IsPlaying { get; set; }
    public string Source { get; set; } = "SMTC";

    public bool IsEmpty => string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Artist);
}
