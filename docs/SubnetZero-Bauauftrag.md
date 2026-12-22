# Bauauftrag: SubnetZero

Du bist der Entwickler dieses Spiels. Dieses Dokument ist die vollständige Vorgabe.

## 0. Arbeitsweise

1. Baue **Phase für Phase** nach Kapitel 11. Beginne mit Phase 1.
2. Nach jeder Phase: Abnahmekriterien prüfen, Tests ausführen, kurz berichten, dann **anhalten** und auf Freigabe warten.
3. Berichte ehrlich, was du **nicht** testen konntest (z. B. Spielgefühl, macOS, mehrere echte Rechner), und gib dafür eine kurze Testanleitung.
4. Baue nichts aus späteren Phasen vor. Halte nur die Schnittstellen dafür offen.
5. Bei kleinen Unklarheiten: einfachste Lösung wählen und in `docs/ENTSCHEIDUNGEN.md` notieren. Bei Widersprüchen oder großen Weichenstellungen: nachfragen.
6. Prüfe Versionen und APIs in der aktuellen Dokumentation, statt sie zu raten.
7. Nach jeder Phase muss das Spiel startbar und spielbar sein.

---

## 1. Produkt

Rundenbasierter Taktik-Shooter für LAN-Partys mit Waffenkauf pro Runde, dazu Gun Game, TTT und Prop Hunt. Komplett modbar.

**Muss**

- Läuft auf Windows, Linux und macOS, gemischt auf demselben Server
- Nur LAN, funktioniert vollständig ohne Internet und ohne Account
- Server mit wenigen Klicks hosten, andere finden ihn automatisch
- Alle Spielregeln beim Hosten einstellbar
- Mods können alles: Maps, Charaktere, Waffen, Skins und eigene Spielmechaniken
- Mods des Hosts werden beim Verbinden automatisch an alle Mitspieler verteilt
- Bots mit einstellbarer Anzahl
- Einfache Textmenüs mit Zifferntasten
- 39 Waffen im Endausbau
- Öffentliches Repository

**Nicht bauen**

- Android, iOS, Konsole, Web
- Online-Matchmaking, Accounts, Ranglisten, Echtgeld-Shop, freischaltbare Skins, Battle Pass (kostenlose Skins über Mods sind erwünscht)
- Anti-Cheat-Software, Einzelspieler-Kampagne
- Inhalte aus Counter-Strike oder anderen Spielen (Namen, Modelle, Maps, Sounds, Logos)

---

## 2. Technik

| Thema | Vorgabe |
|---|---|
| Engine | **Godot 4 (festgelegt)**, aktuelle stabile Version, .NET-Ausgabe |
| Sprache | C# für Kern und Client |
| Mod-Skripte | **Lua und C# (festgelegt)**. Standard ist Lua in einer Sandbox (reine C#-Implementierung bevorzugen, z. B. MoonSharp, Eignung vorher prüfen). C#-Mods nur nach manueller Installation, siehe Kapitel 9 |
| Netzwerk | UDP über ENet, Server entscheidet alles |
| Daten | JSON mit Schema-Prüfung |
| Tests | Unit-Tests für die Spiellogik, Integrationstests ohne Grafik |
| CI | GitHub Actions: Build und Tests für alle drei Systeme |
| Lizenz | Code **GPL-3.0 (festgelegt)**, eigene Assets CC0 *(Annahme)*. Nur GPL-kompatible Bibliotheken verwenden |

### Codestil

- Private Felder immer `m_` + PascalCase: `m_Engine`, `m_RoundTimer`
- Bezeichner und Kommentare auf Englisch
- **Kein sichtbarer Text im Code.** Alle Texte über Loca-Keys, Sprachen: Deutsch und Englisch
- Spiellogik ohne Abhängigkeit zu Godot, damit sie testbar bleibt
- Keine festen Zahlen für Spielregeln im Code, alles kommt aus Daten oder Einstellungen

### Repository

```text
README.md  LICENSE  CONTRIBUTING.md  ASSETS.md
docs/              Entscheidungen, Mod-Anleitung, Testanleitungen
src/Core/          Spiellogik ohne Godot
src/Net/           Netzwerk, Serversuche
src/ModApi/        Mod-Schnittstelle, Lua-Sandbox
src/Game/          Godot-Client, Menüs, Eingabe, Darstellung
mods/base/         Grundspiel als Mod
mods/fun/          Spaßwaffen
mods/examples/     Beispiel-Mods
tests/
```

