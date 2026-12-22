# SubnetZero – Spielkonzept

> **Status:** Ideensammlung, Version 0.13. Reines Konzept, noch keine Umsetzung.
> **Name:** SubnetZero (vorläufig)
>
> **Legende:** ✅ = festgelegt · 💡 = Vorschlag · ❓ = offen

---

## 1. Kurzfassung

Ein rundenbasierter Taktik-Shooter für LAN-Partys mit Waffenkauf pro Runde. Neben dem klassischen Modus gibt es Party-Modi wie Gun Game, TTT und Prop Hunt. Das ganze Spiel ist offen für Mods.

**Leitidee 💡:** *Das Grundspiel ist selbst nur eine Mod.* Waffen, Maps und Modi des Hauptspiels nutzen genau die Schnittstellen, die auch Modder bekommen. Fehlt dort etwas, fällt es uns sofort selbst auf.

### Festgelegt ✅

- LAN-Shooter in der Art von Counter-Strike
- Waffenkauf pro Runde
- Breite Auswahl an Waffen
- Einfache Menüs im Stil von Counter-Strike 1.6
- Server mit wenigen Klicks hosten, nur im LAN, und von anderen leicht zu finden
- Beim Erstellen eines Servers ist alles einstellbar: Maps, Geld, Anzahl der Bots und mehr
- Das Spiel liegt in einem öffentlichen Repository
- Läuft auf Windows, Linux und macOS
- Weitere Spielmodi: Gun Game, TTT, Prop Hunt
- Komplett offen für Mods: eigene Maps, Charaktere, Waffen, Skins und Spielmechaniken
- Mods des Hosts werden beim Verbinden automatisch verteilt, auch von Client zu Client

### Grundsätze 💡

1. **In zwei Minuten im Spiel:** starten, Server in der Liste sehen, beitreten.
2. **Ohne Internet spielbar:** kein Account, kein Launcher, kein Online-Zwang.
3. **Skalierbare Grafik:** realistisch auf guten Rechnern, mit niedriger Stufe auch auf schwächeren spielbar.
4. **Können zählt:** keine Freischaltungen, alle haben die gleichen Möglichkeiten.
5. **Der Host bestimmt:** Regeln, Mods und Maps sind pro Server frei einstellbar.

### Bewusst nicht dabei 💡

- Matchmaking, Ranglisten, Online-Accounts
- Echtgeld-Shop, Battle Pass, freischaltbare Skins (kostenlose Skins über Mods sind erwünscht)
- Android (vorerst zurückgestellt, siehe Ideenspeicher)
- Kernel-Anti-Cheat (auf einer LAN sitzt man nebeneinander)
- Einzelspieler-Kampagne

---

## 2. Gameplay-Grundlagen

| Thema | Vorschlag 💡 |
|---|---|
| Perspektive | First Person (Prop Hunt: Third Person für Versteckte) |
| Spielerzahl ✅ | 2–32, mehr bleibt möglich (dann mit dediziertem Server) |
| Leben | 100 HP, keine automatische Heilung |
| Rüstung | Weste und Helm, kaufbar |
| Bewegung | Laufen, leise gehen, ducken, springen |
| Schießen | Rückstoßmuster pro Waffe, ungenau beim Laufen |
| Trefferzonen | Kopf, Oberkörper, Bauch, Beine |
| Nach dem Tod | Zuschauen bis Rundenende (je nach Modus Respawn) |
| Bots | Anzahl und Stärke pro Server einstellbar (Kapitel 6) |

### Menüs ✅ einfach wie in CS 1.6

Schlichte Textmenüs, die sich komplett mit den Zifferntasten bedienen lassen. Kein Karussell, keine Animationen, keine Wartezeit.

**Regeln 💡**

- Jeder Eintrag hat eine feste Ziffer: `1`–`9` wählt aus, `0` geht zurück oder schließt.
- Höchstens 9 Einträge pro Seite und höchstens 2 Ebenen.
- Die Ziffern ändern sich nie, damit man sie blind lernen kann. Gesperrtes wird grau, rückt aber nicht auf.
- Die Maus funktioniert zusätzlich, ist aber nie nötig.
- Im Spiel liegt das Menü links am Rand, das Spiel bleibt sichtbar.
- Ausgelegt auf Full HD (1920×1080).

**Hauptmenü**

