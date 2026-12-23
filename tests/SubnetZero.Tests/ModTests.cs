using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SubnetZero.ModApi;

namespace SubnetZero.Tests;

internal static class ModTests
{
    [Test]
    public static void ModsAddReplaceAndChangeContent()
    {
        using var mods = new TestMods();
        mods.Add(
            "alpha",
            ("weapons/fast.json", """{ "change": "base:rifle_allround", "fireRateRpm": 111 }"""),
            ("materials/red.json", """{ "id": "alpha:red", "color": "#ff0000" }"""),
            ("loca/de.json", """{ "mod.alpha.name": "Alpha" }"""));
        ModContent content = mods.Load("alpha");
        Core.Weapon changed = content.Weapons.All.First(weapon => weapon.Id == "base:rifle_allround");
        Core.Weapon original = TestMatch.BaseContent.Weapons.All.First(weapon => weapon.Id == "base:rifle_allround");
        Check.That(changed.FireRateRpm == 111 && changed.Damage == original.Damage, "only the named value changes");
        Check.That(content.Materials["alpha:red"].Color == "#ff0000", "new material");
        Check.That(content.Text("de", "mod.alpha.name") == "Alpha" && content.Text("de", "mode.base.deathmatch") != "", "texts");
        Check.That(content.Hash != TestMatch.BaseContent.Hash, "other content, other hash");
        Check.That(content.Hash == mods.Load("alpha").Hash, "same content, same hash");
        Check.That(content.Conflicts.Count == 0, "one mod alone has no conflict");
    }