**Team (festgelegt):** Zuerst arbeitet eine Person allein, das Repository ist aber von Anfang an öffentlich und für Mitwirkende offen.

- Entwicklung über Branches und Pull Requests, `main` bleibt immer baubar.
- `CONTRIBUTING.md` kurz halten: bauen, testen, Codestil, Lizenz der Beiträge (Code GPL-3.0, Assets mit Herkunftsnachweis).
- Vorlagen für Fehlerberichte, Ideen und Pull Requests anlegen.
- Einträge aus `docs/ASSETLISTE.md` so beschreiben, dass Außenstehende sie ohne Rückfragen übernehmen können.
- README auf Englisch, mit kurzem deutschen Abschnitt.

`ASSETS.md` nennt Herkunft und Lizenz jeder Datei. Keine Schlüssel oder Passwörter einchecken.

---

## 3. Architektur

```text
Community-Mods
Grundspiel als Mod (Waffen, Maps, Modi)
Mod-Schnittstelle (Daten, Ereignisse, Lua)
Kern (Netzwerk, Physik, Eingabe, Darstellung)
```

**Wichtigste Regel:** Das Grundspiel ist selbst eine Mod. Der Kern kennt keine „Bombe“, keinen „Verräter“ und keinen konkreten Modus, nur diese Bausteine:

Runden/Phasen · Teams · Rollen (öffentlich/geheim) · Geld/Punkte · Shop · Respawn · Inventar · Waffen auf der Map · Zonen · Interaktion · Modellwechsel · Bots

Ein Modus aktiviert und kombiniert Bausteine. Fehlt ihm etwas, wird die Schnittstelle erweitert, kein Sonderfall im Kern eingebaut.

---

## 4. Spielmechanik

First Person, 2–32 Spieler einschließlich Bots (Standard beim Hosten: 16). Laufen, leise gehen, ducken, springen. 100 HP ohne automatische Heilung. Rüstung und Helm. Trefferzonen Kopf, Oberkörper, Bauch, Beine. Festes Rückstoßmuster je Waffe, ungenau in Bewegung. Nach dem Tod zuschauen.

Geheime Informationen (z. B. Rollen) sendet der Server nur an Clients, die sie kennen dürfen.

### 4.1 Taktik (Hauptmodus)

Angreifer platzieren ein Zielobjekt oder schalten alle aus. Verteidiger verhindern das oder entschärfen.

| Regel | Standard |
|---|---|
| Kaufphase | 15 s, Spieler stehen fest |
| Kaufen danach | noch 20 s in der Kaufzone |
| Rundenzeit | 105 s |
| Explosion nach Platzieren | 40 s |
| Entschärfen | 10 s, mit Kit 5 s |
| Rundenende | 5 s |
| Sieg | zuerst 9 Runden, Seitenwechsel nach 8 |
| Kurzvariante | zuerst 5 Runden, Seitenwechsel nach 4 |

- Zeit abgelaufen ohne platziertes Objekt: Verteidiger gewinnen.
- Ist das Objekt platziert, müssen die Verteidiger auch dann entschärfen, wenn alle Angreifer tot sind.

| Geld | Standard |
|---|---|
| Startgeld | 800 (auch nach Seitenwechsel) |
| Sieg | 3.000 |
| Niederlage | 1.500, je weitere in Folge +500, max. 3.000 |
| Kill | 300, je Waffe änderbar |
| Platziert / entschärft | 300 |
| Maximum | 12.000 |

Überlebende behalten ihre Ausrüstung. Tote lassen die Waffe fallen. Kaufen für Mitspieler ist möglich.

### 4.2 Gun Game

- Jeder Kill gibt die nächste Waffe, Reihenfolge aus 20 Waffen, letzter Kill mit dem Messer gewinnt.
- Sofortiger Respawn, kein Shop.
- Messer-Kill stuft das Opfer eine Waffe zurück.
- Varianten: Team, zufällige oder umgekehrte Reihenfolge.

### 4.3 TTT

- Geheime Rollen: Unschuldige, Verräter, Detektiv. Etwa 1 Verräter je 4 Spieler, 1 Detektiv ab 8 Spielern.
- Verräter kennen sich gegenseitig und gewinnen, wenn alle anderen tot sind. Bei Zeitablauf gewinnen die Unschuldigen.
- Leichen untersuchen zeigt Rolle, Waffe und Todeszeitpunkt.
- Eigene Shops mit Punkten für Verräter und Detektive. Waffen liegen auf der Map.
- Rolle nur auf Tastendruck anzeigen, ohne auffällige Farben (alle sitzen im selben Raum).

