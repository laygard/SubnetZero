# Repair for Godot's C# library

`GodotSharp.dll` is the part of Godot 4.8 that C# games talk to the engine through. It has a fault that rarely crashes or freezes a game. This small program repairs the file. Every package of SubnetZero contains the repaired one.

## The fault

Small values such as `NodePath`, `StringName`, `Array`, `Dictionary` and `Variant` lie inside C# objects. When C# calls the engine, `NativeFuncs` hands over their address without holding the object in place. The .NET runtime may move objects at any time to tidy its memory. If it does so during such a call, the engine reads or writes at the old address. The game then crashes at once, or much later at some unrelated place, for example with `Disposable not registered. (Parameter 'weakReference')`.

It mostly happens when the runtime cleans up many of these objects while other threads create new ones, as during loading. Others have reported it: [godotengine/godot#125385](https://github.com/godotengine/godot/issues/125385) and [#123707](https://github.com/godotengine/godot/issues/123707). There is no official fix so far.

## The repair

- Every method in `NativeFuncs` first puts each value it got by reference into a pinned local, exactly what the `fixed` statement of C# does. It stays in place until the call is back.
- `DangerousSelfRef` and `CustomUnsafe.AsRef(in …)` turned a reference into a bare address and back. Now they return the reference itself, which the runtime keeps right.

Nothing else changes, no name and no signature.

## Use

```sh
# A Godot editor, needed once to start the game from this repository. The original stays next to it as GodotSharp.dll.original.
dotnet run --project tools/godot-fix -- path/to/the/folder/of/Godot

# Only look
dotnet run --project tools/godot-fix -- --check path/to/GodotSharp.dll
```

The export does it by itself (`RepairGodotSharp` in `src/Game/SubnetZero.csproj`), for Windows and Linux alike, because both use the same file. `tools/release/pack.sh` refuses to make a package without it.

## Proof

`proof` is a tiny Godot project that provokes the fault. Start it alone, not next to other heavy work. It takes a minute and keeps every core busy.

```sh
dotnet build tools/godot-fix/proof
timeout 90 path/to/godot --headless --path tools/godot-fix/proof; echo "exit $?"
```

The first line says which library runs. `finished` and `exit 0` is good. Anything else is the fault: 134 or 139 is a crash, 124 a hang. In our runs the original failed 3 of 3 times, the repaired one 0 of 3.

## A new version of Godot

The program only touches files whose checksum it knows and otherwise stops. Look first whether Godot has fixed the fault, then this folder can go. If not, compare `NativeFuncs`, `InteropStructs.cs` and `CustomUnsafe.cs` with 4.8 and add the new checksums in `Program.cs`.

## Licence

`GodotSharp.dll` is part of the Godot Engine, Copyright (c) 2014-present Godot Engine contributors, Copyright (c) 2007-2014 Juan Linietsky, Ariel Manzur, under the MIT licence, which allows changes. The licence text is in `tools/release/THIRD-PARTY.txt` and in every package. The program uses [Mono.Cecil](https://github.com/jbevain/cecil) (MIT), which is not part of the packages.
