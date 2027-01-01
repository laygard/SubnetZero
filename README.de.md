<p align="center"><img src="docs/bilder/kopf-de.jpg" alt="SubnetZero. Dieses Spiel bleibt im LAN." width="100%"></p>

<p align="center">
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/windows.png" alt="Windows" height="56"></a>
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/linux.png" alt="Linux" height="56"></a>
<a href="https://github.com/laygard/SubnetZero/releases"><img src="docs/bilder/server.png" alt="Server" height="56"></a>
</p>

[English](README.md) · **Deutsch**

# SubnetZero

Terroristen gegen Anti-Terror-Einheit: Jede Runde kaufst du Waffen, planst mit deinem Team und stürmst los. Und wenn keiner mehr planen will, gibt es die Party-Modi. Alles im eigenen Netz, ohne Konto und ohne Internet.

> **Früher Prototyp.** Du kannst hosten, dich im LAN finden und alle 13 Modi spielen. Maps, Figuren und Waffen werden gerade noch verfeinert.

<img src="docs/bilder/szenen-de.jpg" alt="Bilder aus dem Spiel: Deathmatch, Taktik, Capture the Flag, Infektion, gemeinsam gegen Bots, Rauch, eine Explosion und Feuer" width="100%">

## In drei Schritten im Spiel