```text
  Spiel suchen (LAN)
  Spiel erstellen
  Mods
  Optionen
  Beenden
```

**Menüs im Spiel**

| Menü | Taste 💡 | Inhalt |
|---|:---:|---|
| Kaufen | B | Waffen, Granaten, Ausrüstung |
| Team | M | Angreifer, Verteidiger, automatisch, zuschauen |
| Funksprüche | Y / X / C | Kurze Befehle und Meldungen |
| Abstimmung | N | Nächste Map, nächster Modus |
| Punktestand | Tab | Nur Anzeige |

Mods können über dieselbe Schnittstelle eigene Menüs anlegen, z. B. den Verräter-Shop in TTT. So sehen alle Menüs gleich aus und bedienen sich gleich.

---

## 3. Hauptmodus: Taktik mit Waffenkauf

Zwei Teams, Angreifer gegen Verteidiger. Angreifer platzieren ein Zielobjekt oder schalten alle aus. Verteidiger verhindern das oder entschärfen.

### Rundenablauf 💡

| Phase | Dauer | Was passiert |
|---|---|---|
| Kaufphase | 15 s | Spieler stehen fest, Kaufmenü offen |
| Kampfphase | 1:45 min | Kaufen noch 20 s in der Kaufzone möglich |
| Objekt platziert | 40 s | Entschärfen dauert 10 s, mit Kit 5 s |
| Rundenende | 5 s | Ergebnis, Geld, bester Spieler |

- Gewonnen hat, wer zuerst **9 Runden** hat, Seitenwechsel nach 8 Runden.
- Kurzvariante für zwischendurch: zuerst 5 Runden, Seitenwechsel nach 4.
- Bei Gleichstand (8:8 oder 4:4) entscheidet eine letzte Runde.

### Wirtschaft 💡

Startwerte zum Ausprobieren, alle per Konfiguration änderbar:

| Ereignis | Geld |
|---|---|
| Startgeld | 800 |
| Runde gewonnen | 3.000 |
| Runde verloren | 1.500, je weitere Niederlage in Folge +500 (max. 3.000) |
| Kill | 300 (abhängig von der Waffe) |
| Objekt platziert / entschärft | 300 |
| Maximum | 12.000 |

- Wer überlebt, behält seine Ausrüstung.
- Wer stirbt, lässt die Waffe fallen, andere können sie aufheben.
- Waffen können für Mitspieler gekauft werden.

### Waffenarsenal ✅ breite Auswahl, 💡 konkrete Liste

Ziel sind **39 Waffen** plus 6 Granaten. Jede Waffe braucht eine eigene Rolle, damit die Auswahl nicht nur aus Varianten besteht. Namen und Designs sind Eigenkreationen, hier stehen vorerst nur die Rollen.

| Klasse | Anzahl | Preis | Waffen |
|---|:---:|---|---|
| Nahkampf | 4 | 0–300 | Messer, Machete, Brechstange, Axt |
| Pistolen | 6 | 0–800 | Standard, schallgedämpft, Dreischuss, Doppelpistolen, vollautomatisch, schwerer Revolver |
| Schrotflinten | 4 | 1.000–2.000 | Abgesägt, Pump-Action, halbautomatisch, vollautomatisch |
| Maschinenpistolen | 6 | 1.000–2.300 | Billig und ungenau, kompakt, schallgedämpft, hohe Feuerrate, großes Magazin, durchschlagsstark |
| Sturmgewehre | 7 | 1.800–3.300 | 2 günstige, Allrounder, hoher Schaden, schallgedämpft, Dreischuss, mit Visier |
| Präzisionsgewehre | 5 | 1.700–4.700 | Leichtes Repetiergewehr, Unterhebel, 2 halbautomatische, schweres Scharfschützengewehr |
| Maschinengewehre | 3 | 2.500–5.200 | Leicht, mittel, schwer mit Anlaufzeit |
| Spezial | 4 | 200–4.000 | Elektroschocker, Armbrust, Granatwerfer, Flammenwerfer |

**Granaten (200–600):** Splitter, Blend, Rauch, Brand, Köder, Haftladung
**Ausrüstung (400–1.000):** Weste, Helm, Entschärfungskit

**Stil ✅:** Realistisch angelehnt, mit erfundenen Namen. Dazu 3 bis 5 Spaßwaffen für die Party-Modi als mitgelieferte Mod, die der Host abschalten kann.

