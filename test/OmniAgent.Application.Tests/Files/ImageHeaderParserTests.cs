using System;
using System.Buffers.Binary;
using System.Text;
using Shouldly;
using Xunit;

namespace OmniAgent.Files;

public class ImageHeaderParserTests
{
    [Fact]
    public void Should_Parse_Png()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreatePng(1920, 1080), out var extensions, out var width, out var height);

        result.ShouldBe(true);
        extensions.ShouldBe(["png"]);
        width.ShouldBe(1920);
        height.ShouldBe(1080);
    }

    [Fact]
    public void Should_Parse_Jpeg()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreateJpeg(800, 600), out var extensions, out var width, out var height);

        result.ShouldBe(true);
        extensions.ShouldContain("jpg");
        width.ShouldBe(800);
        height.ShouldBe(600);
    }

    [Fact]
    public void Should_Parse_Gif()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreateGif(320, 200), out _, out var width, out var height);

        result.ShouldBe(true);
        width.ShouldBe(320);
        height.ShouldBe(200);
    }

    [Fact]
    public void Should_Parse_Bmp_And_Top_Down_Bmp()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreateBmp(1024, 768), out _, out var width, out var height);

        result.ShouldBe(true);
        width.ShouldBe(1024);
        height.ShouldBe(768);

        var topDownResult = ImageHeaderParser.TryGetImageInfo(CreateBmp(1024, -768), out _, out var topDownWidth, out var topDownHeight);

        topDownResult.ShouldBe(true);
        topDownWidth.ShouldBe(1024);
        topDownHeight.ShouldBe(768);
    }

    [Fact]
    public void Should_Parse_WebP_Extended()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreateWebPvp8x(640, 480), out _, out var width, out var height);

        result.ShouldBe(true);
        width.ShouldBe(640);
        height.ShouldBe(480);
    }

    [Fact]
    public void Should_Parse_WebP_Lossless()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreateWebPvp8l(111, 222), out _, out var width, out var height);

        result.ShouldBe(true);
        width.ShouldBe(111);
        height.ShouldBe(222);
    }

    [Fact]
    public void Should_Parse_WebP_Lossy()
    {
        var result = ImageHeaderParser.TryGetImageInfo(CreateWebPvp8(333, 444), out _, out var width, out var height);

        result.ShouldBe(true);
        width.ShouldBe(333);
        height.ShouldBe(444);
    }

    [Fact]
    public void Should_Return_False_For_Invalid_Content()
    {
        ImageHeaderParser.TryGetImageInfo([], out _, out _, out _).ShouldBe(false);
        ImageHeaderParser.TryGetImageInfo([1, 2, 3], out _, out _, out _).ShouldBe(false);
        ImageHeaderParser.TryGetImageInfo(CreatePng(10, 10)[..10], out _, out _, out _).ShouldBe(false);
        ImageHeaderParser.TryGetImageInfo(CreatePng(0, 10), out _, out _, out _).ShouldBe(false);
        ImageHeaderParser.TryGetImageInfo([0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x0C], out _, out _, out _).ShouldBe(false);
    }

    private static byte[] CreatePng(int width, int height)
    {
        var bytes = new byte[24];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        WriteAscii(bytes, 12, "IHDR");
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16, 4), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20, 4), (uint)height);
        return bytes;
    }

    private static byte[] CreateJpeg(int width, int height)
    {
        var bytes = new byte[29];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        bytes[3] = 0xE0;
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(4, 2), 16);
        bytes[20] = 0xFF;
        bytes[21] = 0xC0;
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(22, 2), 17);
        bytes[24] = 8;
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(25, 2), (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(27, 2), (ushort)width);
        return bytes;
    }

    private static byte[] CreateGif(int width, int height)
    {
        var bytes = new byte[10];
        WriteAscii(bytes, 0, "GIF89a");
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6, 2), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8, 2), (ushort)height);
        return bytes;
    }

    private static byte[] CreateBmp(int width, int height)
    {
        var bytes = new byte[26];
        WriteAscii(bytes, 0, "BM");
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22, 4), height);
        return bytes;
    }

    private static byte[] CreateWebPvp8x(int width, int height)
    {
        var bytes = new byte[30];
        WriteAscii(bytes, 0, "RIFF");
        WriteAscii(bytes, 8, "WEBP");
        WriteAscii(bytes, 12, "VP8X");
        WriteLittleEndian24(bytes, 20, width - 1);
        WriteLittleEndian24(bytes, 24, height - 1);
        return bytes;
    }

    private static byte[] CreateWebPvp8l(int width, int height)
    {
        var bytes = new byte[25];
        WriteAscii(bytes, 0, "RIFF");
        WriteAscii(bytes, 8, "WEBP");
        WriteAscii(bytes, 12, "VP8L");
        bytes[20] = 0x2F;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(21, 4), (uint)((width - 1) | (height - 1) << 14));
        return bytes;
    }

    private static byte[] CreateWebPvp8(int width, int height)
    {
        var bytes = new byte[30];
        WriteAscii(bytes, 0, "RIFF");
        WriteAscii(bytes, 8, "WEBP");
        WriteAscii(bytes, 12, "VP8 ");
        bytes[23] = 0x9D;
        bytes[24] = 0x01;
        bytes[25] = 0x2A;
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(26, 2), (ushort)width);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(28, 2), (ushort)height);
        return bytes;
    }

    private static void WriteAscii(byte[] bytes, int offset, string value)
    {
        Encoding.ASCII.GetBytes(value).CopyTo(bytes, offset);
    }

    private static void WriteLittleEndian24(byte[] bytes, int offset, int value)
    {
        bytes[offset] = (byte)value;
        bytes[offset + 1] = (byte)(value >> 8);
        bytes[offset + 2] = (byte)(value >> 16);
    }
}