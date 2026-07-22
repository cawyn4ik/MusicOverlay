using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Serilog;

namespace MusicOverlay.Services;

public class ColorExtractorService
{
    private readonly Dictionary<string, (Color dominant, Color text)> _cache = new();

    public (Color dominant, Color text) ExtractColors(BitmapImage? bitmap)
    {
        if (bitmap == null)
            return (Color.FromRgb(30, 30, 30), Colors.White);

        try
        {
            var key = bitmap.UriSource?.ToString() ?? bitmap.GetHashCode().ToString();
            if (_cache.TryGetValue(key, out var cached))
            {
                Log.Debug("ColorExtractor: Cache hit for {Key} -> ({Cached})", key, cached.dominant);
                return cached;
            }

            Log.Debug("ColorExtractor: Cache miss for {Key}, extracting...", key);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var dominantColor = ExtractDominantColor(bitmap);
            var textColor = CalculateTextColor(dominantColor);
            sw.Stop();

            _cache[key] = (dominantColor, textColor);
            Log.Debug("ColorExtractor: Extracted dominant={Dom} text={Text} in {Elapsed:f1}ms", dominantColor, textColor, sw.Elapsed.TotalMilliseconds);
            return (dominantColor, textColor);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "ColorExtractor: Failed to extract colors from bitmap");
            return (Color.FromRgb(30, 30, 30), Colors.White);
        }
    }

    private Color ExtractDominantColor(BitmapImage bitmap)
    {
        var scaledBitmap = new TransformedBitmap(bitmap, new ScaleTransform(
            8.0 / bitmap.PixelWidth,
            8.0 / bitmap.PixelHeight));

        var stride = 8 * 4;
        var pixels = new byte[8 * 8 * 4];
        scaledBitmap.CopyPixels(pixels, stride, 0);

        double totalR = 0, totalG = 0, totalB = 0;
        int count = 0;

        for (int i = 0; i < pixels.Length; i += 4)
        {
            totalB += pixels[i];
            totalG += pixels[i + 1];
            totalR += pixels[i + 2];
            count++;
        }

        return Color.FromRgb(
            (byte)(totalR / count),
            (byte)(totalG / count),
            (byte)(totalB / count));
    }

    private Color CalculateTextColor(Color backgroundColor)
    {
        var luminance = 0.299 * backgroundColor.R + 0.587 * backgroundColor.G + 0.114 * backgroundColor.B;
        return luminance > 128 ? Colors.Black : Colors.White;
    }
}
