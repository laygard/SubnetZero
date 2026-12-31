using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Godot;
using SubnetZero.Core;

namespace SubnetZero.Game;

/// <summary>Structure and brightness of a broken place, see <see cref="HoleSurface"/>.</summary>
/// <param name="Surface">Red and green: which way it leans, blue: half of its brightness against the wall around it, alpha: how much is left of all that.</param>
/// <param name="Bare">Bare metal, or null if there is none. Red: brightness, alpha: where it is.</param>
/// <param name="Cells">So many pictures stand side by side and on top of each other, each with another hole.</param>
public sealed record HolePicture(ImageTexture Surface, ImageTexture? Bare, int Cells);

/// <summary>Calculates single bullet holes. All are made once and shared, better not on the main thread.</summary>
public static class HolePictures
{
    private const int Cells = 2;

    /// <summary>How a place from -1 to 1 looks.</summary>
    /// <param name="Tone">Brightness against the wall around it.</param>
    /// <param name="Height">0 at the old surface, negative below it. 1 is a fifth of the picture.</param>
    /// <param name="Metal">0 to 1, how much paint is gone.</param>
    private readonly record struct Spot(float Tone, float Height, float Metal = 0, float Shine = 0);

    private static readonly ConcurrentDictionary<SurfaceKind, HolePicture?> m_All = [];

    /// <summary>A bullet hole, or null for water, where there is none, and for glass, which has pictures of its own.</summary>
    public static HolePicture? Of(SurfaceKind kind) => m_All.GetOrAdd(kind, kind => kind switch
    {
        SurfaceKind.Concrete => Create(Stone, 101),
        SurfaceKind.Wood => Create(Wood, 201),
        SurfaceKind.Metal => Create(Sheet, 301, hasMetal: true),
        SurfaceKind.Tiles => Create(Tile, 401),
        SurfaceKind.Plastic => Create(Plastic, 501),
        SurfaceKind.Sand or SurfaceKind.Grass => Create(Earth, 601),
        _ => null,
    });

    /// <summary>How much larger the picture is than on sheet metal, where a bullet breaks nothing off.</summary>
    public static float SizeOf(SurfaceKind kind) => kind switch
    {
        SurfaceKind.Concrete or SurfaceKind.Sand or SurfaceKind.Grass or SurfaceKind.Glass => 1.7f,
        SurfaceKind.Tiles or SurfaceKind.Wood => 1.5f,
        _ => 1,
    };

    /// <summary>A flat shell of plaster or stone has jumped off around the small deep hole. The fresh break is brighter than the wall.</summary>
    private static Spot Stone(float x, float y, int seed)
    {
        float far = Mathf.Sqrt((x * x) + (y * y));
        float rough = BreakPictures.Fractal(x * 9, y * 9, seed + 2) - 0.5f;
        // Broken in a few large bites, and each of them has a ragged edge.
        float edge = 0.50f + (0.62f * (BreakPictures.Fractal(x * 1.9f, y * 1.9f, seed) - 0.5f)) + (0.20f * rough);
        float inside = edge - far;
        float hole = 0.17f + (0.10f * (BreakPictures.Fractal(x * 5, y * 5, seed + 3) - 0.5f));
        float grain = BreakPictures.Fractal(x * 22, y * 22, seed + 4);
        if (inside > 0)
        {
            // Two steps: a thin layer on top, and the bowl around the hole
            float step = Mathf.SmoothStep(0, 0.05f, inside), bowl = Mathf.SmoothStep(0.42f, 0.06f, far + (0.25f * rough));
            float tone = Mathf.Lerp(1.34f + (0.6f * (grain - 0.5f)), 0.72f + (0.6f * (grain - 0.5f)), bowl);
            float dark = Mathf.SmoothStep(hole + 0.05f, hole - 0.03f, far);
            return new Spot(Mathf.Lerp(tone, 0.07f, dark), (-0.16f * step) - (0.45f * bowl) - (0.5f * dark) + (0.10f * grain));
        }

        // Hairline cracks go on, and fine dust sticks to the wall.
        float crack = Crack(x, y, far, 5, seed + 5, 0.013f, 0.55f + (0.40f * BreakPictures.Fractal(x * 1.3f, y * 1.3f, seed + 6)));
        float dust = 0.10f * Mathf.SmoothStep(0.95f, 0.4f, far) * (0.5f + grain);
        return new Spot((1 + dust) * (1 - (0.55f * crack)), -0.08f * crack);
    }

