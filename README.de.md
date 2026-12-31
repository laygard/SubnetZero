<p align="center"><img src="docs/bilder/kopf-de.jpg" alt="SubnetZero. Dieses Spiel bleibt im LAN." width="100%"></p>

<p align="center">
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/windows.png" alt="Windows" height="56"></a>
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/linux.png" alt="Linux" height="56"></a>
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/server.png" alt="Server" height="56"></a>
</p>

[English](README.md) · **Deutsch**

# SubnetZero

Terroristen gegen Anti-Terror-Einheit: Jede Runde kaufst du Waffen, planst mit deinem Team und stürmst los. Und wenn keiner mehr planen will, gibt es die Party-Modi. Alles im eigenen Netz, ohne Konto und ohne Internet.

> **Früher Prototyp.** Du kannst hosten, dich im LAN finden und alle elf Modi spielen. Maps, Figuren und Waffen werden gerade noch verfeinert.

## In drei Schritten im Spiel

1. **Holen.** Unter [Releases](https://github.com/laygard/SubnetZero/releases) das Paket für dein System laden. Für Windows gibt es einen Installer und eine Version zum Entpacken, für Linux ein Archiv. Alle brauchen dieselbe Version.
2. **Einer hostet.** <kbd>2</kbd> Spiel erstellen, Modus und Map wählen, dann <kbd>1</kbd> Starten. Die Firewall für private Netzwerke erlauben.
3. **Der Rest tritt bei.** <kbd>1</kbd> Spiel suchen, Ziffer drücken, drin. Fehlende Mods kommen von selbst.

Das Spiel ist nicht signiert, deshalb warnt Windows beim ersten Start: **Weitere Informationen**, dann **Trotzdem ausführen**. Kein Server in der Liste? Alle ins selbe Netz, kein Gäste-WLAN. Mehr steht in der [Spielanleitung](docs/SPIELANLEITUNG.md).

## Elf Modi

| | |
|---|---|
| **Taktik** | Zwei Teams, zwei Ziele, ein knappes Konto. Wer zuerst neun Runden hat, gewinnt. |
| **Deathmatch** | Waffe aussuchen und los, allein oder im Team. |
| **Gun Game** | Jeder Kill bringt die nächste Waffe, der letzte muss mit dem Messer sitzen. Allein oder im Team. |
| **King of the Hill** | Haltet den Hügel, bevor er weiterwandert. Mit Bots. |
| **Capture the Flag** | Klaut die Flagge und bringt sie heil nach Hause. Mit Bots. |
| **Infektion** | Wer getroffen wird, wechselt zu den Zombies. Der letzte Überlebende gewinnt. Mit Bots, am besten mit vielen Leuten. |
| **Gemeinsam gegen Bots** | Haltet zusammen eine Stellung, jede Welle wird härter. Ab 1 Spieler, auch zu zweit gut. |
| **1 gegen 1** | Ein Turnier aus kurzen Duellen im Ring, die anderen schauen zu. Ab 2 Spielern, mit Bots. |
| **TTT** | Wer ist Verräter? Ab 3 Spielern, ohne Bots. |
| **Prop Hunt** | Versteck dich als Papierkorb, Stuhl oder Topfpflanze. Ab 2 Spielern, ohne Bots. |

Bis zu 32 Spieler, Bots zählen mit. In Taktik, Deathmatch, Gun Game, King of the Hill, Capture the Flag und Infektion füllen sie leere Plätze. Wer hostet, kann alles umstellen, vom Startgeld bis zur Schwerkraft. Dazu gibt es fertige Voreinstellungen wie „Low Gravity“, „Nacht“ oder „Verrückte Treffer“, wo jeder Treffer etwas auslöst: Das Opfer wird riesig, rutscht wie auf Eis oder spricht mit Hühnerstimme. Nach einem Tod zeigt die Kill-Cam, wie es passiert ist.

## Elf Maps, alle selbst gebaut

<img src="docs/bilder/maps-de.jpg" alt="Borgo, Güterhof, Pegelturm, Wadi, Fischerdorf, Karawanserei, Freibad, Kraftwerk, Arena und Switch" width="100%">

In **Switch** kämpfst du als Winzling in einem aufgeschraubten Netzwerk-Switch, zwischen Chips und Kondensatoren. **Wadi** ist eine weiße Wüstenstadt an einem ausgetrockneten Fluss, mit zwei Zielen für den Taktik-Modus. **Borgo** ist eine italienische Stadt am Hang mit Kirchplatz, Keller und Palasthof, **Güterhof** ein Umschlagplatz zwischen Gleisen mit Stellwerk und Laderampe. Im **Pegelturm** steigt das Wasser: Wer unten bleibt, muss tauchen. Jede Map gibt es auch bei Nacht. Die kleine Testhalle ist Map Nummer elf.

Stühle, Kisten und Gasflaschen gehen kaputt, Scheiben splittern, und im Freibad spritzt das Wasser. Wem der Weg durch die Tür zu lang ist, der sprengt sich an vielen Stellen durch die Wand. In Prop Hunt ist einer der Kartons vielleicht dein Sitznachbar. Geparkte Autos geben Deckung, aber nur hinter Motor und Rädern: Das Blech hält nichts auf. Und im Fischerdorf laufen Hühner herum, die mit eurem Krieg nichts zu tun haben wollen.

## 41 Waffen, ein Schild und ein Huhn

<img src="docs/bilder/waffen-de.png" alt="Alle 41 Waffen" width="100%">

Echte Hersteller gibt es keine, dafür Rückstoß, Streuung und Durchschlag. Drei Tasten, ein Gewehr: <kbd>B</kbd> <kbd>4</kbd> <kbd>3</kbd> kauft den Kestrel R5. Jede Taste lässt sich in den Optionen ändern, auch auf Maustasten und Mausrad. Alle Werte stehen in der [Waffenübersicht](docs/WAFFEN.md). Das Gummihuhn gehört zur Spaß-Mod und ist ab Werk aus.

## Einer hat die Mod, gleich haben sie alle

<img src="docs/bilder/mods-de.png" alt="Der Host verteilt die Teile einer Mod, die Spieler tauschen den Rest untereinander" width="100%">

Maps, Figuren, Waffen, Skins und Spielregeln: Alles lässt sich ändern, auch das Grundspiel ist eine Mod. So klein kann eine sein:

```json
{ "change": "base:rifle_allround", "fireRateRpm": 900 }
```

Spielmechanik schreibst du in Lua. Mods in C# dürfen alles auf deinem Rechner und kommen deshalb nie automatisch, sondern nur von Hand und mit Warnung. Los geht es mit der [Mod-Anleitung](docs/MODS.md), den [Beispielen](mods/examples) und [einem in C#](examples/example_streak).

## 8 von 10 Ports belegt

<img src="docs/bilder/ports.png" alt="" width="100%">

Fertig: Netzwerk, Deathmatch, Mods, Taktik, Bots, Gun Game, TTT und Prop Hunt, Mod-Verteilung. In Arbeit: Arsenal, Maps und Grafik. Danach kommt der Feinschliff. Geprüft wird auf Windows und Linux, macOS pausiert vorerst. Für große Runden gibt es einen [eigenständigen Server](docs/SERVER.md), gemessen mit [64 und 128 simulierten Spielern](docs/LASTTEST.md).

## Mitmachen

Spielen und sagen, was hakt, hilft am meisten: einfach ein [Issue](https://github.com/laygard/SubnetZero/issues) öffnen. Wie man baut und testet, steht in [CONTRIBUTING.md](CONTRIBUTING.md). Bitte keine Inhalte aus anderen Spielen und nichts, was man nicht weitergeben darf.

<details><summary>Alle Dokumente</summary>

- [Spielanleitung](docs/SPIELANLEITUNG.md), [Server](docs/SERVER.md), [Mod-Anleitung](docs/MODS.md), [Waffen](docs/WAFFEN.md)
- [Konzept](docs/SubnetZero-Konzept.md), [Bauauftrag](docs/SubnetZero-Bauauftrag.md), [Entscheidungen](docs/ENTSCHEIDUNGEN.md)
- Testanleitungen: [Phase 1](docs/TEST-PHASE-1.md), [Phase 2](docs/TEST-PHASE-2.md), [Phase 3](docs/TEST-PHASE-3.md), [Phase 4](docs/TEST-PHASE-4.md), [Phase 5](docs/TEST-PHASE-5.md), [Phase 6](docs/TEST-PHASE-6.md), [Phase 7](docs/TEST-PHASE-7.md), [Phase 8](docs/TEST-PHASE-8.md), [Phase 9](docs/TEST-PHASE-9.md), [Phase 11](docs/TEST-PHASE-11.md), [Phase 12](docs/TEST-PHASE-12.md), [Phase 13](docs/TEST-PHASE-13.md), [Phase 15](docs/TEST-PHASE-15.md), [Phase 16](docs/TEST-PHASE-16.md)

</details>

Gebaut mit Godot 4 und C#. Der Code steht unter der [GPL-3.0](LICENSE), eigene Modelle, Bilder und Töne stehen unter CC0, siehe [ASSETS.md](ASSETS.md).