#### Wodurch sich Waffen unterscheiden

- Schaden, Feuerrate, Magazin, Nachladezeit
- Rückstoßmuster und Genauigkeit in Bewegung
- Durchschlag durch Wände und Rüstung
- Laufgeschwindigkeit, Lautstärke, Geld pro Kill
- Alternativer Feuermodus: Zoom, Dreischuss, Schalldämpfer

#### Damit die Auswahl übersichtlich bleibt

- Das Kaufmenü ist nach Klassen sortiert (siehe unten).
- Jeder Modus und Server legt fest, welche Waffen erlaubt sind.
- Spezialwaffen sind im Taktik-Modus standardmäßig aus und eher für Party-Modi gedacht.
- Gun Game nutzt eine Auswahl von etwa 20 Waffen, sonst dauert ein Match zu lange.

#### Kaufmenü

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

```text
  STURMGEWEHRE                $ 4.300

  1. Günstig A                  1.800
  2. Günstig B                  2.000
  3. Allrounder                 2.700
  4. Hoher Schaden              2.900
  5. Schallgedämpft             3.000
  6. Dreischuss                 2.300
  7. Mit Visier                 3.300

  0. Zurück
```

- `B` `4` `3` kauft also immer den Allrounder, ganz ohne Maus.
- Alle 39 Waffen passen so in zwei Ebenen, keine Klasse hat mehr als 9 Einträge.
- **Schnelltasten 💡:** letzten Kauf wiederholen, Weste und Helm, beste bezahlbare Ausrüstung.
- Eigene Kauf-Kürzel lassen sich in der Konfiguration auf Tasten legen.
- Bringen Mods mehr als 9 Waffen in eine Klasse, blättert `9` weiter.

#### Ausbau in Stufen

| Stufe | Umfang | Inhalt |
|---|:---:|---|
| 1 | 8 | Messer, 2 Pistolen, 1 Schrotflinte, 1 MP, 2 Sturmgewehre, 1 Präzisionsgewehr |
| 2 | 20 | Genug für Gun Game, jede Klasse außer Spezial vertreten |
| 3 | 39 | Volles Arsenal inklusive Spezialwaffen |

Weil Waffen reine Mod-Daten sind, kostet jede weitere vor allem Modell, Sound und Balancing, kaum Programmierung. Nur Sonderfälle wie Flammenwerfer oder Armbrust brauchen eigene Logik.

---

## 4. Weitere Spielmodi

### 4.1 Gun Game

- Jeder Kill bringt die nächste Waffe, der letzte Kill muss mit dem Messer sein.
- Sofortiger Respawn, kein Kaufmenü.
- Messer-Kill stuft das Opfer eine Waffe zurück.
- **Varianten 💡:** Team-Gun-Game, zufällige Reihenfolge, umgekehrt (von stark nach schwach).

### 4.2 TTT (Verräter-Modus)

- Geheime Rollen: **Unschuldige**, **Verräter**, **Detektiv**.
- Verräter kennen sich gegenseitig und müssen alle anderen ausschalten.
- Leichen lassen sich untersuchen: Rolle, Waffe, Todeszeitpunkt.
- Verräter und Detektive haben einen eigenen Shop mit Punkten statt Geld.
- Waffen liegen auf der Map verteilt.
- **Verteilung 💡:** etwa 1 Verräter je 4 Spieler, 1 Detektiv ab 8 Spielern.
- **LAN-Besonderheit 💡:** Alle sitzen im selben Raum. Der Bildschirm darf Rollen daher nicht auf den ersten Blick verraten, z. B. Rolle nur auf Tastendruck und keine auffälligen Farben.

### 4.3 Prop Hunt

- **Versteckte** verwandeln sich in Gegenstände der Map, **Sucher** müssen sie finden.
- Versteckte haben 30 s Vorsprung, Sucher sehen so lange nichts.
- Schüsse auf falsche Gegenstände kosten den Sucher Leben.
- Versteckte geben regelmäßig ein Geräusch von sich.
- Größere Gegenstände haben mehr Leben, sind aber leichter zu entdecken.
- Danach Seitenwechsel.

### 4.4 Weitere Ideen 💡