### 4.4 Prop Hunt

- Versteckte verwandeln sich in Gegenstände der Map und sehen sich in Third Person. Sucher finden sie.
- 30 s Vorsprung mit schwarzem Bild für Sucher.
- Schuss auf falschen Gegenstand kostet den Sucher Leben.
- Versteckte geben regelmäßig ein Geräusch von sich. Leben abhängig von der Größe.
- Danach Seitenwechsel.

### 4.5 Deathmatch

Einzeln oder Team, sofortiger Respawn, Sieg nach Kills oder Zeit. Dient als erster spielbarer Modus.

---

## 5. Waffen

Preise sind Startwerte. Schaden, Feuerrate, Magazin, Rückstoß, Durchschlag, Tempo und Lautstärke legst du passend zur Rolle fest. **Fett = Phase 2** (8 Waffen), *kursiv = zusätzlich bis Gun Game* (insgesamt 20). Namen sind Arbeitstitel.

| Taste | Klasse | Waffen und Preise |
|:---:|---|---|
| 1 | Pistolen | **Standard 200**, schallgedämpft 300, *Dreischuss 400*, *Doppelpistolen 500*, vollautomatisch 700, **schwerer Revolver 800** |
| 2 | Schrotflinten | *Abgesägt 1.000*, **Pump-Action 1.200**, halbautomatisch 1.700, vollautomatisch 2.000 |
| 3 | Maschinenpistolen | *Billig 1.000*, **Kompakt 1.200**, schallgedämpft 1.500, *hohe Feuerrate 1.700*, großes Magazin 2.000, durchschlagsstark 2.300 |
| 4 | Sturmgewehre | *Günstig A 1.800*, Günstig B 2.000, **Allrounder 2.700**, **hoher Schaden 2.900**, schallgedämpft 3.000, *Dreischuss 2.300*, mit Visier 3.300 |
| 5 | Präzisionsgewehre | *Leichtes Repetiergewehr 1.700*, Unterhebel 2.000, *halbautomatisch A 3.500*, halbautomatisch B 4.000, **schweres Scharfschützengewehr 4.700** |
| 6 | Maschinengewehre | *Leicht 2.500*, *mittel 4.000*, schwer mit Anlaufzeit 5.200 |
| 7 | Nahkampf und Spezial | **Messer (immer dabei)**, *Machete 100*, Brechstange 200, Axt 300, Elektroschocker 200, Armbrust 1.500, Granatwerfer 3.500, Flammenwerfer 4.000 |
| 8 | Granaten | Splitter, Blend, Rauch, Brand, Köder, Haftladung (200–600) |
| 9 | Ausrüstung | Weste, Helm, Entschärfungskit (400–1.000) |

- Die Standardpistole gehört zur Startausrüstung.
- Armbrust, Granatwerfer und Flammenwerfer sind im Taktik-Modus standardmäßig gesperrt.
- Splitter-, Blend- und Rauchgranate, Weste, Helm und Kit gehören zu Phase 4, die übrigen Granaten zu Phase 9.
- **Stil (festgelegt):** Die 39 Waffen sind realistisch angelehnt, mit erfundenen Namen und eigenem Design. Keine echten Hersteller, Modellnamen oder Logos.
- **Spaßwaffen (festgelegt):** Zusätzlich 3 bis 5 Stück als eigene mitgelieferte Mod `mods/fun`, z. B. Konfettikanone oder Gummihuhn. Nur für Gun Game, Deathmatch und andere Party-Modi, im Taktik-Modus gesperrt, vom Host abschaltbar. Bau erst in Phase 9, nachdem die 8 Grundwaffen endgültige Grafik haben.
- Eine normale neue Waffe darf **nur Daten und Assets** brauchen, keinen Code.

---

## 6. Menüs

Schlichte Textmenüs, komplett mit Ziffern bedienbar, ohne Animationen.

- `1`–`9` wählt, `0` geht zurück oder schließt. Maximal 9 Einträge pro Seite und 2 Ebenen.
- Ziffern bleiben immer gleich. Gesperrtes wird grau und rückt nicht auf.
- Bei mehr als 9 Einträgen (durch Mods) blättert `9` weiter.
- Maus funktioniert zusätzlich, ist aber nie nötig.
- Im Spiel links am Rand, das Spiel bleibt sichtbar. Ausgelegt auf 1920×1080.
- Mods legen eigene Menüs über dieselbe Schnittstelle an.

