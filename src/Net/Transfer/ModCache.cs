using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>
/// Files received from servers, stored by checksum. Installed mods are used as well, so nothing is loaded twice.
/// Downloaded mods are only ever active on the server they came from.
/// </summary>
public sealed class ModCache
{
    private const long Megabyte = 1 << 20;

    private readonly Lock m_Lock = new();
    private readonly string m_Folder;
    private readonly Dictionary<string, string> m_Installed = [];
    private readonly HashSet<ulong> m_InstalledMods = [];
    private readonly HashSet<string> m_Verified = [];
    private ModContent? m_Last;

    /// <param name="installed">Content that is already loaded, usually the installed mods.</param>
    public ModCache(string folder, ModContent? installed)
    {
        m_Folder = folder;
        m_Last = installed;
        if (installed is not null)
        {
            IReadOnlyList<(string Mod, ModFile File)> files = installed.TransferableFiles();
            foreach ((string mod, ModFile file) in files)
            {
                m_Installed[file.Sha256] = installed.Locate($"{mod}:{file.Path}");
            }

            m_InstalledMods = files.GroupBy(entry => entry.Mod, entry => entry.File).Select(mod => TransferMod.ShortHash(mod.Key, mod)).ToHashSet();
        }
    }

    /// <summary>What has not been used for the longest time goes first when there is more. 0 for no limit.</summary>
    public int MaxMegabytes { get; set; } = 4096;

    /// <summary>Mods of a server may not be larger than this together.</summary>
    public int MaxDownloadMegabytes { get; set; } = 1024;

    /// <summary>C# libraries on this computer the player has agreed to, by checksum.</summary>
    public IReadOnlyDictionary<string, CSharpMod> Libraries { get; set; } = new Dictionary<string, CSharpMod>();

    /// <summary>All files that are stored right now.</summary>
    public long SizeInBytes => StoredFiles().Sum(file => file.Length);

    /// <summary>Whether joining a server with exactly this mod would load nothing for it.</summary>
    public bool HasMod(ulong shortHash)
    {
        if (m_InstalledMods.Contains(shortHash))
        {
            return true;
        }

        try
        {
            string note = NoteOf(shortHash);
            return File.Exists(note) && File.ReadLines(note).All(hash => hash.Length == 64 && (File.Exists(PathOf(hash)) || m_Installed.ContainsKey(hash)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal ModContent? Find(string hash)
    {
        lock (m_Lock)
        {
            return m_Last?.Hash == hash ? m_Last : null;
        }
    }

    internal string? Locate(ModFile file)
    {
        string cached = PathOf(file.Sha256);
        lock (m_Lock)
        {
            if (m_Verified.Contains(file.Sha256))
            {
                return cached;
            }

            if (m_Installed.TryGetValue(file.Sha256, out string? installed))
            {
                return installed;
            }
        }

        if (!File.Exists(cached) || new FileInfo(cached).Length != file.Size)
        {
            return null;
        }

        using (FileStream stream = File.OpenRead(cached))
        {
            if (Convert.ToHexString(SHA256.HashData(stream)) != file.Sha256)
            {
                return null;
            }
        }

        MarkVerified(file.Sha256);
        return cached;
    }

    internal void MarkVerified(string sha256)
    {
        lock (m_Lock)
        {
            m_Verified.Add(sha256);
        }
    }

    /// <summary>Only the checksum is part of the name, so a server cannot influence where files are written.</summary>
    internal string PathOf(string sha256) => Path.Combine(m_Folder, sha256[..2], sha256);

    internal ModContent Load(IReadOnlyList<TransferMod> mods)
    {
        // Checked at every start and not only after the transfer: the same file could be used under another name.
        foreach ((string mod, ModFile file) in mods.SelectMany(mod => mod.Files.Select(file => (mod.Id, file))))
        {
            if (Locate(file) is string path && ModFileRules.CheckContent(file.Path, path) is string problem)
            {
                throw new ModException($"{mod}: '{file.Path}' was refused: {problem}");
            }
        }

        ModContent content = ModContent.Load(mods.Select(mod => new ModSource(
            mod.Id, mod.Files, file => Locate(file) ?? throw new ModException($"{mod.Id}: '{file.Path}' is missing"))));
        lock (m_Lock)
        {
            m_Last = content;
        }

        Remember(mods);
        CleanUp(mods.SelectMany(mod => mod.Files).Select(file => file.Sha256).ToHashSet());
        return content;
    }

    /// <summary>Notes which files belong together and that they were used today.</summary>
    private void Remember(IReadOnlyList<TransferMod> mods)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(m_Folder, "mods"));
            DateTime now = DateTime.UtcNow;
            foreach (TransferMod mod in mods)
            {
                File.WriteAllLines(NoteOf(TransferMod.ShortHash(mod.Id, mod.Files)), mod.Files.Select(file => file.Sha256));
                foreach (string path in mod.Files.Select(file => PathOf(file.Sha256)).Where(File.Exists))
                {
                    File.SetLastWriteTimeUtc(path, now);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Only makes the server list less exact.
        }
    }

    /// <summary>Deletes the oldest files until the rest fits, but never what is needed right now.</summary>
    private void CleanUp(HashSet<string> needed)
    {
        if (MaxMegabytes <= 0)
        {
            return;
        }

        List<FileInfo> files = StoredFiles().OrderBy(file => file.LastWriteTimeUtc).ToList();
        long size = files.Sum(file => file.Length);
        foreach (FileInfo file in files.Where(file => !needed.Contains(file.Name.Split('.')[0])))
        {
            if (size <= MaxMegabytes * Megabyte)
            {
                return;
            }

            try
            {
                size -= file.Length;
                lock (m_Lock)
                {
                    m_Verified.Remove(file.Name);
                }

                file.Delete();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // In use by a second game on this computer.
            }
        }
    }

    private IEnumerable<FileInfo> StoredFiles()
    {
        var root = new DirectoryInfo(m_Folder);
        return root.Exists ? root.EnumerateDirectories("??").SelectMany(folder => folder.EnumerateFiles()) : [];
    }

    private string NoteOf(ulong shortHash) => Path.Combine(m_Folder, "mods", $"{shortHash:x16}");
}