- **Deathmatch / Team-Deathmatch:** zum Aufwärmen, schnell umsetzbar
- **Infektion:** Getroffene wechseln zu den Zombies
- **Capture the Flag**
- **1-gegen-1-Arena:** Turnier mit mehreren kleinen Arenen
- **Zufallsmodus:** jede Runde eine andere Regel (wenig Schwerkraft, nur Pistolen …)

### 4.5 Was die Modi vom Kern brauchen

| Baustein | Taktik | Gun Game | TTT | Prop Hunt |
|---|:---:|:---:|:---:|:---:|
| Runden und Phasen | ✔ | – | ✔ | ✔ |
| Teams | ✔ | optional | geheim | ✔ |
| Geld / Shop | ✔ | – | Punkte | – |
| Respawn | – | ✔ | – | – |
| Rollen | – | – | ✔ | ✔ |
| Waffen auf der Map | – | – | ✔ | – |
| Spielermodell wechseln | – | – | – | ✔ |
| Interaktion mit Objekten | ✔ | – | ✔ | ✔ |

Diese Bausteine gehören in den Kern. Ein Modus schaltet sie ein und kombiniert sie. Decken sie alle vier Modi ab, reichen sie auch für viele Mods.

---

## 5. Modding

### 5.1 Aufbau

```text
┌─────────────────────────────────────────────┐
│ Mods der Community                          │
├─────────────────────────────────────────────┤
│ Grundspiel als Mod: Waffen, Maps, Modi      │
├─────────────────────────────────────────────┤
│ Mod-Schnittstelle: Daten, Events, Skripte   │
├─────────────────────────────────────────────┤
│ Kern: Netzwerk, Physik, Eingabe, Rendering  │
└─────────────────────────────────────────────┘
```

Der Kern kennt weder „Bombe“ noch „Verräter“, nur Bausteine wie Spieler, Team, Phase, Gegenstand und Ereignis.

### 5.2 Vier Stufen

| Stufe | Für wen | Womit | Beispiele |
|---|---|---|---|
| 1. Daten | Jeder | Textdateien (JSON) | Schaden, Preise, Rundenzeit |
| 2. Inhalte | Bastler | Modelle, Sounds, Map-Editor | Neue Waffe, neue Map |
| 3. Skripte | Programmierer | Lua | Neuer Spielmodus, neue Rolle |
| 4. C#-Mods ✅ | Erfahrene Programmierer | C# | Tiefe Eingriffe ins Spiel |

**Was Mods alles können ✅**

- **Maps:** eigene Umgebungen mit Türen, Aufzügen und Schaltern
- **Charaktere:** eigene Modelle, Animationen und Stimmen. Die Trefferzonen bleiben gleich, damit kleine Modelle keinen Vorteil bringen.
- **Waffen:** eigene Modelle, Sounds, Werte und Funktionsweisen
- **Skins:** für Waffen und Charaktere, rein optisch und sofort frei wählbar
- **Spielmechaniken:** neue Modi, Rollen, Fähigkeiten, Gegenstände, Bewegungsarten
- **Oberfläche:** eigene Anzeigen und Menüs

Auch das komplette Grundspiel lässt sich durch eine Mod ersetzen.

### 5.3 Aufbau einer Mod 💡

```text
mods/
└── meine-mod/
    ├── mod.json        Name, Version, Abhängigkeiten
    ├── weapons/        Waffendaten
    ├── characters/     Spielfiguren
    ├── skins/          Aussehen für Waffen und Figuren
    ├── gamemodes/      Spielmodi
    ├── maps/
    ├── assets/         Modelle, Texturen, Sounds
    ├── scripts/
    └── loca/           Texte (de, en, …)
```

**Beispiel `mod.json`:**

```json
{
  "id": "meine-mod",
  "version": "1.0.0",
  "apiVersion": "1",
  "nameKey": "mod.meine-mod.name",
  "dependencies": ["base"]
}
```

**Beispiel Waffe:**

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

Alle sichtbaren Texte laufen über Loca-Keys, auch in Mods.

### 5.4 Ereignisse für Skripte 💡

| Bereich | Beispiele |
|---|---|
| Match | `MatchStart`, `MatchEnd` |
| Runde | `RoundStart`, `PhaseChanged`, `RoundEnd` |
| Spieler | `PlayerJoin`, `PlayerSpawn`, `PlayerDamage`, `PlayerDeath` |
| Waffen | `WeaponFired`, `WeaponPickup`, `WeaponDropped` |
| Shop | `BuyRequest`, `ItemBought` |
| Welt | `ObjectInteract`, `ZoneEntered`, `ZoneLeft` |

