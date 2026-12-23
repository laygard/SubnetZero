using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace SubnetZero.ModApi;

/// <summary>A problem in a mod. The message is meant for the person who made or installed it.</summary>
public sealed class ModException(string message) : Exception(message);

/// <param name="Path">Relative to the mod folder, lower case, with forward slashes.</param>
public sealed record ModFile(string Path, long Size, string Sha256);

public enum ModOrigin
{
    /// <summary>Received from a server. Never contains code that runs here.</summary>
    Network,
    Folder,

    /// <summary>The separate folder for mods with C# code, filled by hand.</summary>
    CodeFolder,
}

/// <summary>The files of one mod, wherever they come from: a folder, or the cache after a download.</summary>
public sealed class ModSource(string id, IReadOnlyList<ModFile> files, Func<ModFile, string> locate, ModOrigin origin = ModOrigin.Network)
{
    private readonly Dictionary<string, ModFile> m_ByPath = files.ToDictionary(file => file.Path);

    /// <summary>Folder or mod name, for error messages.</summary>
    public string Id { get; } = id;

    public IReadOnlyList<ModFile> Files { get; } = files;
    public ModOrigin Origin { get; } = origin;

    public bool Contains(string path) => m_ByPath.ContainsKey(path);

    /// <summary>Real location on this computer.</summary>
    public string Locate(string path) => m_ByPath.TryGetValue(path, out ModFile? file)
        ? locate(file) : throw new ModException($"{Id}: the file '{path}' is missing");

    public string ReadText(string path) => File.ReadAllText(Locate(path)).Replace("\r\n", "\n");

    public static ModSource FromFolder(string folder, ModOrigin origin = ModOrigin.Folder)
    {
        string root = Path.GetFullPath(folder);
        string name = Path.GetFileName(root);
        var files = new List<ModFile>();
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string path = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (path.Split('/').Any(part => part.StartsWith('.')) || path.EndsWith(".import", StringComparison.Ordinal))
            {
                continue;
            }

            ModFileRules.CheckLocal(name, path);
            using FileStream stream = File.OpenRead(file);
            files.Add(new ModFile(path, stream.Length, Convert.ToHexString(SHA256.HashData(stream))));
        }

        return new ModSource(name, files, file => Path.Combine(root, file.Path), origin);
    }
}

/// <summary>What a mod may contain. The strict part applies to everything that comes over the network.</summary>
public static class ModFileRules
{
    public const long MaxFileSize = 256L << 20;
    public const long MaxTotalSize = 2L << 30;
    public const int MaxFiles = 10000;
    public const int MaxPictureSize = 8192;

    /// <summary>
    /// Only neutral data formats. Godot scenes and resources can contain code, and libraries are code,
    /// so neither may ever be transferred. Scripts stay on the server because only the server runs them.
    /// </summary>
    private static readonly string[] m_Transferable = [".json", ".glb", ".png", ".jpg", ".ktx2", ".ogg", ".wav", ".txt", ".md"];

    private static readonly string[] m_LocalOnly = [".lua", ".dll"];

    private static readonly string[] m_ReservedNames =
    [
        "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9",
    ];

    public static bool IsTransferable(string path) => m_Transferable.Contains(Path.GetExtension(path));

    public static bool IsValidId(string id) => id.Length is > 1 and <= 40
        && id.All(letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter is '-' or '_') && char.IsAsciiLetterLower(id[0]);

    /// <summary>Plain relative paths only. Windows, Linux and macOS must all accept them.</summary>
    public static bool IsSafePath(string path) => path.Length is > 0 and <= 160 && path.Split('/').All(part =>
        part.Length > 0 && part[0] != '.' && part[^1] != '.'
        && part.All(letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter is '-' or '_' or '.')
        && !m_ReservedNames.Contains(part.Split('.')[0]));

    internal static void CheckLocal(string mod, string path)
    {
        if (!IsSafePath(path))
        {
            throw new ModException($"{mod}: '{path}' is not allowed as a file name. Use only a-z, 0-9, '-', '_' and '.', all in lower case.");
        }

        if (!IsTransferable(path) && !m_LocalOnly.Contains(Path.GetExtension(path)))
        {
            throw new ModException($"{mod}: files like '{path}' are not supported. Allowed: {string.Join(", ", m_Transferable.Concat(m_LocalOnly))}");
        }
    }

    /// <summary>
    /// Looks into models and pictures before the engine opens them: no references to other files,
    /// no pictures that would fill the memory. Returns the reason for a refusal, or null.
    /// </summary>
    public static string? CheckContent(string path, string file)
    {
        using FileStream stream = File.OpenRead(file);
        switch (Path.GetExtension(path))
        {
            case ".glb":
                return CheckModel(stream);
            case ".png":
                byte[] header = new byte[24];
                return stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length
                    && header.AsSpan(0, 8).SequenceEqual<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
                    && BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(16)) is > 0 and <= MaxPictureSize
                    && BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(20)) is > 0 and <= MaxPictureSize ? null : "no usable PNG picture";
            default:
                return null;
        }
    }

    private static string? CheckModel(Stream stream)
    {
        const string invalid = "no usable glTF model";
        byte[] header = new byte[20];
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length
            || BinaryPrimitives.ReadUInt32LittleEndian(header) != 0x46546C67
            || BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)) != 2
            || BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(16)) != 0x4E4F534A)
        {
            return invalid;
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
        if (length > 32 << 20 || length > stream.Length - header.Length)
        {
            return invalid;
        }

        byte[] json = new byte[length];
        stream.ReadExactly(json);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            foreach (string list in (string[])["buffers", "images"])
            {
                if (document.RootElement.TryGetProperty(list, out JsonElement entries)
                    && entries.EnumerateArray().Any(entry => entry.TryGetProperty("uri", out _)))
                {
                    return "models must contain all their data and must not refer to other files";
                }
            }

            return null;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return invalid;
        }
    }

    /// <summary>Checks a file list received from a server. Returns the reason for a refusal, or null.</summary>
    public static string? CheckRemote(IReadOnlyList<(string Mod, ModFile File)> files)
    {
        if (files.Count > MaxFiles)
        {
            return "too many files";
        }

        long total = 0;
        foreach ((string mod, ModFile file) in files)
        {
            if (!IsValidId(mod) || !IsSafePath(file.Path) || !IsTransferable(file.Path))
            {
                return $"forbidden file '{file.Path}'";
            }

            if (file.Size is < 0 or > MaxFileSize || (total += file.Size) > MaxTotalSize)
            {
                return "too large";
            }

            if (file.Sha256.Length != 64 || !file.Sha256.All(char.IsAsciiHexDigitUpper))
            {
                return "invalid checksum";
            }
        }

        return null;
    }
}
