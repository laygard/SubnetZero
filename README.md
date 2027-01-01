<p align="center"><img src="docs/bilder/kopf-en.jpg" alt="SubnetZero. This game stays on the LAN." width="100%"></p>

<p align="center">
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/windows.png" alt="Windows" height="56"></a>
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/linux.png" alt="Linux" height="56"></a>
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/server.png" alt="Server" height="56"></a>
</p>

**English** · [Deutsch](README.de.md)

# SubnetZero

Terrorists against a counter-terror unit: every round you buy weapons, make a plan with your team and go in. And when nobody wants to plan any more, there are the party modes. All on your own network, without an account and without the internet.

> **Early prototype.** You can host, find each other on the LAN and play all 13 modes. Maps, characters and weapons are still being refined.

<img src="docs/bilder/szenen-en.jpg" alt="Pictures from matches: deathmatch, tactical, capture the flag, infection, together against bots, smoke, an explosion and fire" width="100%">

## Playing in three steps

1. **Get it.** Load the package for your system from [Releases](https://github.com/laygard/SubnetZero/releases). For Windows there is an installer and a version to unpack, for Linux an archive. Everybody needs the same version.
2. **One hosts.** <kbd>2</kbd> Create game, choose mode and map, then <kbd>1</kbd> Start. Allow the firewall for private networks.
3. **The others join.** <kbd>1</kbd> Find game, press a digit, done. Missing mods come by themselves.

The game is not signed, so Windows warns at the first start: **More info**, then **Run anyway**. No server in the list? Everybody has to be in the same network, not in a guest Wi-Fi. More in the [player guide](docs/SPIELANLEITUNG.md) (German).

## 13 modes

| | |
|---|---|
| **Tactical** | Two teams, two sites, little money. The first team with nine rounds wins. |
| **Deathmatch**, **Team Deathmatch** | Pick a weapon and go, alone or in teams. |
| **Gun Game**, **Team Gun Game** | Every kill brings the next weapon, the last one takes the knife. |
| **King of the Hill** | Hold the hill before it moves on. With bots. |
| **Capture the Flag** | Steal the flag and get it home in one piece. With bots. |
| **Infection** | Whoever is hit joins the zombies. The last survivor wins. With bots, best with many players. |
| **Together against bots** | Hold one place together while every wave gets harder. From 1 player, great for two. |
| **1 vs 1** | A tournament of short duels in a ring, everybody else watches. From 2 players, with bots. |
| **TTT** | Who is the traitor? From 3 players, without bots. |
| **Prop Hunt** | Hide as a waste bin, a chair or a potted plant. From 2 players, without bots. |
| **Shooting range** | Try every weapon in peace. |

Up to 32 players, including bots. They fill empty places in tactical, deathmatch, gun game, king of the hill, capture the flag and infection. The host can change everything, from the starting money to gravity, or pick a preset such as "Low Gravity", "Night" or "Funny hits", where every hit does something: the victim grows huge, slides as if on ice or talks like a chicken. After a death the kill cam shows how it happened, and at the end the awards of the evening tell who hit themselves most often.

## 14 maps, all our own

<img src="docs/bilder/maps-en.jpg" alt="Borgo, Fishing village, Submarine, Ski resort, Aircraft hangar, Wadi, Freight yard, Water Tower, Caravanserai, Lido, Power plant, Arena, Switch and Test hall" width="100%">

In **Switch** you fight as a tiny figure inside of an open network switch, between chips and capacitors. **Wadi** is a white desert town at a dry river, with two sites for tactical. **Borgo** is an Italian hill town with a church square, a cellar and a palace yard, **Freight yard** a depot between railway tracks with a signal box and a loading platform. In the **Water Tower** the water rises: stay below and you have to dive. In the **Submarine** you fight on three decks and in crawlways while the alarm howls, the **Ski resort** has a mountain hotel with pistes and a warm outdoor bath, and in the **Aircraft hangar** a half-built airliner can be entered. Every map also exists at night.

<img src="docs/bilder/einblicke-en.jpg" alt="A look inside: control room and torpedo room of the submarine, cabin of the airliner, fireplace hall of the ski resort, bazaar and church square" width="100%">

Chairs, crates and gas bottles break, windows shatter, and the pool splashes. If the way through the door is too long, blast a way through the wall in many places. In prop hunt one of the boxes may be the person next to you. Parked cars give cover, but only behind the engine and the wheels: sheet metal stops nothing. And the fishing village has chickens that want nothing to do with your war.

## Light like in a film

<img src="docs/bilder/raytracing-en.jpg" alt="Two squares in Borgo without and with ray tracing" width="100%">

<img src="docs/bilder/stimmung-en.jpg" alt="Borgo at night and in the rain, the fishing village at night and the alarm in the submarine" width="100%">

A low sun, ivy and fallen leaves, rain, storms and night. If your graphics card can do it, switch on **ray tracing** under **Options → Graphics**: walls and floors throw the light back, and the water mirrors what really stands around it. It is off at first. On weaker computers FSR and a long list of single settings help.

## 42 weapons, a shield and a chicken

<img src="docs/bilder/waffen-en.png" alt="All 42 weapons, the shield and the eight weapons of the fun mod" width="100%">

<img src="docs/bilder/waffen-nah-en.jpg" alt="Six weapons in the hand: Kestrel R5, Ocelot 38, Walrus M6, Mule 44, Horizon 50 and Dragonfly 10" width="100%">

No real manufacturers, but recoil, spread and penetration. Through a scope only the lens magnifies, and in the magazine you see whether there are rounds left. Three keys, one rifle: <kbd>B</kbd> <kbd>4</kbd> <kbd>3</kbd> buys the Kestrel R5. Every key can be changed in the options, mouse buttons and wheel included. All values are in the [weapon overview](docs/WAFFEN.md) (German). The rubber chicken belongs to the fun mod, like the leaf blower, the shrink ray, the banana peel and the whip made of network cable. You switch them on under **Modifiers** when you create a match.

## One has the mod, soon everybody has

<img src="docs/bilder/mods-en.png" alt="The host hands out the parts of a mod, the players swap the rest" width="100%">

Maps, characters, weapons, skins and rules: everything can be changed, even the base game is a mod. One can be as small as this:

```json
{ "change": "base:rifle_allround", "fireRateRpm": 900 }
```

Game mechanics are written in Lua. Mods in C# may do anything on your computer, so they never come automatically, only by hand and with a warning. Start with the [guide for mods](docs/MODS.md) (German), the [examples](mods/examples) and [one in C#](examples/example_streak).

## 8 of 10 ports taken

<img src="docs/bilder/ports.png" alt="" width="100%">

Done: network, mods and their sharing, bots and all 13 modes. In progress: weapons, maps and graphics. Then comes the polish. Tested on Windows and Linux, macOS is paused for now. For large rounds there is a [dedicated server](docs/SERVER.md), measured with [64 and 128 simulated players](docs/LASTTEST.md).

## Join in

Playing and telling us what is wrong helps most: just open an [issue](https://github.com/laygard/SubnetZero/issues). How to build and test is described in [CONTRIBUTING.md](CONTRIBUTING.md). Please no content from other games and nothing that may not be passed on.

<details><summary>All documents (German)</summary>

- [Player guide](docs/SPIELANLEITUNG.md), [Server](docs/SERVER.md), [Guide for mods](docs/MODS.md), [Weapons](docs/WAFFEN.md)
- [Concept](docs/SubnetZero-Konzept.md), [Build specification](docs/SubnetZero-Bauauftrag.md), [Decisions](docs/ENTSCHEIDUNGEN.md)
- Test guides: [phase 1](docs/TEST-PHASE-1.md), [phase 2](docs/TEST-PHASE-2.md), [phase 3](docs/TEST-PHASE-3.md), [phase 4](docs/TEST-PHASE-4.md), [phase 5](docs/TEST-PHASE-5.md), [phase 6](docs/TEST-PHASE-6.md), [phase 7](docs/TEST-PHASE-7.md), [phase 8](docs/TEST-PHASE-8.md), [phase 9](docs/TEST-PHASE-9.md), [phase 11](docs/TEST-PHASE-11.md), [phase 12](docs/TEST-PHASE-12.md), [phase 13](docs/TEST-PHASE-13.md), [phase 15](docs/TEST-PHASE-15.md), [phase 16](docs/TEST-PHASE-16.md), [phase 17](docs/TEST-PHASE-17.md), [phase 18](docs/TEST-PHASE-18.md), [phase 19](docs/TEST-PHASE-19.md), [phase 20](docs/TEST-PHASE-20.md), [phase 21](docs/TEST-PHASE-21.md), [phase 22](docs/TEST-PHASE-22.md), [phase 23](docs/TEST-PHASE-23.md), [phase 24](docs/TEST-PHASE-24.md), [phase 25](docs/TEST-PHASE-25.md), [phase 26](docs/TEST-PHASE-26.md)

</details>

Built with Godot 4 and C#. The code is under the [GPL-3.0](LICENSE), our own models, pictures and sounds are under CC0, see [ASSETS.md](ASSETS.md).