Bestimmte Ereignisse darf ein Skript verändern oder abbrechen, z. B. Schaden auf 0 setzen oder einen Kauf verbieten.

### 5.5 Automatische Verteilung ✅

Nur der Host installiert Mods. Alle anderen bekommen sie beim Verbinden automatisch, ohne Nachfrage, ohne Internet und ohne Neustart.

1. Der Host wählt die aktiven Mods aus.
2. Beim Beitreten vergleicht der Client Version und Prüfsumme.
3. Fehlende Dateien kommen direkt vom Host, mit Fortschrittsanzeige.
4. Sie landen in einem Cache und werden nur einmal geladen.
5. Beim Verlassen werden sie deaktiviert, eigene Mods bleiben unverändert.

Wechselt der Host zwischen zwei Matches Mod oder Map, bekommen alle auch das automatisch.

**Verteilung zwischen den Clients ✅**

Jeder kann Teile einer Mod von jedem laden, ähnlich wie bei BitTorrent, aber nur im LAN. Das entlastet den Host.

- Der Host gibt die Prüfsummen vor. Falsche oder manipulierte Teile werden erkannt und verworfen.
- Wer eine Mod schon hat, hilft automatisch beim Verteilen.
- Wer gerade spielt, sendet nur wenig, damit nichts ruckelt.
- Ist kein anderer Client erreichbar, kommt alles direkt vom Host.

### 5.6 Sicherheit

Wenn Clients automatisch Mods vom Host laden, führen sie **fremden Code** aus. Das muss von Anfang an eingeplant werden:

- Automatisch geladene Skripte laufen in einer Sandbox: kein Zugriff auf Dateien, Netzwerk oder Prozesse.
- Dafür eignen sich **Lua oder WebAssembly**. C#-Code lässt sich im selben Prozess nicht zuverlässig absichern.
- **C#-Mods ✅** gibt es zusätzlich. Sie werden nie automatisch verteilt, sondern von Hand installiert, mit Warnhinweis. Läuft eine C#-Mod nur auf dem Server, braucht sie nur der Host.
- Limits für Rechenzeit und Speicher, damit eine fehlerhafte Mod nicht das Spiel einfriert.

### 5.7 Komfort für Modder 💡

- Neu laden im laufenden Spiel (Hot Reload)
- Entwicklerkonsole mit verständlichen Fehlermeldungen
- Beispiel-Mods: Map, Charakter, Waffe, Skin und eine eigene Mechanik
- Schnittstelle mit Versionsnummer, damit Updates nicht alles kaputt machen

---

## 6. LAN und Netzwerk

| Thema | Vorschlag 💡 |
|---|---|
| Modell | Der Server entscheidet über Treffer, Geld und Positionen |
| Tickrate | 64 pro Sekunde, einstellbar |
| Reaktion | Eigene Bewegung sofort, Server korrigiert |
| Abbruch | Wiederbeitritt mit gleichem Geld und Punktestand |
| Version | Klare Meldung, wenn Spiel oder Mods nicht passen |

### Server hosten ✅ einfach und nur im LAN

Hosten geht direkt aus dem Spiel, ohne Konfigurationsdatei und ohne Router-Einstellungen. Alles ist vorausgefüllt, im einfachsten Fall reicht ein Klick auf „Starten“.

```text
  SPIEL ERSTELLEN

  Name         Mein Server 
  Modus        Taktik
  Maps         Alle, zufällig
  Spieler      16
  Bots         0
  Startgeld    800
  Passwort     (keins)
  Mods         Nur Grundspiel

  Starten      Erweitert      Zurück
```

**Regeln 💡**

- Der Host spielt selbst mit. Die letzten Einstellungen bleiben gespeichert.
- „Erweitert“ öffnet alle weiteren Einstellungen (siehe unten).
- Map und Modus lassen sich im laufenden Spiel wechseln, ohne dass jemand neu beitreten muss.
- Beendet der Host das Spiel, bekommen alle eine klare Meldung.
- **Dedizierter Server ✅:** Server ohne Grafik für einen eigenen Rechner, mit denselben Einstellungen. Empfohlen bei mehr als 32 Spielern.

