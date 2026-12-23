# Mods bauen

Eine Mod ist ein Ordner mit JSON-Dateien, Modellen, Bildern, Tönen und auf Wunsch Lua-Skripten. Auch das Grundspiel ist eine Mod (`mods/base`), du kannst also alles nachschauen und ändern. Fertige Beispiele liegen in [`mods/examples`](../mods/examples).

## In fünf Minuten zur eigenen Mod

1. Im Spiel **Mods** öffnen. Unten steht der Ordner für eigene Mods.
2. Dort einen Ordner anlegen, zum Beispiel `meine_mod`. Der Ordnername ist die Id der Mod.
3. Eine Datei `mod.json` hineinlegen:

   ```json
   {
     "id": "meine_mod",
     "version": "1.0.0",
     "apiVersion": "1",
     "nameKey": "mod.meine_mod.name",
     "dependencies": ["base"]
   }
   ```

4. Eine Datei `weapons/schnelles_gewehr.json` anlegen, die einen Wert ändert:

   ```json
   { "change": "base:rifle_allround", "fireRateRpm": 900 }
   ```

5. Mod im Menü einschalten und ein Spiel erstellen. Alle Mitspieler bekommen sie automatisch.

Fehler zeigt das Mod-Menü mit Datei und Grund an.

## Ordner

| Ordner | Inhalt |
|---|---|
| `weapons/` | Waffen |
| `maps/` | Maps |
| `characters/` | Figuren |
| `skins/` | Aussehen für Waffen und Figuren |
| `materials/` | Oberflächen für Maps |
| `gamemodes/` | Spielmodi, je eine JSON-Datei und ein Skript |
| `scripts/` | Allgemeine Lua-Skripte, laufen in jedem Modus |
| `loca/` | Texte, je Sprache eine Datei (`de.json`, `en.json`) |
| `assets/` | Modelle, Bilder, Töne |

**Regeln**

- Dateinamen nur mit `a-z`, `0-9`, `-`, `_` und `.`, alles klein geschrieben. So funktionieren sie unter Windows, Linux und macOS.
- Erlaubt sind `.json`, `.glb`, `.png`, `.jpg`, `.ktx2`, `.ogg`, `.wav`, `.txt`, `.md` und `.lua`.
- Neue Inhalte brauchen eine Id mit dem Namen der Mod: `"id": "meine_mod:falke"`.
- `"change": "andere_mod:id"` ändert nur die genannten Werte. Dieselbe `"id"` wie ein vorhandener Inhalt ersetzt ihn ganz.
- `"assets/bild.png"` meint die eigene Mod, `"base:assets/bild.png"` eine andere.
- Ändern zwei Mods dasselbe, gewinnt die später geladene. Das Mod-Menü zeigt solche Fälle an.

## Waffen

Alle Werte stehen in den Dateien unter [`mods/base/weapons`](../mods/base/weapons). Am einfachsten kopierst du eine davon. `menuPosition` ist die Ziffer im Waffenmenü.

**Modell** (`"model"`, `.glb`): Ursprung am Griff, Lauf entlang -Z, Y nach oben, Einheit Meter. Zwei leere Objekte dienen als Ankerpunkte:

| Name | Bedeutung |
|---|---|
| `muzzle` | Mündung, dort erscheint das Mündungsfeuer |
| `support_hand` | Position der zweiten Hand. Fehlt der Punkt, wird die Waffe einhändig gehalten |

**Töne** (`"sounds"`): `"shot"` und `"reload"`, je eine `.ogg`- oder `.wav`-Datei.

## Maps

```json
{
  "id": "meine_mod:hof",
  "nameKey": "map.hof",
  "model": "assets/hof.glb",
  "boxes": [
    { "center": [0, -0.5, 0], "size": [30, 1, 30], "material": "base:floor" },
    { "center": [5, 1, 0], "size": [4, 2, 0.5], "material": "base:wall", "visible": false }
  ],
  "spawns": [ { "position": [0, 0, 10], "yaw": 0 } ],
  "zones": [ { "name": "mitte", "center": [0, 1, 0], "size": [6, 2, 6] } ]
}
```

