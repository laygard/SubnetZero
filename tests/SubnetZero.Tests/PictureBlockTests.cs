using System;
using System.Buffers.Binary;
using SubnetZero.Core;

namespace SubnetZero.Tests;

/// <summary>Pictures of weapons are packed while the game runs. They have to look the same afterwards.</summary>
internal static class PictureBlockTests
{
    private static readonly byte[] m_Steps = [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    /// <summary>Dark metal with bright scratches, a slow gradient and some noise.</summary>
    private static byte[] Picture(int width, int height)
    {
        var random = new Random(5);
        byte[] rgb = new byte[width * height * 3];
        for (int i = 0; i < width * height; i++)
        {
            int x = i % width, y = i / width;
            int light = (x + (y * 3)) % 41 == 0 ? 170 : 40 + (x / 4) + random.Next(6);
            (rgb[i * 3], rgb[(i * 3) + 1], rgb[(i * 3) + 2]) = ((byte)light, (byte)(light + (y / 8)), (byte)(light * 0.9f));
        }

        return rgb;
    }

    /// <summary>The game packs a picture on several threads, each of them some lines of it.</summary>
    [Test]
    public static void PartsGiveTheSameAsTheWholePicture()
    {
        const int width = 64, height = 90, band = 16;
        byte[] rgb = Picture(width, height), whole = new byte[PictureBlocks.SizeOf(width, height)], parts = new byte[whole.Length];
        foreach (bool twoChannels in new[] { false, true })
        {
            PictureBlocks.Pack(rgb, width, height, whole, twoChannels);
            for (int y = 0, at = 0; y < height; y += band)
            {
                int high = Math.Min(band, height - y);
                PictureBlocks.Pack(rgb.AsSpan(y * width * 3, high * width * 3), width, high, parts.AsSpan(at), twoChannels);
                at += PictureBlocks.SizeOf(width, high);
            }

            Check.That(whole.AsSpan().SequenceEqual(parts), twoChannels ? "normals" : "colors");
        }
    }

    [Test]
    public static void ColorsStayTheSame()
    {
        const int size = 64;
        byte[] rgb = Picture(size, size), packed = new byte[PictureBlocks.SizeOf(size, size)];
        PictureBlocks.Pack(rgb, size, size, packed, twoChannels: false);
        double sum = 0;
        for (int block = 0; block < packed.Length / 16; block++)
        {
            ulong first = BinaryPrimitives.ReadUInt64LittleEndian(packed.AsSpan(block * 16)), second = BinaryPrimitives.ReadUInt64LittleEndian(packed.AsSpan((block * 16) + 8));
            Check.That((first & 127) == 64, "mode 6");
            for (int i = 0; i < 16; i++)
            {
                int step = i == 0 ? (int)(second >> 1) & 7 : (int)(second >> (i * 4)) & 15;
                for (int channel = 0; channel < 4; channel++)
                {
                    int a = ((int)(first >> (7 + (channel * 14))) & 127) * 2 + (int)(first >> 63), b = ((int)(first >> (14 + (channel * 14))) & 127) * 2 + (int)(second & 1);
                    int value = ((a * (64 - m_Steps[step])) + (b * m_Steps[step]) + 32) >> 6;
                    int at = ((((block / 16 * 4) + (i / 4)) * size) + (block % 16 * 4) + (i % 4)) * 3;
                    double off = value - (channel == 3 ? 255 : rgb[at + channel]);
                    sum += channel == 3 ? 0 : off * off;
                    Check.That(channel < 3 || off == 0, "opaque");
                }
            }
        }

        double error = Math.Sqrt(sum / rgb.Length);
        Check.That(error < 2, $"colors are off by {error:0.00} of 255");
    }

    [Test]
    public static void NormalsStayTheSame()
    {
        const int size = 32;
        byte[] rgb = Picture(size, size), packed = new byte[PictureBlocks.SizeOf(size, size)];
        PictureBlocks.Pack(rgb, size, size, packed, twoChannels: true);
        double worst = 0;
        for (int half = 0; half < packed.Length / 8; half++)
        {
            ulong bits = BinaryPrimitives.ReadUInt64LittleEndian(packed.AsSpan(half * 8));
            int block = half / 2, channel = half % 2, high = (int)bits & 255, low = (int)(bits >> 8) & 255;
            for (int i = 0; i < 16; i++)
            {
                int code = (int)(bits >> (16 + (i * 3))) & 7;
                double value = code == 0 || high == low ? high : code == 1 ? low : (((8 - code) * high) + ((code - 1) * low)) / 7.0;
                int at = ((((block / 8 * 4) + (i / 4)) * size) + (block % 8 * 4) + (i % 4)) * 3;
                worst = Math.Max(worst, Math.Abs(value - rgb[at + channel]) / Math.Max(1, (high - low) / 14.0));
            }
        }

        Check.That(worst < 1.1, $"a normal is off by {worst:0.00} half steps");
    }

    [Test]
    public static void SmallSizesHaveWholeBlocks()
    {
        Check.That(PictureBlocks.SizeOf(1, 1) == 16 && PictureBlocks.SizeOf(5, 4) == 32 && PictureBlocks.SizeOf(4096, 4096) == 1 << 24, "size");
        byte[] packed = new byte[16];
        PictureBlocks.Pack([10, 200, 30], 1, 1, packed, twoChannels: true);
        Check.That(packed[0] == 10 && packed[1] == 10 && packed[8] == 200, "one point");
    }
}