### Servereinstellungen ✅ alles konfigurierbar

Jede Regel des Spiels ist eine Einstellung mit sinnvollem Standardwert. Wer nichts ändern will, startet sofort. Wer will, stellt alles um.

| Bereich | Einstellungen 💡 |
|---|---|
| **Maps** | Auswahl, Reihenfolge oder Zufall, Wechsel nach Runden oder Zeit, Abstimmung an/aus |
| **Geld** | Startgeld, Maximum, Sieg, Niederlage, Bonus je Niederlage, Kill, Zielobjekt, unbegrenztes Geld |
| **Bots** | Anzahl, Stärke, Verteilung auf die Teams, erlaubte Waffen |
| **Runden** | Anzahl bis zum Sieg, Kaufzeit, Rundenzeit, Zeit bis zur Explosion, Seitenwechsel |
| **Waffen** | Einzelne Waffen oder Klassen sperren, Preise, Startausrüstung |
| **Spieler** | Maximale Anzahl, Leben, Eigenbeschuss, Teamausgleich, Respawn |
| **Welt** | Schwerkraft, Laufgeschwindigkeit, Fallschaden |
| **Server** | Name, Passwort, Mods, Zuschauer, Sprachchat an/aus |

**Bots im Detail 💡**

- **Feste Anzahl:** immer genau so viele Bots.
- **Auffüllen:** Bots ergänzen bis zur gewünschten Spielerzahl. Kommt ein Mensch dazu, geht ein Bot.
- **Stärke:** leicht, mittel, schwer oder gemischt, auch je Team verschieden.
- Bots kaufen selbst ein und halten sich an die gesperrten Waffen.
- Nicht jeder Modus eignet sich: In TTT und Prop Hunt sind gute Bots sehr aufwendig, dort gibt es sie zunächst nicht.
- Maps brauchen Wegdaten für Bots. Der Map-Editor erzeugt sie automatisch, das gilt auch für Mod-Maps.

**Bedienung 💡**

- **Voreinstellungen:** z. B. „Standard“, „Kurz“, „Viel Geld“, „Nur Pistolen“. Eigene lassen sich speichern.
- Jede Voreinstellung ist eine Textdatei und kann an Freunde weitergegeben werden.
- Geänderte Werte sind markiert, „Zurücksetzen“ stellt den Standard wieder her.
- Vieles lässt sich im laufenden Spiel ändern und gilt ab der nächsten Runde.
- Mitspieler sehen vor dem Beitritt, was vom Standard abweicht.
- **Mods bringen eigene Einstellungen mit.** Sie erscheinen automatisch im selben Menü.

**Beispiel einer Voreinstellung:**

```json
{
  "nameKey": "preset.big_money.name",
  "mode": "base:tactical",
  "maps": { "list": ["base:depot", "base:harbor"], "order": "random" },
  "money": { "start": 5000, "max": 20000, "win": 4000 },
  "bots": { "mode": "fill", "count": 10, "difficulty": "medium" },
  "rounds": { "toWin": 9, "buyTimeSec": 15, "roundTimeSec": 105 }
}
```

**Technik 💡:** Ein Modus beschreibt seine Einstellungen nur einmal, mit Typ, Standardwert, Minimum und Maximum. Menü, Datei und Prüfung entstehen daraus automatisch.

### Nur im LAN

- Der Server nimmt nur Verbindungen aus dem eigenen lokalen Netz an und lehnt alles andere ab.
- Keine automatische Portfreigabe am Router, keine Anmeldung bei einem Internetdienst.

### Server finden ✅ einfach

„Spiel suchen (LAN)“ zeigt alle laufenden Server automatisch, ohne IP-Eingabe:

```text
  SPIEL SUCHEN (LAN)

  1. Mein Server       Taktik      Spieler 7/16     2 ms
  2. Party-Ecke        Prop Hunt   Spieler 4/12     1 ms    + 2 Mods
  3. Nur Messer        Gun Game    Spieler 9/16     3 ms    Passwort

  0. Zurück                                IP eingeben
```

- Die Liste aktualisiert sich laufend, neue Server erscheinen nach spätestens 2 Sekunden.
- Beitreten per Ziffer oder Doppelklick. Fehlende Mods kommen automatisch vom Host.
- Volle Server und falsche Spielversionen werden angezeigt, aber mit Grund gesperrt.
- **Technik 💡:** Der Client fragt per UDP-Broadcast ins Netz, jeder Server antwortet mit seinen Daten.