- **Kollision kommt immer aus `boxes`**, auch wenn es ein Modell gibt. Server und Spieler rechnen damit exakt gleich.
- `"visible": false` macht einen Quader unsichtbar, wenn ihn das Modell zeichnet.
- Heißt ein Material im Modell wie ein Material aus den Mods (`base:brick`), wird es dadurch ersetzt. Das Modell braucht dann keine eigenen Bilder.
- `yaw` ist die Blickrichtung in Grad, 0 schaut nach -Z.
- `zones` lösen in Skripten `ZoneEntered` und `ZoneLeft` aus.
- Für 32 Spieler sollten es mindestens 32 Startpunkte sein.
- Licht wird live berechnet. Vorberechnen ist nicht nötig.

`tools/assets/maps.py` baut aus den Quadern automatisch ein Modell mit Sockeln, Rahmen und Kanten. So sind die beiden Maps des Grundspiels entstanden.

## Figuren

Die Größe der Trefferzonen legt das Spiel fest, nicht das Modell: 1,80 m stehend, 1,30 m geduckt. Die Figur schaut nach -Z und steht auf dem Boden bei Y = 0.

**Skelett:** `root`, `hips`, `spine`, `chest`, `neck`, `head`, `weapon` sowie für beide Seiten mit `_l` und `_r`: `shoulder`, `upper_arm`, `lower_arm`, `hand`, `upper_leg`, `lower_leg`, `foot`. An `weapon` hängt die Waffe, der Knochen gehört zu `chest`.

**Animationen**

| Name | Inhalt |
|---|---|
| `idle`, `walk`, `run` | Stehen, Gehen (1,42 m/s), Laufen (3,71 m/s) |
| `crouch`, `crouch_walk` | Geduckt stehen, geduckt gehen (1,28 m/s) |
| `jump`, `death` | In der Luft, Fallen |
| `hold_long`, `hold_short` | Haltung der Arme mit langer und kurzer Waffe |

Brust und Arme folgen `hold_…`, alles andere der Bewegung. Fehlende Animationen werden übersprungen.

- `teamMaterials`: Namen der Materialien, die die Teamfarbe bekommen. Bitte gut sichtbare Flächen wählen.
- `arms`: Modell für die eigene Sicht mit den Objekten `right`, `left_long` und `left_short`.

Am schnellsten geht es mit `tools/assets/character.py`: Das Skript erzeugt Skelett und Animationen, du tauschst nur die Form aus. Der Roboter in den Beispielen ist so gebaut.

## Skins

```json
{
  "id": "meine_mod:gold",
  "nameKey": "skin.gold",
  "target": "base:pistol_revolver",
  "materials": {
    "steel": { "color": "#e0a63a", "roughness": 0.25, "metallic": 1 }
  }
}
```

`materials` nennt die Materialnamen im Modell. Die Farbe ersetzt das alte Bild, die feinen Strukturen bleiben erhalten. Mit `albedo` (und auf Wunsch `normal` und `orm`) kannst du eigene Bilder angeben. Sie werden von außen aufgelegt, du brauchst also keine UV-Karte.

Materialien der Waffen: `metal`, `steel`, `polymer`, `wood`, `glass`. Materialien der Einsatzkraft: `team`, `trousers`, `vest`, `gear`, `glove`, `boots`, `sole`, `skin`, `lens`.

Ausgewählt werden Figuren und Skins im Spiel über **Esc → Aussehen**.

## Bilder und Speicher

Das Spiel kann Bilder nicht selbst für die Grafikkarte komprimieren, das kann nur der Godot-Editor. PNG und JPG belegen deshalb unkomprimiert Grafikspeicher: 1024 × 1024 etwa 5 MB, 2048 × 2048 etwa 21 MB.

- Bis 1024 × 1024 sind PNG und JPG in Ordnung.
- Für größere Bilder nimm **KTX2 mit Basis Universal** (zum Beispiel mit `toktx --t2 --encode uastc --genmipmap`). Das belegt nur ein Viertel davon.
- Mehr als 8192 Pixel je Seite sind nicht erlaubt.

## Skripte

Skripte laufen **nur auf dem Server**. Sie entscheiden alles Wichtige und schicken den Spielern, was sie sehen und hören sollen. Mitspieler führen nie fremden Code aus.

```lua
game.on("PlayerDeath", function(event)
    if event.killer then
        event.killer:set_health(100)
        event.killer:notice("Geheilt!")
    end
end)
```

### Ereignisse

