using System.IO;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;

namespace NotchWin.Services;

internal static class ImageUtil
{
    /// <param name="maxPixels">Larger images are scaled down while they are read, which saves time and memory.</param>
    public static async Task<BitmapImage?> LoadAsync(IRandomAccessStreamReference? reference, int maxPixels)
    {
        if (reference == null) return null;
        try
        {
            using var ras = await reference.OpenReadAsync();
            using var stream = ras.AsStreamForRead();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            return Decode(ms, maxPixels);
        }
        catch (Exception ex)
        {
            Log.Error("An image could not be loaded", ex);
            return null;
        }
    }

    internal static BitmapImage Decode(Stream image, int maxPixels)
    {
        image.Position = 0;
        var size = BitmapFrame.Create(image, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        // The shorter side decides: pictures that aren't square are cropped to a square when they are shown
        bool wide = size.PixelWidth > size.PixelHeight;
        int shorter = Math.Min(size.PixelWidth, size.PixelHeight);

        image.Position = 0;
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = image;
        if (shorter > maxPixels && wide) bmp.DecodePixelHeight = maxPixels;
        else if (shorter > maxPixels) bmp.DecodePixelWidth = maxPixels;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