    /// <summary>Stone or metal after many hits in one place, much larger than a single hole.</summary>
    internal static HolePicture CreateBroken(SurfaceKind kind) => kind == SurfaceKind.Metal ? Create(Battered, 801, hasMetal: true, cellSize: 256) : Create(Crushed, 701, cellSize: 256);

    /// <summary>A shallow bowl of broken stone. Its ground is rough and a little darker, because less light gets there.</summary>
    private static Spot Crushed(float x, float y, int seed)
    {
        float far = Mathf.Sqrt((x * x) + (y * y));
        float rough = BreakPictures.Fractal(x * 8, y * 8, seed + 1) - 0.5f;
        float inside = 0.60f + (0.95f * (BreakPictures.Fractal(x * 1.7f, y * 1.7f, seed) - 0.5f)) + (0.24f * rough) - far;
        if (inside > 0)
        {
            float grain = BreakPictures.Fractal(x * 26, y * 26, seed + 2), stones = Mathf.SmoothStep(0.52f, 0.60f, BreakPictures.Fractal(x * 9, y * 9, seed + 3));
            float bowl = Mathf.SmoothStep(0, 0.45f, inside);
            return new Spot(1.14f - (0.34f * bowl) + (0.55f * (grain - 0.5f)) + (0.14f * stones), (-0.12f * Mathf.SmoothStep(0, 0.03f, inside)) - (0.6f * bowl) + (0.13f * stones) + (0.10f * grain) + (0.3f * rough * bowl));
        }

        float crack = Crack(x, y, far, 6, seed + 4, 0.008f, 0.95f);
        return new Spot(1 - (0.6f * crack), -0.06f * crack);
    }

    /// <summary>Several dents in each other. The paint has come off in the deepest ones.</summary>
    private static Spot Battered(float x, float y, int seed)
    {
        float rough = BreakPictures.Fractal(x * 9, y * 9, seed) - 0.5f, large = BreakPictures.Fractal(x * 3, y * 3, seed + 1) - 0.5f;
        float depth = 0, nearest = 9;
        for (int i = 0; i < 7; i++)
        {
            (float turn, float away) = (Mathf.Tau * BreakPictures.Random(i, 1, seed), i == 0 ? 0 : 0.2f + (0.35f * BreakPictures.Random(i, 2, seed)));
            float far = Mathf.Sqrt(Mathf.Pow(x - (away * Mathf.Cos(turn)), 2) + Mathf.Pow(y - (away * Mathf.Sin(turn)), 2)) / (0.6f + (0.6f * BreakPictures.Random(i, 3, seed)));
            depth += Mathf.Pow(Mathf.SmoothStep(0.42f, 0.02f, far), 2) * 0.45f;
            nearest = Mathf.Min(nearest, far);
        }

        float metal = Mathf.SmoothStep(0.012f, -0.012f, nearest - 0.055f - (0.22f * large) - (0.17f * rough));
        float rim = Mathf.SmoothStep(0.10f, 0, nearest - 0.055f - (0.22f * large) - (0.17f * rough)) * (1 - metal);
        float scratch = BreakPictures.Fractal((x * 6) + (y * 60), (y * 9) - (x * 5), seed + 2);
        return new Spot(1 - (0.12f * Mathf.Min(depth, 1)) - (0.30f * rim), -depth - (0.03f * metal), metal, 0.10f + (0.24f * scratch));
    }

    /// <summary>Torn fibers along the grain, which runs across the picture.</summary>
    private static Spot Wood(float x, float y, int seed)
    {
        float fiber = BreakPictures.Fractal(x * 2.2f, y * 34, seed);
        float far = Mathf.Sqrt((x * x) + (y * y));
        float reach = 0.24f + (0.62f * BreakPictures.Fractal(3.7f + Mathf.Sign(x), y * 15, seed + 1));
        float torn = 1 - Mathf.Sqrt(Mathf.Pow(x / reach, 2) + Mathf.Pow(y / (0.24f + (0.10f * (BreakPictures.Fractal(x * 4, 1.5f, seed + 2) - 0.5f))), 2)) + (0.9f * (fiber - 0.5f) * Mathf.SmoothStep(1.5f, 0.9f, far / 0.6f));
        float hole = Mathf.SmoothStep(0.19f, 0.14f, far + (0.16f * (fiber - 0.5f)));
        float split = Mathf.Abs(y - (0.05f * (BreakPictures.Fractal(x * 3, 0.5f, seed + 3) - 0.5f))) < 0.012f && Mathf.Abs(x) < 0.45f + (0.45f * BreakPictures.Fractal(Mathf.Sign(x) * 4.4f, 2.1f, seed + 4)) ? 1 : 0;
        float fresh = Mathf.SmoothStep(0, 0.12f, torn);
        float tone = Mathf.Lerp(1, 1.6f + (1.0f * (fiber - 0.5f)), fresh) * (1 - (0.65f * split * (1 - hole)));
        return new Spot(Mathf.Lerp(tone, 0.05f, hole), (-0.22f * fresh) + (0.35f * fresh * (fiber - 0.5f)) - (0.7f * hole) - (0.15f * split));
    }