1. **Holen.** Unter [Releases](https://github.com/laygard/SubnetZero/releases) das Paket für dein System laden. Für Windows gibt es einen Installer und eine Version zum Entpacken, für Linux ein Archiv. Alle brauchen dieselbe Version.
2. **Einer hostet.** <kbd>2</kbd> Spiel erstellen, Modus und Map wählen, dann <kbd>1</kbd> Starten. Die Firewall für private Netzwerke erlauben.
3. **Der Rest tritt bei.** <kbd>1</kbd> Spiel suchen, Ziffer drücken, drin. Fehlende Mods kommen von selbst.

Das Spiel ist nicht signiert, deshalb warnt Windows beim ersten Start: **Weitere Informationen**, dann **Trotzdem ausführen**. Kein Server in der Liste? Alle ins selbe Netz, kein Gäste-WLAN. Mehr steht in der [Spielanleitung](docs/SPIELANLEITUNG.md).

## 13 Modi

| | |
|---|---|
| **Taktik** | Zwei Teams, zwei Ziele, ein knappes Konto. Wer zuerst neun Runden hat, gewinnt. |
| **Deathmatch**, **Team-Deathmatch** | Waffe aussuchen und los, allein oder im Team. |
| **Gun Game**, **Team-Gun-Game** | Jeder Kill bringt die nächste Waffe, der letzte muss mit dem Messer sitzen. |
| **King of the Hill** | Haltet den Hügel, bevor er weiterwandert. Mit Bots. |
| **Capture the Flag** | Klaut die Flagge und bringt sie heil nach Hause. Mit Bots. |
| **Infektion** | Wer getroffen wird, wechselt zu den Zombies. Der letzte Überlebende gewinnt. Mit Bots, am besten mit vielen Leuten. |
| **Gemeinsam gegen Bots** | Haltet zusammen eine Stellung, jede Welle wird härter. Ab 1 Spieler, auch zu zweit gut. |
| **1 gegen 1** | Ein Turnier aus kurzen Duellen im Ring, die anderen schauen zu. Ab 2 Spielern, mit Bots. |
| **TTT** | Wer ist Verräter? Ab 3 Spielern, ohne Bots. |
| **Prop Hunt** | Versteck dich als Papierkorb, Stuhl oder Topfpflanze. Ab 2 Spielern, ohne Bots. |
| **Schießstand** | Alle Waffen in Ruhe ausprobieren. |

Bis zu 32 Spieler, Bots zählen mit. In Taktik, Deathmatch, Gun Game, King of the Hill, Capture the Flag und Infektion füllen sie leere Plätze. Wer hostet, kann alles umstellen, vom Startgeld bis zur Schwerkraft. Dazu gibt es fertige Voreinstellungen wie „Low Gravity“, „Nacht“ oder „Verrückte Treffer“, wo jeder Treffer etwas auslöst: Das Opfer wird riesig, rutscht wie auf Eis oder spricht mit Hühnerstimme. Nach einem Tod zeigt die Kill-Cam, wie es passiert ist, und am Ende verraten die Auszeichnungen des Abends, wer sich am häufigsten selbst getroffen hat.

## 14 Maps, alle selbst gebaut

<img src="docs/bilder/maps-de.jpg" alt="Borgo, Fischerdorf, U-Boot, Skigebiet, Flugzeughalle, Wadi, Güterhof, Pegelturm, Karawanserei, Freibad, Kraftwerk, Arena, Switch und Testhalle" width="100%">

In **Switch** kämpfst du als Winzling in einem aufgeschraubten Netzwerk-Switch, zwischen Chips und Kondensatoren. **Wadi** ist eine weiße Wüstenstadt an einem ausgetrockneten Fluss, mit zwei Zielen für den Taktik-Modus. **Borgo** ist eine italienische Stadt am Hang mit Kirchplatz, Keller und Palasthof, **Güterhof** ein Umschlagplatz zwischen Gleisen mit Stellwerk und Laderampe. Im **Pegelturm** steigt das Wasser: Wer unten bleibt, muss tauchen. Im **U-Boot** kämpft ihr auf drei Decks und in Kriechgängen, während der Alarm heult. Das **Skigebiet** hat ein Berghotel mit Pisten und ein warmes Außenbecken, und in der **Flugzeughalle** könnt ihr in ein halb fertiges Verkehrsflugzeug steigen. Jede Map gibt es auch bei Nacht.

<img src="docs/bilder/einblicke-de.jpg" alt="Ein Blick hinein: Zentrale und Torpedoraum im U-Boot, Kabine des Flugzeugs, Kaminhalle im Skigebiet, Basar und Kirchplatz" width="100%">

Stühle, Kisten und Gasflaschen gehen kaputt, Scheiben splittern, und im Freibad spritzt das Wasser. Wem der Weg durch die Tür zu lang ist, der sprengt sich an vielen Stellen durch die Wand. In Prop Hunt ist einer der Kartons vielleicht dein Sitznachbar. Geparkte Autos geben Deckung, aber nur hinter Motor und Rädern: Das Blech hält nichts auf. Und im Fischerdorf laufen Hühner herum, die mit eurem Krieg nichts zu tun haben wollen.

## Licht wie im Film

<img src="docs/bilder/raytracing-de.jpg" alt="Zwei Plätze in Borgo ohne und mit Raytracing" width="100%">

<img src="docs/bilder/stimmung-de.jpg" alt="Borgo bei Nacht und im Regen, das Fischerdorf bei Nacht und der Alarm im U-Boot" width="100%">

Tief stehende Sonne, Efeu und Laub, Regen, Gewitter und Nacht. Kann deine Grafikkarte das, schaltest du unter **Optionen → Grafik** das **Raytracing** ein: Wände und Böden werfen das Licht zurück, und im Wasser spiegelt sich, was wirklich darum herum steht. Am Anfang ist es aus. Auf schwächeren Rechnern helfen FSR und eine lange Liste einzelner Schalter.

## 42 Waffen, ein Schild und ein Huhn

<img src="docs/bilder/waffen-de.png" alt="Alle 42 Waffen, der Schild und die acht Waffen der Spaß-Mod" width="100%">

<img src="docs/bilder/waffen-nah-de.jpg" alt="Sechs Waffen in der Hand: Kestrel R5, Ocelot 38, Walrus M6, Mule 44, Horizon 50 und Dragonfly 10" width="100%">

Echte Hersteller gibt es keine, dafür Rückstoß, Streuung und Durchschlag. Beim Zielfernrohr vergrößert nur die Linse, und im Magazin siehst du, ob noch Patronen drin sind. Drei Tasten, ein Gewehr: <kbd>B</kbd> <kbd>4</kbd> <kbd>3</kbd> kauft den Kestrel R5. Jede Taste lässt sich in den Optionen ändern, auch auf Maustasten und Mausrad. Alle Werte stehen in der [Waffenübersicht](docs/WAFFEN.md). Das Gummihuhn gehört zur Spaß-Mod, genau wie Laubbläser, Schrumpfstrahler, Bananenschale und die Peitsche aus Netzwerkkabel. Du schaltest sie beim Erstellen unter **Modifikatoren** ein.

## Einer hat die Mod, gleich haben sie alle

<img src="docs/bilder/mods-de.png" alt="Der Host verteilt die Teile einer Mod, die Spieler tauschen den Rest untereinander" width="100%">

Maps, Figuren, Waffen, Skins und Spielregeln: Alles lässt sich ändern, auch das Grundspiel ist eine Mod. So klein kann eine sein:

```json
{ "change": "base:rifle_allround", "fireRateRpm": 900 }
```

Spielmechanik schreibst du in Lua. Mods in C# dürfen alles auf deinem Rechner und kommen deshalb nie automatisch, sondern nur von Hand und mit Warnung. Los geht es mit der [Mod-Anleitung](docs/MODS.md), den [Beispielen](mods/examples) und [einem in C#](examples/example_streak).

## 8 von 10 Ports belegt

<img src="docs/bilder/ports.png" alt="" width="100%">

Fertig: Netzwerk, Mods und ihre Verteilung, Bots und alle 13 Modi. In Arbeit: Arsenal, Maps und Grafik. Danach kommt der Feinschliff. Geprüft wird auf Windows und Linux, macOS pausiert vorerst. Für große Runden gibt es einen [eigenständigen Server](docs/SERVER.md), gemessen mit [64 und 128 simulierten Spielern](docs/LASTTEST.md).

## Mitmachen

Spielen und sagen, was hakt, hilft am meisten: einfach ein [Issue](https://github.com/laygard/SubnetZero/issues) öffnen. Wie man baut und testet, steht in [CONTRIBUTING.md](CONTRIBUTING.md). Bitte keine Inhalte aus anderen Spielen und nichts, was man nicht weitergeben darf.

<details><summary>Alle Dokumente</summary>

- [Spielanleitung](docs/SPIELANLEITUNG.md), [Server](docs/SERVER.md), [Mod-Anleitung](docs/MODS.md), [Waffen](docs/WAFFEN.md)
- [Konzept](docs/SubnetZero-Konzept.md), [Bauauftrag](docs/SubnetZero-Bauauftrag.md), [Entscheidungen](docs/ENTSCHEIDUNGEN.md)
- Testanleitungen: [Phase 1](docs/TEST-PHASE-1.md), [Phase 2](docs/TEST-PHASE-2.md), [Phase 3](docs/TEST-PHASE-3.md), [Phase 4](docs/TEST-PHASE-4.md), [Phase 5](docs/TEST-PHASE-5.md), [Phase 6](docs/TEST-PHASE-6.md), [Phase 7](docs/TEST-PHASE-7.md), [Phase 8](docs/TEST-PHASE-8.md), [Phase 9](docs/TEST-PHASE-9.md), [Phase 11](docs/TEST-PHASE-11.md), [Phase 12](docs/TEST-PHASE-12.md), [Phase 13](docs/TEST-PHASE-13.md), [Phase 15](docs/TEST-PHASE-15.md), [Phase 16](docs/TEST-PHASE-16.md), [Phase 17](docs/TEST-PHASE-17.md), [Phase 18](docs/TEST-PHASE-18.md), [Phase 19](docs/TEST-PHASE-19.md), [Phase 20](docs/TEST-PHASE-20.md), [Phase 21](docs/TEST-PHASE-21.md), [Phase 22](docs/TEST-PHASE-22.md), [Phase 23](docs/TEST-PHASE-23.md), [Phase 24](docs/TEST-PHASE-24.md), [Phase 25](docs/TEST-PHASE-25.md), [Phase 26](docs/TEST-PHASE-26.md)

</details>

Gebaut mit Godot 4 und C#. Der Code steht unter der [GPL-3.0](LICENSE), eigene Modelle, Bilder und Töne stehen unter CC0, siehe [ASSETS.md](ASSETS.md).
