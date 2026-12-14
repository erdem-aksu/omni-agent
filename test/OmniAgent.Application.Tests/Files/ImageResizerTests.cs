using System;
using System.IO;
using System.Text;
using ImageMagick;
using Shouldly;
using Xunit;

namespace OmniAgent.Files;

public class ImageResizerTests
{
    [Fact]
    public void Should_Center_Crop_And_Convert_To_WebP()
    {
        var webp = ImageResizer.ResizeToWebp(CreatePng(640, 480), 320, 180);

        using var image = new MagickImage(webp);
        image.Width.ShouldBe(320u);
        image.Height.ShouldBe(180u);
        image.Format.ShouldBe(MagickFormat.WebP);
        Encoding.ASCII.GetString(webp, 8, 4).ShouldBe("WEBP");
    }

    [Fact]
    public void Should_Resize_By_Width_Preserving_Aspect_Ratio()
    {
        var webp = ImageResizer.ResizeToWebp(CreatePng(640, 480), 320, 0);

        using var image = new MagickImage(webp);
        image.Width.ShouldBe(320u);
        image.Height.ShouldBe(240u);
    }

    [Fact]
    public void Should_Convert_To_WebP_Without_Resize()
    {
        var webp = ImageResizer.ResizeToWebp(CreatePng(640, 480), 0, 0);

        using var image = new MagickImage(webp);
        image.Width.ShouldBe(640u);
        image.Height.ShouldBe(480u);
        image.Format.ShouldBe(MagickFormat.WebP);
    }

    [Fact]
    public void Should_Throw_For_Invalid_Image()
    {
        Should.Throw<Exception>(() => ImageResizer.ResizeToWebp([1, 2, 3], 320, 180));
    }

    private static byte[] CreatePng(int width, int height)
    {
        using var image = new MagickImage(MagickColors.SteelBlue, (uint)width, (uint)height);
        image.Format = MagickFormat.Png;

        using var outputStream = new MemoryStream();
        image.Write(outputStream);
        return outputStream.ToArray();
    }
}