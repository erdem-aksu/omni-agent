using System.IO;
using ImageMagick;

namespace OmniAgent.Files;

internal static class ImageResizer
{
    public static byte[] ResizeToWebp(byte[] content, int width, int height)
    {
        using var image = new MagickImage(content);

        if (width > 0 && height > 0)
        {
            image.Resize(new MagickGeometry((uint)width, (uint)height) { FillArea = true });
            image.Crop((uint)width, (uint)height, Gravity.Center);
        }
        else if (width > 0)
        {
            image.Resize(new MagickGeometry((uint)width, 0));
        }
        else if (height > 0)
        {
            image.Resize(new MagickGeometry(0, (uint)height));
        }

        image.Format = MagickFormat.WebP;

        using var outputStream = new MemoryStream();
        image.Write(outputStream);
        return outputStream.ToArray();
    }
}