| Ereignis | Felder |
|---|---|
| `MatchStart` | |
| `MatchEnd` | `winner` |
| `PhaseChanged`, `PhaseEnded` | `phase`, `seconds` (nur bei Changed) |
| `PlayerJoin`, `PlayerLeave`, `PlayerSpawn` | `player` |
| `PlayerDamage` | `victim`, `attacker`, `damage`, `weapon`, `headshot`. `event.damage = 10` ändert, `event.cancel = true` verhindert |
| `PlayerDeath` | `victim`, `killer`, `weapon`, `headshot` |
| `WeaponFired` | `player`, `weapon` |
| `ZoneEntered`, `ZoneLeft` | `player`, `zone` |
| `ActionPressed`, `ActionReleased` | `player`, `action` |
| `EntityTouched` | `entity`, `player` (leer bei Boden oder Wand) |
| `Tick` | `time`. Läuft 64-mal pro Sekunde, meistens reicht `game.every` |

Eigene Ereignisse heißen `"meine_mod:name"`. Andere Mods empfangen sie mit `game.on`.

### game

| Funktion | Bedeutung |
|---|---|
| `game.on(name, funktion)` | Auf ein Ereignis reagieren |
| `game.emit("meine_mod:name", daten)` | Eigenes Ereignis auslösen |
| `game.time()` | Sekunden seit dem Start des Servers |
| `game.after(sekunden, funktion)`, `game.every(…)`, `game.cancel(id)` | Zeitgeber |
| `game.players()`, `game.player(id)` | Spieler |
| `game.raycast(von, richtung, weite, ohne_spieler)` | Gibt `position`, `distance`, `hit`, `player` |
| `game.spawn{…}` | Objekt erzeugen: `position`, `size`, `color`, `shape` (`box` oder `sphere`), `model`, `velocity`, `gravity`, `lifetime` |
| `game.sound(datei, position, weite)` | Ton an einem Ort |
| `game.line(von, nach, farbe, sekunden)` | Linie, zum Beispiel ein Seil |
| `game.action(name, text, taste)` | Neue Taste. Spieler können sie in den Optionen ändern |

Objekte haben `position()`, `set_position(p)`, `velocity()`, `set_velocity(v)`, `exists()` und `remove()`. Positionen sind `{ x = 1, y = 2, z = 3 }` oder `{ 1, 2, 3 }`.

### match

`match.phase(name, sekunden)`, `match.current_phase()`, `match.finish(sieger)`, `match.restart()`, `match.teams()`, `match.team_score(team)`, `match.add_team_score(team, punkte)`, `match.setting(name)` mit `kill_limit`, `time_limit`, `respawn_time`, `max_health`.

### Spieler

- **Lesen:** `name()`, `team()`, `alive()`, `health()`, `kills()`, `deaths()`, `position()`, `velocity()`, `eye()`, `look()`, `on_ground()`, `crouching()`, `weapon()`
- **Ändern:** `set_team(t)`, `set_health(h)`, `hurt(schaden, angreifer)`, `respawn()`, `add_kills(n)`, `set_position(p)`, `set_velocity(v)`, `give(waffe)`
- **Bewegung:** `set_movement{ speed = 1.2, gravity = 0.5, jump = 1.5, air_jumps = 1 }`. Gilt bis zum nächsten Leben.
- **Anzeigen:** `notice(text)`, `hud(name, text)` (leerer Text löscht die Zeile), `menu(titel, { "A", "B" }, funktion(nummer))`, `sound(datei, lautstärke)`
- `player.id` und `player.data`. In `data` kannst du eigene Werte ablegen, sie gelten bis der Spieler geht.

### Eigener Spielmodus

```json
{
  "id": "meine_mod:modus",
  "nameKey": "mode.modus",
  "teams": 0,
  "respawn": true,
  "freeWeapons": true,
  "script": "gamemodes/modus.lua"
}
```

`teams` ist 0 oder 2. Vorlage ist [`deathmatch.lua`](../mods/base/gamemodes/deathmatch.lua), ein komplett eigener Modus liegt in [`example_mode`](../mods/examples/example_mode/gamemodes/hot_crate.lua).

### Grenzen

- Lua 5.2 mit `string`, `table`, `math` und den Grundfunktionen. Kein Zugriff auf Dateien, Netzwerk oder andere Programme.
- Je Aufruf höchstens 2 Millionen Schritte und 50 ms, je Mod 64 MB Speicher.
- Nach 20 Fehlern wird eine Mod bis zum Ende abgeschaltet. Die Meldung steht im Protokoll des Servers.
- Höchstens 512 Objekte und 16 Tasten gleichzeitig.
