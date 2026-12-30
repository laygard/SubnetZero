# Contributing

SubnetZero is built in phases, see [the build specification](docs/SubnetZero-Bauauftrag.md) (German). Please open an issue before larger changes.

## Build and test

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and Godot 4.8 in the **.NET edition**.

```sh
# Game logic and network tests, no Godot needed
dotnet run -c Release --project tests/SubnetZero.Tests

# 32 simulated clients for 30 seconds
dotnet run -c Release --project tests/SubnetZero.Tests -- --load 32 30

# Once per Godot folder: repairs a fault in Godot's C# library that rarely crashes the game, see tools/godot-fix
dotnet run --project tools/godot-fix -- path/to/the/folder/of/Godot

# Search the real network for a server and join it
dotnet run -c Release --project tests/SubnetZero.Tests -- --scan

# Game
godot --path src/Game

# Server without graphics
dotnet run -c Release --project src/DedicatedServer -- --name "My server"
```

## Rules

- Work on a branch and open a pull request. `main` must always build.
- `src/Core` and `src/Net` must not depend on Godot.
- Code and comments in English. Private fields start with `m_` followed by PascalCase, for example `m_RoundTimer`.
- No visible text in code. Add a key to **both** files in `src/Game/loca`.
- No rule values in code. They belong in `GameSettings` or data files.
- Never send a client information its player must not know, such as secret roles.

## Licenses

Code contributions are licensed under GPL-3.0. For every asset, add its source, author and license to [ASSETS.md](ASSETS.md). Only assets that may be redistributed are allowed, and nothing from other games.