    [Test]
    public static void EveryWeaponHasAModelOfItsOwn()
    {
        // A copy means that a placeholder was never replaced.
        IEnumerable<string> files = new[] { "base/assets/weapons", "fun/assets" }.SelectMany(folder => Directory.GetFiles(Path.Combine(TestMatch.ModsFolder, folder), "*.glb"));
        List<string> copies = files.GroupBy(file => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file))))
            .Where(same => same.Count() > 1).Select(same => string.Join(" = ", same.Select(Path.GetFileName))).ToList();
        Check.That(copies.Count == 0, string.Join(", ", copies));
    }

    [Test]
    public static void SoundsCanBeOneFileOrSeveral()
    {
        using var mods = new TestMods();
        mods.Add(
            "alpha",
            ("weapons/a.json", """{ "change": "base:knife", "sounds": { "shot": "assets/one.wav" } }"""),
            ("weapons/b.json", """{ "change": "base:axe", "sounds": { "shot": ["assets/one.wav", "base:assets/sounds/beep.wav"] } }"""),
            ("assets/one.wav", "not read here"));
        ModContent content = mods.Load("alpha");
        IReadOnlyList<string> Shot(string id) => content.Weapons.All.First(weapon => weapon.Id == id).Sounds["shot"];
        Check.That(Shot("base:knife").SequenceEqual(["alpha:assets/one.wav"]), "one file");
        Check.That(Shot("base:axe").SequenceEqual(["alpha:assets/one.wav", "base:assets/sounds/beep.wav"]), "list of files");
        mods.Add("beta", ("weapons/a.json", """{ "change": "base:knife", "sounds": { "shot": ["assets/none.wav"] } }"""));
        ExpectError(() => mods.Load("beta"), "the file 'beta:assets/none.wav' is missing");
        mods.Add("gamma", ("weapons/a.json", """{ "change": "base:knife", "sounds": { "shot": 5 } }"""));
        ExpectError(() => mods.Load("gamma"), "needs a file or a list of files");
    }

    [Test]
    public static void EveryWeaponOfTheBaseGameHasItsOwnSounds()
    {
        List<Core.Weapon> all = TestMatch.BaseContent.Weapons.All.ToList();
        foreach (Core.Weapon weapon in all)
        {
            Check.That(weapon.Sounds.TryGetValue("shot", out IReadOnlyList<string>? shots) && shots.Count == 3, $"{weapon.Id}: three takes");
            Check.That(weapon.ReloadSeconds == 0 || weapon.Sounds.ContainsKey("reload"), $"{weapon.Id}: reloading");
        }

        Check.That(all.Select(weapon => weapon.Sounds["shot"][0]).Distinct().Count() == all.Count, "no sound is used twice");
    }

    [Test]
    public static void ConflictsAreReportedAndTheLaterModWins()
    {
        using var mods = new TestMods();
        mods.Add("one", ("weapons/a.json", """{ "change": "base:knife", "damage": 11 }"""));
        mods.Add("two", ("weapons/a.json", """{ "change": "base:knife", "damage": 22 }"""));
        ModContent content = mods.Load("one", "two");
        Check.That(content.Conflicts.Count == 1 && content.Conflicts[0].Contains("one, two"), "conflict is named");
        Check.That(content.Weapons.All.First(weapon => weapon.Id == "base:knife").Damage == 22, "the later one wins");
    }

    [Test]
    public static void DependenciesDecideTheOrder()
    {
        using var mods = new TestMods();
        mods.AddWith("a", ["zz"]);
        mods.AddWith("zz", []);
        mods.AddWith("ring1", ["ring2"]);
        mods.AddWith("ring2", ["ring1"]);
        // One letter is too short for an id.
        ExpectError(() => mods.Load("a", "zz"), "not a valid mod id");
        mods.AddWith("aa", ["zz"]);
        Check.That(mods.Load("aa", "zz").Mods.Select(mod => mod.Id).SequenceEqual(["base", "zz", "aa"]), "dependency first");
        ExpectError(() => mods.Load("aa"), "needs the mod 'zz'");
        ExpectError(() => mods.Load("ring1", "ring2"), "in a circle");
    }

    [Test]
    public static void BrokenModsGetClearErrors()
    {
        (string Path, string Text, string Expected)[] cases =
        [
            ("weapons/x.json", "{ broken", "bad/weapons/x.json"),
            ("weapons/x.json", "[]", "must contain an object"),
            ("weapons/x.json", """{ "id": "other:x" }""", "new ids must start with 'bad:'"),
            ("weapons/x.json", """{ "change": "base:nothing" }""", "does not exist"),
            ("weapons/x.json", """{ "change": "base:knife", "damge": 5 }""", "damge"),
            ("weapons/x.json", """{ "change": "base:knife", "model": "assets/no.glb" }""", "assets/no.glb"),
            ("skins/x.json", """{ "id": "bad:x", "nameKey": "k", "target": "base:none", "materials": {} }""", "base:none"),
            ("materials/x.json", """{ "id": "bad:x", "albedo": "assets/no.png" }""", "assets/no.png"),
            ("evil.exe", "", "not supported"),
            ("assets/scene.tscn", "", "not supported"),
            ("assets/Upper.png", "", "not allowed as a file name"),
        ];
        foreach ((string path, string text, string expected) in cases)
        {
            using var mods = new TestMods();
            mods.Add("bad", (path, text));
            ExpectError(() => mods.Load("bad"), expected);
        }

        using var newer = new TestMods();
        newer.Add("bad");
        newer.Write("bad/mod.json", """{ "id": "bad", "version": "1", "apiVersion": "99", "nameKey": "k" }""");
        ExpectError(() => newer.Load("bad"), "mod interface 99");
    }

    [Test]
    public static void OnlyHarmlessFilesMayBeTransferred()
    {
        string hash = new('A', 64);
        string? Problem(string mod, string path, long size = 1, string? sha = null) => ModFileRules.CheckRemote([(mod, new ModFile(path, size, sha ?? hash))]);
        Check.That(Problem("mod", "assets/a.png") is null, "a picture is fine");
        foreach (string path in (string[])
            [
                "../x.png", "assets/../../x.png", "/etc/x.png", "c:/x.png", "assets\\x.png", "assets//x.png", "con.png", "assets/nul.txt",
                "a.dll", "a.exe", "a.tscn", "a.tres", "a.res", "a.scn", "a.gd", "a.lua", "a.pck", "a.so", "a", ".png", "assets/.hidden.png", "a.png.", "",
            ])
        {
            Check.That(Problem("mod", path) is not null, $"'{path}' must be refused");
        }

        Check.That(Problem("../mod", "a.png") is not null && Problem("Mod", "a.png") is not null, "mod id");
        Check.That(Problem("mod", "a.png", ModFileRules.MaxFileSize + 1) is not null && Problem("mod", "a.png", -1) is not null, "size");
        Check.That(Problem("mod", "a.png", sha: "../../x") is not null && Problem("mod", "a.png", sha: hash.ToLowerInvariant()) is not null, "checksum");
        List<(string, ModFile)> many = Enumerable.Range(0, 9).Select(i => ("mod", new ModFile($"a{i}.png", ModFileRules.MaxFileSize, hash))).ToList();
        Check.That(ModFileRules.CheckRemote(many) is not null, "total size");
    }

    [Test]
    public static void ModelsAndPicturesAreInspected()
    {
        using var mods = new TestMods();
        string Model(string json)
        {
            string file = mods.Write("m/x.glb", "");
            byte[] text = Encoding.UTF8.GetBytes(json);
            using var writer = new BinaryWriter(File.Create(file));
            writer.Write(0x46546C67);
            writer.Write(2);
            writer.Write(20 + text.Length);
            writer.Write(text.Length);
            writer.Write(0x4E4F534A);
            writer.Write(text);
            return file;
        }

        Check.That(ModFileRules.CheckContent("x.glb", Model("""{ "buffers": [{ "byteLength": 1 }] }""")) is null, "complete model");
        Check.That(ModFileRules.CheckContent("x.glb", Model("""{ "images": [{ "uri": "file:///etc/passwd" }] }""")) is not null, "outside file");
        Check.That(ModFileRules.CheckContent("x.glb", Model("""{ "buffers": 5 }""")) is not null, "wrong type");
        Check.That(ModFileRules.CheckContent("x.glb", mods.Write("m/y.glb", "hello")) is not null, "not a model");
        string picture = mods.Write("m/x.png", "");
        File.WriteAllBytes(picture, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 1, 0, 0, 0, 0, 0, 1]);
        Check.That(ModFileRules.CheckContent("x.png", picture) is not null, "65536 pixels wide");
    }

    private static void ExpectError(Action action, string expected)
    {
        try
        {
            action();
        }
        catch (ModException exception)
        {
            Check.That(exception.Message.Contains(expected, StringComparison.Ordinal), $"expected '{expected}', got '{exception.Message}'");
            return;
        }

        throw new TestFailedException($"no error, expected '{expected}'");
    }
}