**Hauptmenü:** Spiel suchen (LAN) · Spiel erstellen · Mods · Optionen · Beenden

**Standardtasten (änderbar):** `B` Kaufen · `M` Team · `Y`/`X`/`C` Funksprüche · `N` Abstimmung · `Tab` Punktestand

```text
  WAFFEN KAUFEN               $ 4.300

  1. Pistolen
  2. Schrotflinten
  3. Maschinenpistolen
  4. Sturmgewehre
  5. Präzisionsgewehre
  6. Maschinengewehre
  7. Nahkampf und Spezial
  8. Granaten
  9. Ausrüstung

  0. Schließen
```

`B` `4` `3` kauft also immer den Allrounder. Schnelltasten: letzter Kauf, Weste und Helm.

---

## 7. LAN

### Hosten

Direkt aus dem Spiel, der Host spielt mit. Erste Seite: Name, Modus, Maps, Spieler, Bots, Startgeld, Passwort, Mods. Alles ist vorausgefüllt, „Starten“ genügt. Die letzten Werte werden gespeichert.

### Spielerzahl und dedizierter Server

- **Ziel: 32 Spieler** auf einem vom Mitspieler gehosteten Server.
- **Mehr offenhalten:** 32 ist ein Standardlimit in den Einstellungen, keine Konstante im Code. Spieler-IDs, Netzwerkformat und Menüs dürfen nicht auf 32 begrenzt sein. Über 32 warnt das Spiel und empfiehlt einen dedizierten Server.
- **Dedizierter Server:** Programm ohne Grafik für einen eigenen Rechner, vorrangig Linux und Windows. Dieselben Einstellungen als JSON, Steuerung über die Konsole, auch er nimmt nur Verbindungen aus dem LAN an.
- **Von Phase 1 an trennen:** Der Server läuft als eigenes Modul ohne Bezug zu Grafik, Ton oder Eingabe. Wer selbst hostet, startet genau dieses Modul mit. So gibt es nur einen Servercode.
- Der dedizierte Server startet ab Phase 1 für automatische Tests, für Nutzer fertig ist er in Phase 10.
- Netzlast begrenzen: nur Änderungen senden, weit entfernte Spieler seltener aktualisieren. Tickzeit und Bandbreite messen und anzeigen.

### Finden

- Automatische Liste per UDP-Broadcast auf **allen** aktiven Netzwerkkarten, neue Server erscheinen nach höchstens 2 s.
- Anzeige: Name, Modus, Map, Spieler, Ping, Mods, Passwort, Abweichungen vom Standard.
- Volle Server und falsche Versionen anzeigen, aber mit Grund sperren.
- Als Notlösung IP von Hand eingeben. Die Lobby des Hosts zeigt seine IP groß an.
- Blockiert die Firewall, verständlich erklären, was zu tun ist.

### Nur LAN

Der Server nimmt nur Verbindungen von Loopback und aus den Subnetzen der eigenen Netzwerkkarten an. Kein UPnP, keine Portfreigabe, keine Verbindung zu Internetdiensten.

### Netzcode

64 Ticks pro Sekunde (einstellbar). Eigene Bewegung wird vorausberechnet und vom Server korrigiert, andere Spieler werden interpoliert, Treffer mit Latenzausgleich geprüft. Clients senden nur Eingaben, der Server prüft alle Werte. Wiederbeitritt stellt Geld und Punktestand her.

