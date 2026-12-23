using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SubnetZero.ModApi;

namespace SubnetZero.Net;

/// <summary>A C# library every player needs. Only its description is sent, never the library.</summary>
internal sealed record TransferLibrary(string Sha256);

/// <summary>One mod in the list a server sends.</summary>
/// <param name="Blocks">Checksums of the blocks of every file that is larger than one block, by the checksum of the file.</param>
internal sealed record TransferMod(string Id, string Version, IReadOnlyList<ModFile> Files, IReadOnlyDictionary<string, IReadOnlyList<string>> Blocks, TransferLibrary? Library = null)
{
    /// <summary>Short name of exactly these files, for the server list.</summary>
    public static ulong ShortHash(string id, IEnumerable<ModFile> files) => BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(
        id + "\n" + string.Join('\n', files.OrderBy(file => file.Path, StringComparer.Ordinal).Select(file => $"{file.Path} {file.Sha256}")))));
}

/// <param name="Sha256">Checksum of this block alone. It always comes from the host, so it does not matter who sends the block.</param>
internal sealed record Block(int Number, string Mod, ModFile File, long Offset, int Size, string Sha256);

/// <summary>All files of a server cut into numbered blocks. Host and clients build the same numbers from the same list.</summary>
internal sealed class BlockPlan
{
    public const int BlockSize = 1 << 20;

    private BlockPlan(IReadOnlyList<TransferMod> mods, List<Block> blocks)
    {
        Mods = mods;
        Blocks = blocks;
        Files = blocks.GroupBy(block => block.File.Sha256).ToDictionary(group => group.Key, group => (IReadOnlyList<Block>)group.ToList());
        ByHash = blocks.GroupBy(block => block.Sha256).ToDictionary(group => group.Key, group => group.First());
    }

    public IReadOnlyList<TransferMod> Mods { get; }
    public IReadOnlyList<Block> Blocks { get; }

    /// <summary>The blocks of each file, by its checksum. The same file in two mods counts once.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<Block>> Files { get; }

    public IReadOnlyDictionary<string, Block> ByHash { get; }

    /// <summary>Host side: reads the large files once to get the checksums of their blocks.</summary>
    public static BlockPlan Create(ModContent content)
    {
        var known = new Dictionary<string, IReadOnlyList<string>>();
        ILookup<string, ModFile> files = content.TransferableFiles().ToLookup(entry => entry.Mod, entry => entry.File);
        return Build(content.Mods.Select(mod =>
        {
            var blocks = new Dictionary<string, IReadOnlyList<string>>();
            foreach (ModFile file in files[mod.Id].Where(file => file.Size > BlockSize))
            {
                if (!known.TryGetValue(file.Sha256, out IReadOnlyList<string>? hashes))
                {
                    known[file.Sha256] = hashes = HashBlocks(content.Locate($"{mod.Id}:{file.Path}"));
                }

                blocks[file.Sha256] = hashes;
            }

            CSharpMod? library = content.CSharpMods.FirstOrDefault(library => library.ModId == mod.Id && library.Side == CSharpSide.Both);
            return new TransferMod(mod.Id, mod.Version, files[mod.Id].ToList(), blocks, library is null ? null : new TransferLibrary(library.Sha256));
        }).ToList());
    }

    /// <exception cref="ModException">The checksums of the blocks do not fit the files.</exception>
    public static BlockPlan Build(IReadOnlyList<TransferMod> mods)
    {
        var blocks = new List<Block>();
        var seen = new HashSet<string>();
        foreach (TransferMod mod in mods)
        {
            foreach (ModFile file in mod.Files.Where(file => seen.Add(file.Sha256)))
            {
                int count = Math.Max(1, (int)((file.Size + BlockSize - 1) / BlockSize));
                IReadOnlyList<string> hashes = count == 1 ? [file.Sha256] : mod.Blocks.GetValueOrDefault(file.Sha256) ?? [];
                if (hashes.Count != count || hashes.Any(hash => hash is null || hash.Length != 64 || !hash.All(char.IsAsciiHexDigitUpper)))
                {
                    throw new ModException($"{mod.Id}: the list of blocks for '{file.Path}' is invalid");
                }

                for (int i = 0; i < count; i++)
                {
                    long offset = (long)i * BlockSize;
                    blocks.Add(new Block(blocks.Count, mod.Id, file, offset, (int)Math.Min(BlockSize, file.Size - offset), hashes[i]));
                }
            }
        }

        return new BlockPlan(mods, blocks);
    }

    private static List<string> HashBlocks(string path)
    {
        var hashes = new List<string>();
        byte[] buffer = new byte[BlockSize];
        using FileStream stream = File.OpenRead(path);
        for (int size; (size = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false)) > 0;)
        {
            hashes.Add(Convert.ToHexString(SHA256.HashData(buffer.AsSpan(0, size))));
        }

        return hashes;
    }
}