**Wenn ein Server nicht auftaucht**

| Ursache | Lösung im Spiel |
|---|---|
| Windows-Firewall blockiert | Freigabe bei der Installation einrichten, beim Hosten prüfen und verständlich erklären |
| Mehrere Netzwerkkarten oder VPN | Auf allen aktiven Netzwerken suchen und antworten |
| Gäste-WLAN trennt die Geräte | Hinweis: alle ins selbe Netz, am besten per Kabel |
| Broadcast wird im Netz blockiert | Beim Host steht die IP groß in der Lobby, andere geben sie ein |

### Party-Funktionen 💡

- Abstimmung über nächste Map und nächsten Modus
- **Abendprogramm:** Playlist aus Modi und Maps
- Turniermodus mit Turnierbaum
- Statistik des Abends mit lustigen Auszeichnungen
- Zuschaueransicht für Beamer oder Fernseher

---

## 7. Maps und Stil

- **Grafik ✅:** Realistisch, mit echten Materialien und stimmigem Licht. Drei Grafikstufen, Gegner bleiben gut erkennbar. Gebaut wird zuerst mit Platzhaltern, danach werden sie Stück für Stück ersetzt.
- **Zum Start:** 1 Taktik-Map, 1 kleine Arena, 1 Map mit vielen Gegenständen für TTT und Prop Hunt.
- Maps enthalten **Markierungen** (Spawn, Kaufzone, Zielbereich, Waffenspawn, Prop). Der Modus entscheidet, welche er nutzt, so kann eine Map mehrere Modi unterstützen.

---

## 8. Technik

**Engine ✅: Godot 4 mit C#.** Die Tabelle zeigt die geprüften Alternativen.

| Option | Dafür | Dagegen |
|---|---|---|
| **Godot mit C#** | Open Source, keine Lizenzkosten, passt zur offenen Idee, alle drei Plattformen | Shooter-Netzcode größtenteils selbst bauen |
| **Unity mit C#** | Alle drei Plattformen, viele Tutorials, Assets und fertige Netzwerklösungen | Proprietär, Mod-Werkzeuge müssen selbst gebaut werden |
| **Unreal** | Shooter-Grundlagen und Netzwerk eingebaut | C++/Blueprints, groß, höhere Hardware-Anforderungen |
| **Eigene Engine** | Volle Kontrolle | Sehr viel Aufwand, bevor überhaupt etwas spielbar ist |

**Mods ✅:** Lua und C#. Der Netzwerk-Prototyp in Phase 1 prüft, ob sich das Schießen gut anfühlt. Falls nicht, ist Unity die Ausweichlösung.

### Plattformen ✅ Windows, Linux, macOS

Alle spielen zusammen auf demselben Server, egal auf welchem System. Jede Plattform kann spielen und hosten.

| Plattform | Besonderheit |
|---|---|
| Windows | Firewall-Freigabe |
| Linux | Eignet sich auch als Server ohne Grafik |
| macOS | App signieren, Zugriff aufs lokale Netzwerk erlauben |

**Regeln für alle Plattformen 💡**

- Mods enthalten keinen plattformabhängigen Code. Eine Mod läuft überall oder gar nicht.
- Dateinamen in Mods immer klein schreiben, denn Linux unterscheidet Groß- und Kleinschreibung.
- Das Repository baut bei jeder Änderung automatisch alle drei Versionen.
- Spielstart und Beitritt werden vor jeder Veröffentlichung auf allen drei Plattformen getestet.

### Öffentliches Repository ✅

Der Quellcode ist für alle einsehbar. Das passt zur Modbarkeit: Modder können nachlesen, wie das Grundspiel seine Waffen und Modi baut.

```text
repo/
├── README.md         Was ist das, wie starte ich es
├── LICENSE
├── CONTRIBUTING.md   Wie man mitmacht
├── docs/             Dieses Konzept, Anleitung für Modder
├── src/              Kern
├── mods/base/        Das Grundspiel als Mod
├── mods/examples/    Beispiel-Mods
└── tools/            Map-Editor und Hilfsprogramme
```

**Team ✅:** Zuerst allein, aber von Anfang an offen für Mitwirkende auf GitHub.

**Was dabei zu beachten ist 💡**

