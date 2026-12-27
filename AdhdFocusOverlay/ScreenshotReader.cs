using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace AdhdFocusOverlay;

// Only called on an explicit paste, never from a clipboard listener.
internal static class ScreenshotReader
{
    internal static async Task<string> ReadAsync(BitmapSource source)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages()
            ?? throw new InvalidOperationException("Windows OCR nicht verfügbar");
        double longest = Math.Max(source.PixelWidth, source.PixelHeight);
        double scale = Math.Min(OcrEngine.MaxImageDimension / longest, longest < 1300 ? 2 : 1);
        BitmapSource bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        if (scale != 1)
            bitmap = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
        int stride = bitmap.PixelWidth * 4;
        byte[] pixels = new byte[bitmap.PixelHeight * stride];
        bitmap.CopyPixels(pixels, stride, 0);
        using var buffer = SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8,
            bitmap.PixelWidth, bitmap.PixelHeight, BitmapAlphaMode.Ignore);
        var result = await engine.RecognizeAsync(buffer);
        return string.Join(Environment.NewLine, result.Lines.Select(line => line.Text));
    }
}
