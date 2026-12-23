using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

/// <summary>Writes small mods into a temporary folder.</summary>
internal sealed class TestMods : IDisposable
{
    private readonly string m_Folder = Directory.CreateTempSubdirectory("subnetzero-mods-").FullName;

    public TestMods Add(string id, params (string Path, string Text)[] files) => AddWith(id, [], files);

    public TestMods AddWith(string id, string[] dependencies, params (string Path, string Text)[] files)
    {
        Write($"{id}/mod.json", JsonSerializer.Serialize(new { id, version = "1.0.0", apiVersion = "1", nameKey = $"mod.{id}.name", dependencies }));
        foreach ((string path, string text) in files)
        {
            Write($"{id}/{path}", text);
        }

        return this;
    }

    public string Write(string path, string text)
    {
        string file = Path.Combine(m_Folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        return file;
    }

    /// <summary>Something large that cannot be compressed and is the same every time.</summary>
    public TestMods AddLarge(string id, int megabytes, int seed = 1)
    {
        Add(id);
        string file = Path.Combine(m_Folder, id, "assets", "large.ogg");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var random = new Random(seed);
        byte[] block = new byte[1 << 20];
        using FileStream stream = File.Create(file);
        for (int i = 0; i < megabytes; i++)
        {
            random.NextBytes(block);
            stream.Write(block);
        }

        return this;
    }

    /// <summary>Loads the base game together with the given mods.</summary>
    public ModContent Load(params IEnumerable<string> mods) => ModContent.LoadFolders([TestMatch.ModsFolder, m_Folder], mods);

    public void Dispose() => Directory.Delete(m_Folder, recursive: true);

    /// <summary>The base game with one script on top.</summary>
    public static ModContent Script(string source)
    {
        using var mods = new TestMods();
        // Scripts are read while loading, so the folder is not needed any more.
        return mods.Add("test", ("scripts/main.lua", source)).Load("test");
    }
}
