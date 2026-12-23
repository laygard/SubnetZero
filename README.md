# SubnetZero

A moddable tactical shooter for LAN parties: round-based, with a weapon buy phase each round, plus party modes such as Gun Game, TTT and Prop Hunt.

> **Status: early prototype (phase 9 of 10).** You can host, find each other on the LAN and play seven modes, alone against bots or together, with 39 weapons on six maps: deathmatch and gun game (both also in teams), TTT, prop hunt, and the round-based tactical mode with money, grenades and two target sites. (TTT and prop hunt need real players.) Mods work: maps, characters, weapons, skins and Lua scripts, sent to all players automatically by the host and passed on between them. Mods in C# are installed by hand. All sounds are calculated, not recorded.

## Planned

- **LAN only:** no internet connection or account needed. Host with a few clicks, and others find the server automatically.
- **Up to 32 players,** including bots. A dedicated server is planned for larger groups.
- **Fully moddable:** maps, characters, weapons, skins and game mechanics. The base game is itself a mod.
- **Automatic mod distribution** from the host and between clients. C# mods are the exception and must be installed by hand.
- **Everything configurable** when hosting: maps, money, bots, rules.
- **Simple text menus** that work entirely with number keys.
- **Windows, Linux and macOS.**

Built with Godot 4 and C#. Mods use data files, Lua or C#.

## Documents

All are currently in German:

- [Concept](docs/SubnetZero-Konzept.md)
- [Build specification](docs/SubnetZero-Bauauftrag.md)
- [Test guide for phase 1](docs/TEST-PHASE-1.md)
- [Test guide for phase 2](docs/TEST-PHASE-2.md)
- [Test guide for phase 3](docs/TEST-PHASE-3.md)
- [Test guide for phase 4](docs/TEST-PHASE-4.md)
- [Test guide for phase 7](docs/TEST-PHASE-7.md)
- [Test guide for phase 8](docs/TEST-PHASE-8.md)
- [Test guide for phase 9](docs/TEST-PHASE-9.md)
- [All weapons and their values](docs/WAFFEN.md)
- [Guide for making mods](docs/MODS.md), with [examples](mods/examples) and [one in C#](examples/example_streak)
- [Decisions](docs/ENTSCHEIDUNGEN.md)

## Contributing

Ideas and feedback are welcome as issues. How to build and test is described in [CONTRIBUTING.md](CONTRIBUTING.md). Please do not submit content from other games, or assets whose license does not allow redistribution.

## License

Code is licensed under the [GNU GPL v3.0](LICENSE). Assets will be listed separately with their source and license.

---

## Deutsch

SubnetZero ist ein modbarer Taktik-Shooter für LAN-Partys mit Waffenkauf pro Runde und Party-Modi wie Gun Game, TTT und Prop Hunt. Bisher gibt es einen frühen Prototyp: hosten, sich im LAN finden und Deathmatch, Gun Game (beide auch im Team), TTT, Prop Hunt oder den Taktik-Modus mit Runden, Geld und Granaten spielen, mit 39 Waffen, auf sechs Maps und auf Wunsch mit Bots. Eigene Maps, Figuren, Waffen, Skins und Lua-Skripte funktionieren schon und werden automatisch verteilt, vom Host und zwischen den Mitspielern, siehe [Mod-Anleitung](docs/MODS.md). Alle Klänge sind berechnet, nicht aufgenommen. Ideen und Rückmeldungen sind als Issue willkommen.