Godot bringt Vorausberechnung und Rollback nicht mit. In Phase 1 kurz vergleichen und die Entscheidung notieren: netfox (Add-on in GDScript, C#-Anbindung NetfoxSharp experimentell) oder eigene Umsetzung in C#. Den Netzcode hinter einer Schnittstelle kapseln.

---

## 8. Servereinstellungen

Jede Regel ist eine Einstellung mit Typ, Standardwert, Minimum und Maximum, **einmal** definiert. Menü, JSON-Datei und Prüfung entstehen daraus automatisch. Mods definieren eigene Einstellungen auf demselben Weg.

| Bereich | Einstellungen |
|---|---|
| Maps | Auswahl, Reihenfolge/Zufall, Wechselregel, Abstimmung |
| Geld | alle Werte aus 4.1, unbegrenztes Geld |
| Bots | Anzahl, fest oder auffüllend, Stärke, Teamverteilung, Waffen |
| Runden | alle Werte aus 4.1 |
| Waffen | einzelne oder Klassen sperren, Preise, Startausrüstung |
| Spieler | Maximum, Leben, Eigenbeschuss, Teamausgleich, Respawn |
| Welt | Schwerkraft, Tempo, Fallschaden |
| Server | Name, Passwort, Mods, Zuschauer |

- Voreinstellungen als JSON speichern, laden und weitergeben. Mitliefern: Standard, Kurz, Viel Geld, Nur Pistolen.
- Geänderte Werte markieren, Zurücksetzen möglich.
- Änderungen im laufenden Spiel gelten ab der nächsten Runde.

### Bots

- Stärken: leicht, mittel, schwer, gemischt.
- „Auffüllen“: Kommt ein Mensch dazu, geht ein Bot.
- Bots laufen über ein Navigationsnetz, kaufen selbst ein, beachten gesperrte Waffen und verfolgen das Missionsziel.
- Unterstützt in Deathmatch, Taktik und Gun Game. In TTT und Prop Hunt ist die Einstellung gesperrt.
- Bots nutzen dieselben Eingaben wie Spieler, kein Schummeln durch Wände.

---

## 9. Modding

```text
mods/meine-mod/
  mod.json   weapons/   characters/   skins/   gamemodes/   maps/
  assets/    scripts/   ui/           loca/
```

```json
{
  "id": "meine-mod",
  "version": "1.0.0",
  "apiVersion": "1",
  "nameKey": "mod.meine-mod.name",
  "dependencies": ["base"]
}
```

```json
{
  "id": "meine-mod:rifle_heavy",
  "nameKey": "weapon.rifle_heavy.name",
  "class": "rifle",
  "price": 2900,
  "damage": 34,
  "fireRateRpm": 600,
  "magazine": 30,
  "killReward": 300
}
```

### Was Mods können müssen

| Bereich | Umfang | Braucht Lua? |
|---|---|:---:|
| **Maps** | Geometrie, Licht, Geräusche, Markierungen, bewegliche Teile (Türen, Aufzüge, Schalter) | nur für Sonderlogik |
| **Charaktere** | Modell, Animationen, Stimme, Arme in der Ich-Ansicht, optional eigene Werte | nein |
| **Waffen** | Modell, Animationen, Sounds, Werte, Rückstoß, Feuermodi, Geschosse | nur für neue Funktionsweisen |
| **Skins** | Texturen, Farben und Materialien für Waffen und Charaktere | nein |
| **Spielmechaniken** | neue Modi, Rollen, Fähigkeiten, Gegenstände, Fahrzeuge, Bewegungsarten, Siegbedingungen | ja |
| **Oberfläche** | HUD-Elemente, Menüs, Symbole, Töne | teilweise |

Mods können vorhandene Inhalte ergänzen, ändern oder ersetzen. Auch das komplette Grundspiel lässt sich austauschen.

**Charaktere**

- Ein dokumentiertes Standardskelett, damit alle Animationen und Waffen mit jedem Modell funktionieren.
- Trefferzonen kommen standardmäßig vom Spiel, nicht vom Modell. So bringt ein kleines Modell keinen Vorteil. Ein Modus darf eigene Trefferzonen und Größen ausdrücklich erlauben.
- Teams müssen erkennbar bleiben, z. B. über eine Teamfarbe.

**Skins**

- Rein optisch, ohne Einfluss auf Werte. Alle sind sofort frei wählbar.
- Auswahl über ein Textmenü, die Wahl wird gespeichert und an alle Mitspieler übertragen.
- Verfügbar sind die Skins aus den aktiven Mods des Servers. Der Host kann Skins abschalten.
- Jeder Spieler kann fremde Skins bei sich ausblenden.

**Spielmechaniken**

Die Lua-Schnittstelle muss dafür mindestens bieten:

- Eigene Objekte mit Zustand erzeugen, bewegen, übers Netz abgleichen und löschen
- Eigene Eingabeaktionen, deren Tasten der Spieler ändern kann
- Timer, Strahltests, Bereichsabfragen, Kräfte
- Bewegung anpassen (Tempo, Sprunghöhe, Doppelsprung, Schwerkraft)
- Leben, Schaden, Inventar, Geld, Teams und Rollen lesen und ändern
- HUD, Menüs, Sounds und Effekte ansteuern
- Eigene Ereignisse, über die Mods miteinander arbeiten

Spielentscheidend ist immer das Skript auf dem Server. Clientskripte sind nur für Anzeige und Effekte da.

**Konflikte:** Die Ladereihenfolge folgt Abhängigkeiten, danach der Reihenfolge des Hosts. Ändern zwei Mods dasselbe, wird das vor dem Start angezeigt.

**Beispiel-Mods (Pflicht, zugleich Test der Schnittstelle):** je eine Map, ein Charakter, eine Waffe, ein Skin und eine Mechanik (Enterhaken oder Doppelsprung).

**Ereignisse:** `MatchStart`, `MatchEnd`, `RoundStart`, `PhaseChanged`, `RoundEnd`, `PlayerJoin`, `PlayerSpawn`, `PlayerDamage`, `PlayerDeath`, `WeaponFired`, `WeaponPickup`, `WeaponDropped`, `BuyRequest`, `ItemBought`, `ObjectInteract`, `ZoneEntered`, `ZoneLeft`. Schaden und Kaufanfragen kann ein Skript ändern oder abbrechen.

### Automatische Verteilung (Pflicht)

Nur der Host muss Mods installieren. Wer beitritt, bekommt alles Nötige automatisch, **ohne Nachfrage, ohne Internet und ohne Neustart des Spiels**.

**Ablauf**

1. Der Server schickt die Liste seiner aktiven Mods mit Version, Größe und SHA-256 je Datei.
2. Der Client vergleicht sie mit seinem Cache und fordert nur fehlende Dateien an.
3. Übertragung mit Fortschrittsanzeige: Mod, Prozent, Restzeit. Abbrechen ist jederzeit möglich.
4. Prüfsummen und Sicherheitsregeln prüfen, dann laden und beitreten.
5. Beim Verlassen werden die Mods deaktiviert. Eigene Mods des Spielers bleiben unverändert.

**Anforderungen**

- Getrennter Kanal mit einstellbarer Bandbreite, damit laufende Spiele nicht ruckeln.
- Mehrere Clients gleichzeitig versorgen, abgebrochene Übertragungen fortsetzen.
- Dateien nach Prüfsumme im Cache ablegen. Beim zweiten Beitritt wird nichts erneut geladen, verschiedene Versionen stören sich nicht.
- Cache mit einstellbarer Maximalgröße, lange Unbenutztes wird zuerst gelöscht.
- Aktiviert der Host zwischen zwei Matches eine neue Mod oder Map, wird sie an alle verteilt. Das nächste Match startet, wenn alle fertig sind oder eine einstellbare Wartezeit abläuft. Nachzügler treten danach bei.
- Die Serverliste zeigt vor dem Beitritt Anzahl und Downloadgröße der fehlenden Mods.
- Größenlimit je Mod und insgesamt, einstellbar.
- Schlägt etwas fehl: verständliche Meldung mit dem Namen der Mod und „Erneut versuchen“.
- Auch der dedizierte Server verteilt Mods.

**Verteilung zwischen den Clients (Phase 8)**

Clients laden Mod-Teile auch voneinander, damit der Host nicht alles selbst senden muss. Prinzip wie BitTorrent, aber nur innerhalb des Servers und des LAN.

- Dateien in Blöcke teilen (Richtwert 1 MB), jeder Block mit eigener SHA-256-Prüfsumme.
- Die Liste aller Blöcke und Prüfsummen kommt **immer vom Host**. Woher ein Block stammt, ist dann egal: Passt die Prüfsumme nicht, wird er verworfen und woanders geholt.
- Der Host koordiniert, welcher Client welche Blöcke hat. Seltene Blöcke werden zuerst verteilt, damit der Host jeden Block möglichst nur einmal senden muss.
- Clients bieten schon während des eigenen Downloads fertige Blöcke an.
- Wer die Mod bereits im Cache hat, hilft sofort mit.
- Clients geben nur Blöcke der aktiven Mods dieses Servers heraus, nur an Teilnehmer dieses Servers, niemals andere Dateien.
- Wer gerade spielt, sendet nur mit stark begrenzter Bandbreite. Jeder kann das Mitverteilen abschalten.
- **Rückfall:** Ist ein Client nicht erreichbar (Firewall, WLAN) oder zu langsam, kommt der Block von einem anderen oder direkt vom Host. Der Beitritt darf daran nie scheitern.
- Zuerst prüfen, ob eine etablierte Bibliothek mit passender Lizenz geeignet ist, bevor etwas Eigenes gebaut wird. Öffentliche Tracker, DHT und Internetzugriff müssen abgeschaltet sein.

### C#-Mods (Phase 8)

Für Mods, denen Lua nicht reicht. C# lässt sich im selben Prozess nicht absichern, deshalb gelten eigene Regeln:

- **Nie automatisch verteilen**, weder vom Host noch zwischen Clients. Installation nur von Hand in einen eigenen Ordner.
- Vor dem ersten Aktivieren warnen, dass die Mod vollen Zugriff auf den Rechner hat. Die Zustimmung gilt nur für genau diese Datei (SHA-256). Ändert sie sich, wird erneut gefragt.
- Standardmäßig sind C#-Mods ausgeschaltet.
- `mod.json` gibt an, wo die Mod läuft:
  - `server`: Nur der Host braucht sie, Mitspieler müssen nichts installieren.
  - `both`: Jeder braucht sie. Fehlt sie, zeigt der Client vor dem Beitritt Name, Version und Prüfsumme an.
- Assets und Lua-Teile einer C#-Mod dürfen automatisch verteilt werden, die DLL nicht.
- C#-Mods nutzen dieselbe öffentliche Schnittstelle (`src/ModApi`) wie Lua. Tiefere Eingriffe sind möglich, aber ohne Garantie bei Updates.
- Das Grundspiel und die Beispiel-Mods bleiben bei Daten und Lua, damit die Lua-Schnittstelle vollständig bleibt. Dazu kommt eine einzelne C#-Beispiel-Mod.

**Sicherheit (Pflicht)**

- Lua ohne Zugriff auf Dateien, Netzwerk, Prozesse, Reflection oder beliebige C#-Typen. Nur ausdrücklich freigegebene Funktionen.
- Limits für Rechenzeit und Speicher.
- Vom Host dürfen nur Daten, Lua und Assets kommen, niemals DLLs oder ausführbare Dateien. Godot-Szenen und -Ressourcen können Skripte enthalten, deshalb vom Host nur neutrale Formate laden (glTF, PNG, OGG, JSON).
- Entpacken gegen Pfade außerhalb des Zielordners und übergroße Archive absichern.
- Dafür automatische Tests mit bösartigen Beispiel-Mods schreiben.

**Regeln:** kein plattformabhängiger Code, Dateinamen klein geschrieben, verständliche Fehlermeldungen in der Konsole, Neuladen im laufenden Spiel.

---

## 10. Maps und Grafik

- **Realistischer Stil (festgelegt):** PBR-Materialien, glaubwürdige Proportionen, stimmiges Licht. Gegner müssen trotzdem gut erkennbar sein: ruhige Hintergründe, keine zu dunklen Ecken, erkennbare Teamfarben.
- **Grafikstufen:** Niedrig, Mittel, Hoch. Niedrig schaltet teure Effekte ab und verkleinert Texturen, darf aber keinen Sichtvorteil bringen (z. B. durch fehlenden Rauch).
- **Zielhardware *(Annahme)*:** 60 FPS in 1920×1080 auf Mittel mit einer Grafikkarte der Klasse GTX 1060, auf Niedrig mit aktueller integrierter Grafik.
- **Assets nicht selbst vortäuschen:** Realistische Modelle, Animationen und Sounds kannst du nicht in guter Qualität erzeugen. Baue mit Platzhaltern in korrekter Größe und führe in `docs/ASSETLISTE.md`, was fehlt: Zweck, Maße, Polygon- und Texturbudget, Format, Ankerpunkte.
- **Quellen:** Nur Assets, deren Lizenz das Weitergeben der Rohdateien im öffentlichen Repository erlaubt, bevorzugt CC0. Lizenz bei jeder Datei einzeln prüfen. Pakete aus Asset-Stores sind meist nicht erlaubt.
- **Richtwerte:** Waffe in Ich-Ansicht bis 30.000 Dreiecke, Figur bis 25.000, jeweils mit Detailstufen für die Entfernung. Texturen meist 2K.
- **In Phase 3 prüfen:** Zur Laufzeit geladene Mod-Texturen müssen im Grafikspeicher komprimiert sein (z. B. KTX2), und Maps aus Mods brauchen gutes Licht ohne Godot-Editor. Lösung notieren.
- Große Dateien über Git LFS, dabei Speicher- und Bandbreitenlimits des Anbieters beachten.
- Zuerst einfache Platzhalter aus Grundformen und selbst erzeugte Sounds. Assets müssen später ohne Codeänderung austauschbar sein.
- Maps in einem neutralen Format (glTF plus JSON) mit Markierungen: Spawn, Kaufzone, Zielbereich, Waffenspawn, Prop.
- Das Navigationsnetz wird beim Laden oder Exportieren automatisch erzeugt.
- Maps nennen eine empfohlene Spielerzahl. Mindestens die Taktik-Map muss für 32 Spieler groß genug sein.
- Drei Maps: kleine Arena (Phase 2), Taktik-Map mit zwei Zielbereichen (Phase 4), Map mit vielen Gegenständen (Phase 7).

---

## 11. Phasen und Abnahme

| Phase | Inhalt | Fertig, wenn … |
|:---:|---|---|
| 1 | Projekt, CI, Hosten, Serversuche, Bewegung, ein Testschuss | zwei Instanzen sich ohne IP-Eingabe finden, verbinden, bewegen und treffen; Adressen außerhalb des LAN abgelehnt werden; Builds für alle drei Systeme entstehen |
| 2 | Deathmatch, 8 Waffen, Arena, Menüs, Loca | ein Match vollständig läuft; ein automatischer Test mit 32 simulierten Clients 60 min ohne Absturz läuft und der Server dabei 64 Ticks hält (Testrechner angeben) |
| 3 | Mod-Lader, JSON, Ereignisse, Lua-Sandbox, Charaktere, Skins, einfache Mod-Verteilung | Waffen, Map und Deathmatch nur aus `mods/base` kommen; Beispiel-Mods für Map, Charakter, Waffe und Skin ohne Code funktionieren; die Beispiel-Mechanik nur mit Lua läuft; Sandbox-Tests bestehen; ein Client ohne Mods beitritt und alles automatisch vom Host erhält |
| 4 | Taktik-Modus, Kaufmenü, Geld, Granaten, Ausrüstung | ein Match mit Seitenwechsel bis zum Sieg läuft; alle Geldregeln durch Tests abgedeckt sind |
| 5 | Bots, alle Servereinstellungen, Voreinstellungen | ein Match gegen 5 Bots läuft; jede Regel aus Kapitel 8 im Menü und per JSON änderbar ist |
| 6 | Gun Game, 20 Waffen | der Modus nur die Mod-Schnittstelle nutzt |
| 7 | TTT, Prop Hunt | beide ohne Sonderfall im Kern laufen; geheime Rollen nicht an falsche Clients gesendet werden |
| 8 | Mod-Verteilung vollständig (Verteilung zwischen Clients, Cache, Fortsetzen, Bandbreite, Wechsel zwischen Matches), C#-Mods | 8 Clients gleichzeitig eine 200-MB-Mod laden und der Host dabei höchstens das Doppelte der Modgröße sendet; ein beschädigter Block erkannt und neu geholt wird; der Beitritt auch ohne erreichbare Clients klappt; ein abgebrochener Client fortsetzt und der zweite Beitritt nichts mehr lädt; eine C#-Mod nie automatisch übertragen wird und eine reine Server-Mod ohne Installation bei den Clients läuft |
| 9 | Alle 39 Waffen, restliche Granaten, Spaßwaffen-Mod | alle Waffen spielbar sind und eine Statistik je Waffe vorliegt; mindestens die 8 Waffen aus Phase 2 und die Taktik-Map endgültige Grafik haben |
| 10 | Feinschliff, Mod-Anleitung, dedizierter Server, fertige Downloads | ein Neuling in unter 2 min einem Spiel beitritt; der dedizierte Server mit Anleitung auf Linux und Windows läuft; ein Lasttest mit 64 simulierten Clients dokumentiert ist |

---

## 12. Annahmen

Diese Punkte sind noch nicht endgültig entschieden. Arbeite mit der Annahme und halte sie leicht änderbar.

| Punkt | Annahme |
|---|---|
| Name | „SubnetZero“. Es gibt bereits ein kleines Browserspiel „Subnet Zero“ auf itch.io, eine Umbenennung ist also möglich. Den Anzeigenamen nur an einer Stelle festlegen |
| Zielhardware | siehe Kapitel 10 |
| Lizenz der Assets | CC0 für eigene Assets |

---

**Start:** Lies alles, nenne höchstens fünf wirklich blockierende Fragen oder Widersprüche und beginne dann mit Phase 1.
