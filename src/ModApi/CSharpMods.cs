using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace SubnetZero.ModApi;

[JsonConverter(typeof(JsonStringEnumConverter<CSharpSide>))]
public enum CSharpSide
{
    /// <summary>Only the host needs it.</summary>
    [JsonStringEnumMemberName("server")]
    Server,

    /// <summary>Host and all players need exactly the same file.</summary>
    [JsonStringEnumMemberName("both")]
    Both,
}

/// <summary>Part of mod.json for mods with own C# code.</summary>
public sealed record CSharpInfo
{
    /// <summary>The library next to mod.json.</summary>
    public required string File { get; init; }

    public CSharpSide Runs { get; init; }
}

/// <summary>
/// A library that was installed by hand. It can do everything the user can do on this computer,
/// so it is never transferred and only runs after the user has agreed to exactly this file.
/// </summary>
public sealed record CSharpMod(string ModId, string Version, string Path, string Sha256, CSharpSide Side);

/// <summary>A player needs a library that is not there or that was not agreed to.</summary>
public sealed class CSharpModMissingException(string modId, string version, string sha256)
    : Exception($"{modId} {version} needs to be installed by hand, checksum {sha256}")
{
    public string ModId { get; } = modId;
    public string Version { get; } = version;
    public string Sha256 { get; } = sha256;
}

/// <summary>Entry point on the server. The library needs exactly one public class with this interface.</summary>
public interface IServerMod
{
    void Start(IServerModContext game);
}

/// <summary>Entry point on the computers of the players, only for mods that run on both sides.</summary>
public interface IClientMod
{
    void Start(IClientModContext game);
}

/// <summary>The same possibilities as for Lua scripts, without their limits.</summary>
public interface IServerModContext
{
    string ModId { get; }

    IScriptWorld World { get; }

    /// <summary>The same events as in Lua. All calls come from the thread of the server.</summary>
    void On(string name, Action<ModEvent> handler);

    /// <summary>Tells the other mods about something. The name needs the form "my_mod:name".</summary>
    void Emit(string name, params (string Key, object? Value)[] values);

    /// <summary>Returns a number for <see cref="Cancel"/>.</summary>
    int After(double seconds, Action action);

    int Every(double seconds, Action action);

    void Cancel(int timer);

    void Log(string text);
}

public interface IClientModContext
{
    string ModId { get; }

    /// <summary>The node of the running game (Godot.Node). Everything below it can change with every version.</summary>
    object Scene { get; }

    /// <summary>The connection (SubnetZero.Net.GameClient). It can change with every version, too.</summary>
    object Client { get; }

    /// <summary>Every frame, with the seconds since the last one.</summary>
    event Action<double> Updated;

    /// <summary>The player leaves the server. Undo everything that was changed.</summary>
    event Action Closed;

    void Log(string text);
}

/// <summary>Something that just happens. Some events can be cancelled or have a number that can be changed.</summary>
public sealed class ModEvent(string name, IReadOnlyDictionary<string, object?> values, double? number)
{
    public string Name { get; } = name;

    /// <summary>For example <c>event["victim"] as IScriptPlayer</c>. Null if there is no such value.</summary>
    public object? this[string key] => values.GetValueOrDefault(key);

    /// <summary>Damage or price, or null if this event has nothing to change.</summary>
    public double? Number { get; set; } = number;

    public bool Cancel { get; set; }
}

/// <summary>Loads libraries of mods. Without the agreement of the user nothing here ever runs.</summary>
public sealed class CSharpLoader : IDisposable
{
    private readonly List<Context> m_Contexts = [];

    /// <param name="isTrusted">Whether the user has agreed to the file with this checksum.</param>
    /// <exception cref="ModException">Not agreed to, changed, or no usable library.</exception>
    public T Load<T>(CSharpMod mod, Func<string, bool> isTrusted)
        where T : class
    {
        // Read once: what is checked is exactly what runs, even if somebody replaces the file in between.
        byte[] library = File.ReadAllBytes(mod.Path);
        string checksum = Convert.ToHexString(SHA256.HashData(library));
        if (!isTrusted(checksum) || checksum != mod.Sha256)
        {
            throw new ModException($"{mod.ModId}: the C# library was not agreed to, or it has changed since then");
        }

        var context = new Context(mod.ModId, Path.GetDirectoryName(mod.Path)!);
        m_Contexts.Add(context);
        try
        {
            Assembly assembly = context.LoadFromStream(new MemoryStream(library));
            Type[] types = assembly.GetExportedTypes().Where(type => typeof(T).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false }).ToArray();
            return types.Length == 1 && Activator.CreateInstance(types[0]) is T entry ? entry
                : throw new ModException($"{mod.ModId}: the library needs exactly one public class with {typeof(T).Name}, found {types.Length}");
        }
        catch (Exception exception) when (exception is BadImageFormatException or TypeLoadException or ReflectionTypeLoadException or FileNotFoundException or FileLoadException or TargetInvocationException or MissingMethodException)
        {
            throw new ModException($"{mod.ModId}: the library does not work with this version: {(exception.InnerException ?? exception).Message}");
        }
    }

    public void Dispose()
    {
        m_Contexts.ForEach(context => context.Unload());
        m_Contexts.Clear();
    }

    private sealed class Context(string name, string folder) : AssemblyLoadContext(name, isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            // The parts of the game must be the ones that are already running, otherwise the types do not fit together.
            Assembly? running = GetLoadContext(typeof(IServerMod).Assembly)?.Assemblies.FirstOrDefault(assembly => assembly.GetName().Name == assemblyName.Name)
                ?? AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == assemblyName.Name && GetLoadContext(assembly) is { IsCollectible: false });
            if (running is not null)
            {
                return running;
            }

            string own = Path.Combine(folder, $"{assemblyName.Name}.dll");
            return File.Exists(own) ? LoadFromAssemblyPath(own) : null;
        }
    }
}
