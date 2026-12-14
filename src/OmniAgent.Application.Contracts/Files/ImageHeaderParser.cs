using System;
using System.Buffers.Binary;

namespace OmniAgent.Files;

internal static class ImageHeaderParser
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static bool TryGetImageInfo(ReadOnlySpan<byte> content, out string[] extensions, out int width, out int height)
    {
        extensions = [];
        width = 0;
        height = 0;

        if (TryGetPngInfo(content, out width, out height))
        {
            extensions = ["png"];
            return true;
        }

        if (TryGetJpegInfo(content, out width, out height))
        {
            extensions = ["jpg", "jpeg", "jpe"];
            return true;
        }

        if (TryGetGifInfo(content, out width, out height))
        {
            extensions = ["gif"];
            return true;
        }

        if (TryGetBmpInfo(content, out width, out height))
        {
            extensions = ["bmp", "dib"];
            return true;
        }

        if (TryGetWebPInfo(content, out width, out height))
        {
            extensions = ["webp"];
            return true;
        }

        return false;
    }

    private static bool TryGetPngInfo(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (content.Length < 24)
        {
            return false;
        }

        if (!content[..8].SequenceEqual(PngSignature))
        {
            return false;
        }

        if (!content.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return false;
        }

        var pngWidth = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(16, 4));
        var pngHeight = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(20, 4));

        if (pngWidth == 0 || pngHeight == 0 || pngWidth > int.MaxValue || pngHeight > int.MaxValue)
        {
            return false;
        }

        width = (int)pngWidth;
        height = (int)pngHeight;
        return true;
    }

    private static bool TryGetJpegInfo(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (content.Length < 4 || content[0] != 0xFF || content[1] != 0xD8)
        {
            return false;
        }

        var position = 2;

        while (position + 1 < content.Length)
        {
            if (content[position] != 0xFF)
            {
                return false;
            }

            var marker = content[position + 1];

            if (marker == 0xFF)
            {
                position++;
                continue;
            }

            if (marker is (>= 0xD0 and <= 0xD9) or 0x01)
            {
                position += 2;
                continue;
            }

            if (marker == 0xDA)
            {
                return false;
            }

            if (position + 4 > content.Length)
            {
                return false;
            }

            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(content.Slice(position + 2, 2));

            if (segmentLength < 2)
            {
                return false;
            }

            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                if (position + 9 > content.Length)
                {
                    return false;
                }

                var jpegHeight = BinaryPrimitives.ReadUInt16BigEndian(content.Slice(position + 5, 2));
                var jpegWidth = BinaryPrimitives.ReadUInt16BigEndian(content.Slice(position + 7, 2));

                if (jpegWidth == 0 || jpegHeight == 0)
                {
                    return false;
                }

                width = jpegWidth;
                height = jpegHeight;
                return true;
            }

            position += 2 + segmentLength;
        }

        return false;
    }

    private static bool TryGetGifInfo(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (content.Length < 10)
        {
            return false;
        }

        if (!content.Slice(0, 4).SequenceEqual("GIF8"u8))
        {
            return false;
        }

        if (content[4] != (byte)'7' && content[4] != (byte)'9')
        {
            return false;
        }

        if (content[5] != (byte)'a')
        {
            return false;
        }

        var gifWidth = BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(6, 2));
        var gifHeight = BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(8, 2));

        if (gifWidth == 0 || gifHeight == 0)
        {
            return false;
        }

        width = gifWidth;
        height = gifHeight;
        return true;
    }

    private static bool TryGetBmpInfo(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (content.Length < 18)
        {
            return false;
        }

        if (!content.Slice(0, 2).SequenceEqual("BM"u8))
        {
            return false;
        }

        var dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(14, 4));

        if (dibHeaderSize >= 40)
        {
            if (content.Length < 26)
            {
                return false;
            }

            var bmpWidth = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(18, 4));
            var bmpHeight = BinaryPrimitives.ReadInt32LittleEndian(content.Slice(22, 4));

            if (bmpWidth <= 0 || bmpHeight == 0 || bmpHeight == int.MinValue)
            {
                return false;
            }

            width = bmpWidth;
            height = Math.Abs(bmpHeight);
            return true;
        }

        if (dibHeaderSize == 12)
        {
            if (content.Length < 22)
            {
                return false;
            }

            var bmpWidth = BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(18, 2));
            var bmpHeight = BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(20, 2));

            if (bmpWidth == 0 || bmpHeight == 0)
            {
                return false;
            }

            width = bmpWidth;
            height = bmpHeight;
            return true;
        }

        return false;
    }

    private static bool TryGetWebPInfo(ReadOnlySpan<byte> content, out int width, out int height)
    {
        width = 0;
        height = 0;

        if (content.Length < 12)
        {
            return false;
        }

        if (!content.Slice(0, 4).SequenceEqual("RIFF"u8) || !content.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return false;
        }

        if (content.Slice(12, 4).SequenceEqual("VP8X"u8))
        {
            if (content.Length < 30)
            {
                return false;
            }

            width = (content[20] | content[21] << 8 | content[22] << 16) + 1;
            height = (content[24] | content[25] << 8 | content[26] << 16) + 1;
            return true;
        }

        if (content.Slice(12, 4).SequenceEqual("VP8 "u8))
        {
            if (content.Length < 30)
            {
                return false;
            }

            if (content[23] != 0x9D || content[24] != 0x01 || content[25] != 0x2A)
            {
                return false;
            }

            var webPWidth = BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(26, 2)) & 0x3FFF;
            var webPHeight = BinaryPrimitives.ReadUInt16LittleEndian(content.Slice(28, 2)) & 0x3FFF;

            if (webPWidth == 0 || webPHeight == 0)
            {
                return false;
            }

            width = webPWidth;
            height = webPHeight;
            return true;
        }

        if (content.Slice(12, 4).SequenceEqual("VP8L"u8))
        {
            if (content.Length < 25)
            {
                return false;
            }

            if (content[20] != 0x2F)
            {
                return false;
            }

            var packed = BinaryPrimitives.ReadUInt32LittleEndian(content.Slice(21, 4));
            width = (int)(packed & 0x3FFF) + 1;
            height = (int)((packed >> 14) & 0x3FFF) + 1;
            return true;
        }

        return false;
    }
}