using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Newtonsoft.Json.Linq;
using Serilog;

namespace MusicOverlay.Services;

public class AlbumArtService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ConcurrentDictionary<string, BitmapImage> _cache = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();
    private BitmapImage? _placeholder;
    private readonly object _placeholderLock = new();

    public AlbumArtService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("MusicOverlay/1.0");
    }

    public async Task<BitmapImage?> GetAlbumArtAsync(string artist, string track)
    {
        if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(track))
            return null;

        var key = $"{artist.Trim().ToLowerInvariant()} - {track.Trim().ToLowerInvariant()}";

        if (_cache.TryGetValue(key, out var cached))
        {
            Log.Debug("Album art cache hit: {Key}", key);
            return cached;
        }

        var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync();

        var sw = Stopwatch.StartNew();

        try
        {
            if (_cache.TryGetValue(key, out cached))
                return cached;

            BitmapImage? result = null;

            var tasks = new Task<BitmapImage?>[]
            {
                TryDeezerAsync(artist, track),
                TryITunesAsync(artist, track),
                TryITunesAsync(track, artist)
            };

            while (tasks.Length > 0)
            {
                var completed = await Task.WhenAny(tasks);
                var img = await completed;
                if (img != null)
                {
                    result = img;

                    if (completed == tasks[0])
                        Log.Debug("AlbumArt: Deezer won for \"{Track}\" by {Artist} in {Elapsed}ms", track, artist, sw.ElapsedMilliseconds);
                    else if (completed == tasks[1])
                        Log.Debug("AlbumArt: iTunes(artist,track) won for \"{Track}\" by {Artist} in {Elapsed}ms", track, artist, sw.ElapsedMilliseconds);
                    else
                        Log.Debug("AlbumArt: iTunes(track,artist) won for \"{Track}\" by {Artist} in {Elapsed}ms", track, artist, sw.ElapsedMilliseconds);

                    break;
                }
                tasks = tasks.Where(t => t != completed).ToArray();
            }

            if (tasks.Length == 0 && result == null)
            {
                Log.Debug("AlbumArt: All sources failed for \"{Track}\" by {Artist} after {Elapsed}ms", track, artist, sw.ElapsedMilliseconds);
            }

            if (result != null)
            {
                if (_cache.Count >= 100)
                {
                    var firstKey = _cache.Keys.FirstOrDefault();
                    if (firstKey != null)
                        _cache.TryRemove(firstKey, out _);
                }
                _cache.TryAdd(key, result);
                Log.Information("Album art fetched for \"{Track}\" by {Artist} in {Elapsed}ms", track, artist, sw.ElapsedMilliseconds);
                return result;
            }

            return null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Album art fetch error for \"{Track}\" by {Artist} after {Elapsed}ms", track, artist, sw.ElapsedMilliseconds);
            return null;
        }
        finally
        {
            sw.Stop();
            semaphore.Release();
        }
    }

    private async Task<BitmapImage?> TryDeezerAsync(string artist, string track)
    {
        try
        {
            var query = Uri.EscapeDataString($"artist:\"{artist}\" track:\"{track}\"");
            var url = $"https://api.deezer.com/search?q={query}&limit=1";
            var response = await _httpClient.GetStringAsync(url);
            var json = JObject.Parse(response);
            var data = json["data"] as JArray;
            if (data != null && data.Count > 0)
            {
                var coverUrl = data[0]?["album"]?["cover_medium"]?.ToString();
                if (!string.IsNullOrEmpty(coverUrl))
                {
                    return await DownloadBitmapAsync(coverUrl);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Deezer API failed");
        }
        return null;
    }

    private async Task<BitmapImage?> TryITunesAsync(string artist, string track)
    {
        try
        {
            var term = Uri.EscapeDataString($"{artist} {track}");
            var url = $"https://itunes.apple.com/search?term={term}&entity=song&limit=1";
            var response = await _httpClient.GetStringAsync(url);
            var json = JObject.Parse(response);
            var results = json["results"] as JArray;
            if (results != null && results.Count > 0)
            {
                var artworkUrl = results[0]?["artworkUrl100"]?.ToString();
                if (!string.IsNullOrEmpty(artworkUrl))
                {
                    artworkUrl = artworkUrl.Replace("100x100", "300x300");
                    return await DownloadBitmapAsync(artworkUrl);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "iTunes API failed");
        }
        return null;
    }

    private async Task<BitmapImage?> DownloadBitmapAsync(string url)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var bytes = await _httpClient.GetByteArrayAsync(url);
            Log.Debug("AlbumArt: Downloaded {Bytes} bytes from {Url} in {Elapsed}ms", bytes.Length, url, sw.ElapsedMilliseconds);
            var bitmap = new BitmapImage();
            using var ms = new MemoryStream(bytes);
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to download bitmap from {Url} after {Elapsed}ms", url, sw.ElapsedMilliseconds);
            return null;
        }
        finally
        {
            sw.Stop();
        }
    }

    private BitmapImage CreatePlaceholder()
    {
        try
        {
            var width = 56;
            var height = 56;
            var drawingVisual = new System.Windows.Media.DrawingVisual();
            using (var context = drawingVisual.RenderOpen())
            {
                var bgBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255));
                context.DrawEllipse(bgBrush, null, new System.Windows.Point(width / 2.0, height / 2.0), width / 2.0, height / 2.0);

                var fgBrush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 255, 255, 255));
                var fontSize = 28.0;
                var typeface = new System.Windows.Media.Typeface("Segoe UI");
                var text = new System.Windows.Media.FormattedText("♪",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Windows.FlowDirection.LeftToRight,
                    typeface, fontSize, fgBrush, 96.0);
                context.DrawText(text, new System.Windows.Point(
                    (width - text.Width) / 2.0,
                    (height - text.Height) / 2.0));
            }

            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96,
                System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(drawingVisual);

            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            ms.Position = 0;

            var result = new BitmapImage();
            result.BeginInit();
            result.CacheOption = BitmapCacheOption.OnLoad;
            result.StreamSource = ms;
            result.EndInit();
            result.Freeze();
            return result;
        }
        catch
        {
            var empty = new BitmapImage();
            empty.Freeze();
            return empty;
        }
    }

    public BitmapImage GetPlaceholder()
    {
        lock (_placeholderLock)
        {
            if (_placeholder != null) return _placeholder;
            _placeholder = CreatePlaceholder();
            return _placeholder;
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
