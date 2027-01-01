using System;

namespace SubnetZero.Core;

/// <summary>
/// Packs pictures for the graphics card: 4 x 4 points in 16 bytes, a quarter of the plain size. So a picture with twice the width and height needs no more
/// memory than before. Godot itself only does this in the editor, and packed files would be several times as large as the JPG.
/// </summary>
public static class PictureBlocks
{
    private const int Points = 16;

    /// <summary>Position of the 16 steps between both ends of a block in 64ths, as BC7 defines them.</summary>
    private static ReadOnlySpan<byte> Steps => [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    public static int SizeOf(int width, int height) => (width + 3) / 4 * ((height + 3) / 4) * Points;

    /// <summary>One size of a picture. The source has three bytes per point.</summary>
    /// <param name="twoChannels">BC5 with red and green only, as normals need it. Otherwise BC7 with full color.</param>
    public static void Pack(ReadOnlySpan<byte> rgb, int width, int height, Span<byte> target, bool twoChannels)
    {
        Span<byte> block = stackalloc byte[Points * 3];
        int at = 0;
        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4, at += Points)
            {
                for (int i = 0; i < Points; i++)
                {
                    // Sizes below four points repeat their last row and column.
                    int from = ((Math.Min(y + (i >> 2), height - 1) * width) + Math.Min(x + (i & 3), width - 1)) * 3;
                    rgb.Slice(from, 3).CopyTo(block[(i * 3)..]);
                }

                Span<byte> result = target.Slice(at, Points);
                if (twoChannels)
                {
                    PackChannel(block, 0, result[..8]);
                    PackChannel(block, 1, result[8..]);
                }
                else
                {
                    PackColor(block, result);
                }
            }
        }
    }

    /// <summary>BC7, mode 6: one line through the colors with 16 steps.</summary>
    private static void PackColor(ReadOnlySpan<byte> block, Span<byte> target)
    {
        float r = 0, g = 0, b = 0;
        for (int i = 0; i < block.Length; i += 3)
        {
            r += block[i];
            g += block[i + 1];
            b += block[i + 2];
        }

        r /= Points;
        g /= Points;
        b /= Points;
        float rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0;
        for (int i = 0; i < block.Length; i += 3)
        {
            float x = block[i] - r, y = block[i + 1] - g, z = block[i + 2] - b;
            rr += x * x;
            rg += x * y;
            rb += x * z;
            gg += y * y;
            gb += y * z;
            bb += z * z;
        }

        // The direction in which the colors differ most. It starts at the channel with the largest spread.
        (float ax, float ay, float az) = rr >= gg && rr >= bb ? (rr, rg, rb) : gg >= bb ? (rg, gg, gb) : (rb, gb, bb);
        for (int turn = 0; turn < 3; turn++)
        {
            (float x, float y, float z) = ((rr * ax) + (rg * ay) + (rb * az), (rg * ax) + (gg * ay) + (gb * az), (rb * ax) + (gb * ay) + (bb * az));
            float size = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
            if (size < 1e-6f)
            {
                break;
            }

            (ax, ay, az) = (x / size, y / size, z / size);
        }

        float length = MathF.Sqrt((ax * ax) + (ay * ay) + (az * az));
        if (length > 1e-6f)
        {
            (ax, ay, az) = (ax / length, ay / length, az / length);
        }

        float low = 0, high = 0;
        for (int i = 0; i < block.Length; i += 3)
        {
            float place = ((block[i] - r) * ax) + ((block[i + 1] - g) * ay) + ((block[i + 2] - b) * az);
            low = Math.Min(low, place);
            high = Math.Max(high, place);
        }

        int r0 = End(r + (ax * low)), g0 = End(g + (ay * low)), b0 = End(b + (az * low));
        int r1 = End(r + (ax * high)), g1 = End(g + (ay * high)), b1 = End(b + (az * high));

        // Measured along the rounded ends, which are not quite where they should be.
        float dx = (r1 - r0) * 2, dy = (g1 - g0) * 2, dz = (b1 - b0) * 2;
        float scale = (dx * dx) + (dy * dy) + (dz * dz);
        scale = scale > 0 ? 64 / scale : 0;
        ulong steps = 0;
        bool swap = false;
        for (int i = 0; i < Points; i++)
        {
            float place = (((block[i * 3] - (r0 * 2) - 1) * dx) + ((block[(i * 3) + 1] - (g0 * 2) - 1) * dy) + ((block[(i * 3) + 2] - (b0 * 2) - 1) * dz)) * scale;
            int step = Math.Clamp((int)((place * (15f / 64)) + 0.5f), 0, 15);
            if (step > 0 && Math.Abs(place - Steps[step - 1]) < Math.Abs(place - Steps[step]))
            {
                step--;
            }
            else if (step < 15 && Math.Abs(place - Steps[step + 1]) < Math.Abs(place - Steps[step]))
            {
                step++;
            }

            // The first point has only three bits: it has to lie in the first half.
            swap = i == 0 ? step > 7 : swap;
            step = swap ? 15 - step : step;
            steps |= (ulong)step << (i == 0 ? 0 : (i * 4) - 1);
        }

        if (swap)
        {
            (r0, g0, b0, r1, g1, b1) = (r1, g1, b1, r0, g0, b0);
        }

        // Seven bits for the mode and for every end, opaque, and the lowest bit of all ends is one.
        ulong first = 64ul | ((ulong)(uint)r0 << 7) | ((ulong)r1 << 14) | ((ulong)g0 << 21) | ((ulong)g1 << 28) | ((ulong)b0 << 35) | ((ulong)b1 << 42) | (127ul << 49) | (127ul << 56) | (1ul << 63);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(target, first);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(target[8..], 1ul | (steps << 1));
    }

    private static int End(float value) => Math.Clamp((int)((value - 1) * 0.5f + 0.5f), 0, 127);

    /// <summary>BC4: two ends and six steps between them for one channel.</summary>
    private static void PackChannel(ReadOnlySpan<byte> block, int channel, Span<byte> target)
    {
        int low = 255, high = 0;
        for (int i = channel; i < block.Length; i += 3)
        {
            low = Math.Min(low, block[i]);
            high = Math.Max(high, block[i]);
        }

        ulong bits = (uint)high | ((ulong)(uint)low << 8);
        int range = high - low;
        for (int i = 0; range > 0 && i < Points; i++)
        {
            // Counted from the high end: 0 is the high end itself, 1 the low one, 2 to 7 lie between.
            int step = (((high - block[(i * 3) + channel]) * 14) + range) / (range * 2);
            bits |= (step == 0 ? 0ul : step == 7 ? 1ul : (ulong)(uint)(step + 1)) << (16 + (i * 3));
        }

        System.Buffers.Binary.BinaryPrimitives.WriteUInt64LittleEndian(target, bits);
    }
}