    /// <summary>A dent with a hole in it. The paint has chipped off around it, and the edge of the hole is bent inwards.</summary>
    private static Spot Sheet(float x, float y, int seed)
    {
        float far = Mathf.Sqrt((x * x) + (y * y));
        float rough = BreakPictures.Fractal(x * 7, y * 7, seed) - 0.5f;
        float large = BreakPictures.Fractal(x * 2.4f, y * 2.4f, seed + 1) - 0.5f;
        float hole = 0.185f + (0.07f * large) + (0.05f * rough);
        float chipped = 0.31f + (0.30f * large) + (0.17f * rough);
        float dent = Mathf.SmoothStep(0.88f, 0.12f, far + (0.15f * large));
        float inHole = Mathf.SmoothStep(hole + 0.02f, hole - 0.02f, far);
        float metal = Mathf.SmoothStep(chipped + 0.015f, chipped - 0.015f, far) * (1 - inHole);
        float scratch = BreakPictures.Fractal((x * 5) + (y * 31), (y * 5) - (x * 3), seed + 2);
        float lip = Mathf.SmoothStep(hole + 0.10f, hole, far);
        // Under the edge of the paint it is darker, there it starts to rust.
        float rim = Mathf.SmoothStep(chipped + 0.07f, chipped, far) * (1 - metal) * (1 - inHole);
        float tone = Mathf.Lerp(1 - (0.10f * dent) - (0.28f * rim), 1 - (0.5f * lip), metal);
        return new Spot(Mathf.Lerp(tone, 0.03f, inHole), (-0.62f * dent * dent) - (0.35f * lip) - (0.05f * metal), metal, 0.24f + (0.34f * scratch));
    }

    /// <summary>The glaze has jumped off in sharp pieces, long cracks run through the tile.</summary>
    private static Spot Tile(float x, float y, int seed)
    {
        float far = Mathf.Sqrt((x * x) + (y * y)), angle = Mathf.Atan2(y, x);
        const int corners = 8;
        float place = ((angle / Mathf.Tau) + 0.5f) * corners;
        int corner = (int)Mathf.Floor(place);
        float Reach(int number) => 0.22f + (0.26f * BreakPictures.Random(number % corners, 1, seed));
        float inside = Mathf.Lerp(Reach(corner), Reach(corner + 1), place - corner) - far;
        float grain = BreakPictures.Fractal(x * 20, y * 20, seed + 1);
        float hole = Mathf.SmoothStep(0.15f, 0.10f, far + (0.08f * (grain - 0.5f)));
        if (inside > 0)
        {
            return new Spot(Mathf.Lerp(0.62f + (0.35f * (grain - 0.5f)), 0.05f, hole), (-0.4f * Mathf.SmoothStep(0, 0.03f, inside)) - (0.6f * hole) + (0.08f * grain));
        }

        float crack = Crack(x, y, far, 7, seed + 2, 0.011f, 0.70f + (0.28f * BreakPictures.Fractal(x, y, seed + 3)));
        return new Spot(1 - (0.72f * crack), -0.1f * crack);
    }

    /// <summary>A round hole. The plastic around it is pale from bending and has torn a little.</summary>
    private static Spot Plastic(float x, float y, int seed)
    {
        float far = Mathf.Sqrt((x * x) + (y * y));
        float rough = BreakPictures.Fractal(x * 5, y * 5, seed) - 0.5f;
        float hole = Mathf.SmoothStep(0.25f, 0.21f, far + (0.09f * rough));
        float pale = Mathf.SmoothStep(0.62f, 0.24f, far + (0.3f * rough));
        float crack = Crack(x, y, far, 4, seed + 1, 0.016f, 0.55f);
        return new Spot(Mathf.Lerp((1 + (0.45f * pale)) * (1 - (0.7f * crack)), 0.04f, hole), (-0.3f * pale * pale) - (0.6f * hole) - (0.1f * crack));
    }

