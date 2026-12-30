using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Repairs a fault in Godot's own C# library, GodotSharp.dll. The library hands the engine the address of
// small values that live inside C# objects (NodePath, StringName, Array, Dictionary, Variant) without holding
// them in place. When the .NET runtime moves its memory at that very moment, the engine writes to the wrong
// spot, and the game crashes or hangs some time later. See README.md.
//
//   dotnet run --project tools/godot-fix -- file/GodotSharp.dll     repairs one file
//   dotnet run --project tools/godot-fix -- folder/of/Godot         repairs a Godot editor (keeps the original)
//   dotnet run --project tools/godot-fix -- --check file            only says whether the repair is in

// Only the very files this was written for are touched. A new Godot version needs a new look first.
var known = new Dictionary<string, string>
{
    ["ba7312b7b365cf94c90637726985ea275b6fc1cb3826273bf941efc85c96baaa"] = "4.8.0, release",
    ["6bc78363346f982b26f70a678193e067299779627a12a6d393d2f2b1b23ba617"] = "4.8.0, debug",
};

var check = args.Contains("--check");
var given = args.Where(argument => argument != "--check").ToArray();
if (given.Length == 0)
{
    Console.Error.WriteLine("godot-fix: name a GodotSharp.dll or the folder of a Godot editor");
    return 2;
}
foreach (var path in given)
{
    var editor = Directory.Exists(path);
    var files = editor ? Directory.GetFiles(path, "GodotSharp.dll", SearchOption.AllDirectories) : [path];
    if (files.Length == 0 || !File.Exists(files[0]))
    {
        Console.Error.WriteLine($"godot-fix: no GodotSharp.dll in {path}");
        return 1;
    }
    foreach (var file in files)
        if (!Handle(file, editor))
            return 1;
}
return 0;

bool Handle(string file, bool keep)
{
    var bytes = File.ReadAllBytes(file);
    using var module = ModuleDefinition.ReadModule(new MemoryStream(bytes));
    if (Repair.IsIn(module))
    {
        Console.WriteLine($"godot-fix: {file} is repaired");
        return true;
    }
    if (check)
    {
        Console.Error.WriteLine($"godot-fix: {file} is NOT repaired");
        return false;
    }
    var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
    if (!known.TryGetValue(hash, out var version))
    {
        Console.Error.WriteLine($"godot-fix: {file} is not a GodotSharp.dll this repair knows (sha256 {hash}). See tools/godot-fix/README.md.");
        return false;
    }
    var (pinned, methods, returns) = Repair.Apply(module);
    var fresh = file + ".new";
    module.Write(fresh);
    if (keep)
        File.Copy(file, file + ".original", overwrite: true);
    File.Move(fresh, file, overwrite: true);
    Console.WriteLine($"godot-fix: {file} ({version}): {pinned} values in {methods} calls held in place, {returns} references kept");
    return true;
}

static class Repair
{
    private const string Mark = "SubnetZero.GodotFix";

    public static bool IsIn(ModuleDefinition module) => module.Assembly.CustomAttributes.Any(attribute =>
        attribute.AttributeType.Name == "AssemblyMetadataAttribute" && attribute.ConstructorArguments[0].Value is Mark);

    public static (int Pinned, int Methods, int Returns) Apply(ModuleDefinition module)
    {
        // Every call into the engine: each value handed over by reference gets a pinned local, just as the
        // "fixed" statement makes one. It holds the object in place until the call is back.
        int pinned = 0, methods = 0;
        foreach (var method in module.GetType("Godot.NativeInterop.NativeFuncs").Methods.Where(method => method.HasBody))
        {
            var references = method.Parameters.Where(parameter => parameter.ParameterType is ByReferenceType).ToArray();
            if (references.Length == 0)
                continue;
            var code = method.Body.GetILProcessor();
            var first = method.Body.Instructions[0];
            foreach (var parameter in references)
            {
                var hold = new VariableDefinition(new PinnedType(parameter.ParameterType));
                method.Body.Variables.Add(hold);
                code.InsertBefore(first, code.Create(OpCodes.Ldarg, parameter));
                code.InsertBefore(first, code.Create(OpCodes.Stloc, hold));
                pinned++;
            }
            method.Body.InitLocals = true;
            methods++;
        }

        // These turned a reference into a bare address and back, and the runtime lost track of it on the way.
        // The same reference, passed through, stays right when the object moves.
        var returns = 0;
        var direct = module.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody
            && (method.Name == "get_DangerousSelfRef" && method.DeclaringType.Name == "movable"
                || method.Name == "AsRef" && method.DeclaringType.FullName == "Godot.NativeInterop.CustomUnsafe"
                    && method.Parameters[0].ParameterType is ByReferenceType or RequiredModifierType));
        foreach (var method in direct)
        {
            method.Body.Instructions.Clear();
            method.Body.Variables.Clear();
            method.Body.Instructions.Add(Instruction.Create(OpCodes.Ldarg_0));
            method.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
            returns++;
        }
        if (methods < 150 || returns < 20)
            throw new InvalidOperationException($"Only {methods} calls and {returns} references found, that is not the library this was written for");

        var text = module.TypeSystem.String;
        var metadata = new TypeReference("System.Reflection", "AssemblyMetadataAttribute", module, module.TypeSystem.CoreLibrary);
        var constructor = new MethodReference(".ctor", module.TypeSystem.Void, metadata) { HasThis = true };
        constructor.Parameters.Add(new ParameterDefinition(text));
        constructor.Parameters.Add(new ParameterDefinition(text));
        var mark = new CustomAttribute(constructor);
        mark.ConstructorArguments.Add(new CustomAttributeArgument(text, Mark));
        mark.ConstructorArguments.Add(new CustomAttributeArgument(text, "1"));
        module.Assembly.CustomAttributes.Add(mark);
        return (pinned, methods, returns);
    }
}