- **Lizenz ✅: GPL-3.0 für den Code.** Ohne Lizenz darf niemand den Code verwenden oder verändern, auch wenn er öffentlich ist.
  - *MIT:* fast alles erlaubt, auch geschlossene Ableger.
  - *GPL:* wer eine veränderte Version weitergibt, muss auch deren Quellcode offenlegen.
- **Grafiken und Sounds** bekommen eine eigene Lizenz, z. B. CC0 oder CC BY. Herkunft und Urheber jeder Datei stehen in einer Liste.
- **Nichts aus Counter-Strike oder anderen Spielen** ins Repository: keine Modelle, Sounds, Maps, Logos oder Namen.
- **Keine gekauften Assets**, deren Lizenz das Weitergeben der Rohdateien verbietet.
- **Keine Passwörter oder Schlüssel** einchecken, sie bleiben in der Historie sichtbar.
- Große Dateien über Git LFS verwalten.
- **Fertige Versionen** als Download anbieten, damit auf der LAN niemand selbst bauen muss.

---

## 9. Fahrplan 💡

| Phase | Ziel | Fertig, wenn … |
|---|---|---|
| 0 | Konzept | die offenen Fragen beantwortet sind |
| 1 | Netzwerk-Prototyp | ein Server ohne IP-Eingabe gefunden wird und sich 2 Spieler auf verschiedenen Systemen treffen können |
| 2 | Deathmatch | 32 simulierte Spieler eine Stunde stabil laufen |
| 3 | Mod-Grundlage | alle Waffen aus Mod-Dateien geladen und fehlende Mods automatisch verteilt werden |
| 4 | Taktik-Modus | ein Match mit Kaufphase und Geld komplett läuft |
| 5 | Bots und Einstellungen | ein Match gegen 5 Bots läuft und alle Regeln im Menü änderbar sind |
| 6 | Gun Game | der Modus **nur** über die Mod-Schnittstelle läuft, mit 20 Waffen |
| 7 | TTT und Prop Hunt | beide ohne Sonderfälle im Kern laufen |
| 8 | Mod-Verteilung | 8 Spieler gleichzeitig große Mods laden, sich dabei gegenseitig versorgen und nichts ruckelt |
| 9 | Volles Arsenal | alle 39 Waffen spielbar und grob ausbalanciert sind |
| 10 | Feinschliff | eine echte LAN-Party ohne Neustarts klappt |

Die Mod-Grundlage kommt bewusst **vor** den Spielmodi. Nachträglich wäre sie deutlich teurer.

---

## 10. Risiken

| Risiko | Gegenmaßnahme |
|---|---|
| Netzcode fühlt sich schlecht an | Zuerst bauen und mit echten Spielern testen |
| Projekt wird zu groß | Nach jeder Phase muss etwas Spielbares da sein |
| Mod-Schnittstelle passt nicht | Eigene Modi ausschließlich darüber bauen |
| Viele Waffen, schlechte Balance | In Stufen ausbauen, Werte per Datei ändern, Statistik pro Waffe |
| Server wird nicht gefunden | Früh auf mehreren Rechnern mit aktiver Firewall testen |
| Drei Plattformen kosten Zeit | Automatische Builds, früh auf allen testen |
| Zu viele Einstellungen überfordern | Gute Standardwerte, Voreinstellungen, Rest unter „Erweitert“ |
| Gute Bots sind aufwendig | Mit einfachen Bots starten, nur für Taktik, Deathmatch und Gun Game |
| Unsichere Mods | Sandbox von Anfang an |
| Realistische Grafiken sind sehr aufwendig | Platzhalter zuerst, wenige Waffen fertig machen, frei lizenzierte Assets, Mitstreiter suchen |
| Rechte Dritter | Eigene Namen, Maps, Modelle und Sounds |

---

## 11. Offene Fragen ❓

1. **Name:** Bleibt es bei SubnetZero? Auf itch.io gibt es bereits ein kleines Browserspiel „Subnet Zero“.

---

## 12. Ideenspeicher

*Platz für alles, was noch keinen festen Ort hat.*

- **Android (zurückgestellt):** am ehesten für Prop Hunt, TTT und Party-Modi. Zu klären wären Touch-Steuerung, Fairness gegen Maus und die C#-Unterstützung der Engine, die bei Godot 4.8 auf Android noch experimentell ist.