    /// <summary>Loose ground falls back, only a soft hollow with a low rim stays.</summary>
    private static Spot Earth(float x, float y, int seed)
    {
        float far = Mathf.Sqrt((x * x) + (y * y)) + (0.35f * (BreakPictures.Fractal(x * 2.6f, y * 2.6f, seed) - 0.5f));
        float grain = BreakPictures.Fractal(x * 19, y * 19, seed + 1);
        float hollow = Mathf.SmoothStep(0.52f, 0.08f, far), rim = Mathf.SmoothStep(0.36f, 0.56f, far) * Mathf.SmoothStep(0.86f, 0.60f, far);
        float share = Mathf.SmoothStep(0.9f, 0.6f, far);
        return new Spot(1 + (share * (0.45f * (grain - 0.5f))) + (0.10f * rim) - (0.58f * hollow), (-0.75f * hollow) + (0.22f * rim) + (0.16f * share * grain));
    }

    /// <summary>Cracks that run away from the middle and bend a little, 0 or up to 1 on one of them.</summary>
    private static float Crack(float x, float y, float far, int count, int seed, float width, float length)
    {
        float turn = ((Mathf.Atan2(y, x) / Mathf.Tau) + 0.5f) * count;
        float result = 0;
        for (int i = 0; i < count; i++)
        {
            float own = i + (0.8f * BreakPictures.Random(i, 3, seed)) + (0.5f * (BreakPictures.Fractal(far * 4, i * 7.3f, seed + 1) - 0.5f));
            float away = Mathf.Abs(Mathf.PosMod(turn - own + (count / 2f), count) - (count / 2f)) * Mathf.Tau / count * far;
            float end = length * (0.55f + (0.6f * BreakPictures.Random(i, 4, seed)));
            result = Mathf.Max(result, Mathf.SmoothStep(width * 1.6f, width * 0.4f, away) * Mathf.SmoothStep(end, end * 0.6f, far));
        }

        return result;
    }

    private static HolePicture Create(Func<float, float, int, Spot> paint, int seed, bool hasMetal = false, int cellSize = 160)
    {
        int size = cellSize * Cells;
        byte[] surface = new byte[size * size * 4], metal = new byte[size * size * 4];
        Parallel.For(0, Cells * Cells, cell =>
        {
            var spots = new Spot[cellSize * cellSize];
            for (int i = 0; i < spots.Length; i++)
            {
                (float x, float y) = (((i % cellSize) + 0.5f) / cellSize * 2 - 1, ((i / cellSize) + 0.5f) / cellSize * 2 - 1);
                Spot spot = paint(x, y, seed + (cell * 17));
                // Nothing may touch the edge of the picture, there it would be cut off.
                float free = Mathf.SmoothStep(0.97f, 0.86f, Mathf.Sqrt((x * x) + (y * y)));
                spots[i] = spot with { Tone = Mathf.Lerp(1, spot.Tone, free), Height = spot.Height * free, Metal = spot.Metal * free };
            }

            float At(int column, int row) => spots[(Math.Clamp(row, 0, cellSize - 1) * cellSize) + Math.Clamp(column, 0, cellSize - 1)].Height;
            for (int i = 0; i < spots.Length; i++)
            {
                (int column, int row) = (i % cellSize, i / cellSize);
                // A height of 1 is a fifth of the picture.
                float steep = cellSize * 0.2f / 2;
                Vector3 normal = new Vector3((At(column - 1, row) - At(column + 1, row)) * steep, (At(column, row + 1) - At(column, row - 1)) * steep, 1).Normalized();
                int at = ((((cell / Cells * cellSize) + row) * size) + (cell % Cells * cellSize) + column) * 4;
                (surface[at], surface[at + 1], surface[at + 2], surface[at + 3]) = Pack(normal, spots[i].Tone);
                (metal[at], metal[at + 1], metal[at + 2], metal[at + 3]) = (ToByte(spots[i].Shine), 0, 0, ToByte(spots[i].Metal));
            }
        });
        return new HolePicture(Finish(size, surface), hasMetal ? Finish(size, metal) : null, Cells);
    }

    internal static ImageTexture Finish(int size, byte[] data)
    {
        var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>As <see cref="HoleSurface"/> reads it.</summary>
    internal static (byte, byte, byte, byte) Pack(Vector3 normal, float tone) => ((byte)Mathf.RoundToInt(128 + (normal.X * 127)), (byte)Mathf.RoundToInt(128 + (normal.Y * 127)), (byte)Math.Clamp(Mathf.RoundToInt(tone * 128), 0, 255), 255);

    internal static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255), 0, 255);
}
