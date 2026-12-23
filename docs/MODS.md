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
| `items/` | Ausrüstung, die keine Waffe ist, zum Beispiel Westen |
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
| `muzzle_left` | Nur für Waffen in beiden Händen: Mündung der linken. Das Modell enthält beide im Abstand von 34 cm, `support_hand` liegt dann am linken Griff |

**Feuerstoß:** `"burst": 3` gibt drei Schüsse je Abzug im Takt von `burstRpm`. `fireRateRpm` bestimmt dann die Pause danach. Dazu gehört `"automatic": false`.

**Nahkampf:** Waffen mit `"slot": 3` ersetzen das Messer. Die mit `"default": true` hat jeder von Anfang an, sie lässt sich nicht sperren.

**Kaufen:** `price` ist der Preis, `killReward` das Geld für einen Kill (ohne Angabe gilt die Regel des Modus), `armorPenetration` der Anteil des Schadens, der durch eine Weste geht.

**Granaten** sind Waffen mit `"class": "grenade"`, `"slot": 4` und einem Block `grenade`:

```json
"grenade": { "effect": "smoke", "fuseSeconds": 1.9, "throwSpeed": 16, "radius": 3.6, "durationSeconds": 16 }
```

| `effect` | Wirkung |
|---|---|
| `explosion` | Schaden im Umkreis. Mit `"sticky": true` bleibt sie an der ersten Wand oder dem ersten Mitspieler hängen |
| `flash`, `smoke` | Blendet, nimmt die Sicht |
| `fire` | Brennt `durationSeconds` lang am Boden. `damage` gilt hier je Sekunde. Rauch löscht das Feuer |
| `decoy` | Klingt wie die Waffe des Werfers |

`magazine` ist die Anzahl, die man höchstens tragen kann.

**Besondere Waffen** kommen ebenfalls ohne Code aus:

| Feld | Bedeutung |
|---|---|
| `projectile` | Geschoss mit Flugzeit statt sofortigem Treffer: `{ "speed": 30, "gravity": 1, "radius": 5, "model": "assets/geschoss.glb" }`. Mit `radius` explodiert es beim Aufprall, ohne trifft es nur eine Person und bleibt sonst in der Wand stecken |
| `burn` | Wer getroffen wird, brennt weiter: `{ "damagePerSecond": 12, "seconds": 3 }` |
| `spinUpSeconds` | So lange muss der Abzug vor dem ersten Schuss gehalten werden |
| `look` | Aussehen des Schusses: `bullet`, `hidden` (kein Mündungsfeuer, keine Spur), `flame`, `spark`, `confetti`, `paint` |
| `loudness` | 0 bis 1, wie weit man den Schuss hört. Auch Bots richten sich danach |
| `party` | Spaßwaffe. Es gibt sie nur in Modi, die solche Waffen erlauben |

Die Klasse `special` erscheint im Menü zusammen mit den Nahkampfwaffen. Beispiele sind Armbrust, Granatwerfer und Flammenwerfer im Grundspiel und die mitgelieferte Mod [`mods/fun`](../mods/fun).

**Töne** (`"sounds"`): je eine `.ogg`- oder `.wav`-Datei oder eine Liste davon. Aus einer Liste nimmt das Spiel jedes Mal eine andere, so klingt Dauerfeuer nicht nach Maschine.

| Name | Wann |
|---|---|
| `shot` | Schuss, Schlag oder Wurf |
| `shot_far` | Schuss aus der Ferne, wird ab 35 m eingeblendet und ersetzt `shot` ab 75 m. Darf fehlen |
| `reload` | Nachladen, ein Ton über die ganze `reloadSeconds` |
| `dry` | Abzug ohne Munition. Darf fehlen |
| `spin_up`, `spin_down` | Nur mit `spinUpSeconds`: Motor vom Anlaufen bis zum Ende des Feuers, danach das Auslaufen |

**Eigene Aufnahmen einsetzen:** Nur Aufnahmen verwenden, die du selbst gemacht hast oder deren Lizenz die Weitergabe erlaubt. Mono, 44,1 kHz, der Knall beginnt sofort (höchstens 1 ms Stille davor), Spitze bei etwa -1 dB, am Ende ausgeblendet. Bei automatischen Waffen sollte der Ton nach einem Schussabstand schon um etwa 15 dB gefallen sein, sonst verschwimmt das Dauerfeuer. Dann eine Mod mit den Dateien anlegen:

```json
{ "change": "base:rifle_allround", "sounds": { "shot": ["assets/knall_1.wav", "assets/knall_2.wav"], "reload": "assets/nachladen.wav" } }
```

`sounds` ersetzt immer den ganzen Block, nicht genannte Töne fallen weg. `python tools/assets/sound_check.py <Dateien>` misst Pegel, Abklingen und Klangfarbe.

## Ausrüstung

```json
{ "id": "meine_mod:weste", "nameKey": "item.weste", "menuPosition": 4, "price": 500, "armor": 50, "helmet": false }
```

Mit `armor` schützt sie. Ohne ist es ein einfacher Gegenstand, den Skripte mit `player:has_item("meine_mod:weste")` abfragen.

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
- Farben an den Eckpunkten des Modells (`COLOR_0`) werden mit der Oberfläche multipliziert. So bekommen Teile mit demselben Material verschiedene Farben, Schmutz und Schatten in Ecken. `base:metal`, `base:cladding` und `base:stucco` sind dafür fast weiß. Die Farben stehen linear im Modell, wie es glTF verlangt. Für den Kompatibilitäts-Renderer rechnet das Spiel sie beim Laden um.
- Andere Materialien bleiben, wie sie im Modell stehen, zum Beispiel Schilder mit Transparenz oder leuchtende Lampen.
- Ein großes Modell am besten in mehrere Objekte teilen, etwa Felder von 25 m. Das Spiel zeichnet nur, was im Bild ist, und speichert die Eckpunkte genauer.
- Das Modell zeigt nur feste Teile und muss zur Kollision passen: In Reichweite der Spieler höchstens wenige Zentimeter Abstand.
- `yaw` ist die Blickrichtung in Grad, 0 schaut nach -Z.
- `"group": "attack"` bei einem Startpunkt reserviert ihn für eine Seite. Skripte wählen die Seite mit `player:set_spawn_group("attack")`.
- **Für den Taktik-Modus** braucht eine Map Startpunkte mit den Gruppen `attack` und `defend` und die Zonen `site_a`, `site_b`, `buy_attack` und `buy_defend`.
- `zones` lösen in Skripten `ZoneEntered` und `ZoneLeft` aus.
- Für 32 Spieler sollten es mindestens 32 Startpunkte sein.
- Licht wird live berechnet. Vorberechnen ist nicht nötig.

**Wetter und Tageszeit** stehen in `light`. Alle Angaben sind freiwillig:

```json
"light": { "sunHeight": 30, "sunYaw": 34, "sunColor": "#ffe2bc", "clouds": 0.45, "haze": 1.6 }
```

| Feld | Bedeutung |
|---|---|
| `sunHeight` | Höhe der Sonne in Grad, 8 bis 90, ohne Angabe 43 |
| `sunYaw` | Richtung, in die das Licht scheint, in Grad wie bei Startpunkten, ohne Angabe -37 |
| `sunColor`, `sunEnergy` | Farbe und Stärke (0 bis 3, ohne Angabe 1.5) der Sonne |
| `ambient` | Helligkeit im Schatten, 0.4 bis 2, ohne Angabe 0.8 |
| `zenithColor`, `horizonColor` | Himmel oben und am Rand |
| `clouds` | 0 ist klar, 1 bedeckt, ohne Angabe 0.5 |
| `hazeColor`, `haze` | Farbe und Stärke des Dunstes, 0 bis 5, ohne Angabe 1 |

`tools/assets/maps.py` baut aus den Quadern automatisch ein Modell mit Sockeln, Rahmen und Kanten. So sind die Testhalle und die Arena entstanden.

Das Kraftwerk hat ein eigenes Skript, `tools/assets/power_plant.py`. Es zeigt, wie man ein Modell von Hand ausbaut, und prüft dabei, ob es zu den Quadern passt. Schilder und Markierungen zeichnet `tools/assets/decals.py`. `tools/assets/map_preview.py` macht Bilder einer Map ohne das Spiel.

Freibad, Karawanserei und Fischerdorf entstehen ganz aus einem Skript (`tools/assets/freibad.py`, `karawanserei.py`, `fischerdorf.py`). Dabei beschreibt `map_plan.py` Kollision und Aussehen in einem Schritt, zum Beispiel `plan.wall(…)` mit Türen oder `plan.stairs(…)`, und berechnet Laufwege und Zeiten zu den Zielen. Mit `--plan bild.png` bekommt man in wenigen Sekunden einen Grundriss.

Den letzten Schliff gibt allen großen Maps `map_finish.py`: feinere Netze, leicht unebene Linien, abgeplatzte Kanten, Schmutz, Sandwehen und Unkraut an den Wandfüßen, eine Landschaft ohne Kachelmuster und weiches Licht in den Ecken. Die Zahl hinter dem Ordner ist die Qualität dieses Lichts, mit `0` ist ein Versuch schnell fertig. Eine große Map sollte unter 350.000 Dreiecken und 14 MB bleiben. `check_backs.py` sucht Flächen, die man nur von hinten sieht: Das Spiel zeichnet sie nicht, dort wäre ein Loch.

- **Wasser:** Flächen mit dem Material `water` im Modell bewegen sich im Spiel. Sie haben keine Kollision, schwimmen kann man nicht. Becken deshalb höchstens etwa 1,20 m tief bauen, mit Treppen nach draußen.
- **Rand:** Vier unsichtbare Quader um die ganze Fläche, deutlich höher als alles, worauf man stehen kann.
- **Für Bots:** Stufen bis 0,30 m werden gelaufen, bis 0,95 m gesprungen. Durchgänge mindestens 1,20 m breit, dünne Pfosten besser auf ein Raster von 0,50 m setzen.

## Zerstörbare Dekoration

Lose Dinge wie Stühle, Kisten oder Flaschen gehen durch Schüsse, Nahkampf und Explosionen kaputt. Zu Beginn jeder Runde ist alles wieder da. In Prop Hunt sind sie die Gegenstände, zwischen denen man sich versteckt.

**Jede Art** ist eine Datei in `decor/`:

```json
{
  "id": "meine_mod:lampe",
  "nameKey": "prop.lampe",
  "model": "assets/lampe.glb",
  "size": [0.3, 1.2, 0.3],
  "health": 25,
  "material": "glass",
  "color": "#d8d3c6",
  "explosive": { "radius": 3.5, "damage": 45 }
}
```

| Feld | Bedeutung |
|---|---|
| `size` | Breite, Höhe und Tiefe in Metern, je 0,02 bis 5. Zählt für Treffer. Der Ursprung des Modells liegt unten in der Mitte, vorne ist -Z |
| `health` | So viel Schaden hält es aus (gleiche Skala wie bei Spielern), ohne Angabe 40 |
| `material` | `wood`, `metal`, `glass`, `plastic`, `ceramic`, `cardboard` oder `plant`. Bestimmt Geräusch und Splitter |
| `color` | Farbe der Splitter, freiwillig |
| `explosive` | Nur für Dinge, die beim Zerbrechen explodieren, zum Beispiel Gasflaschen |

**Auf der Map** stehen sie in der Liste `decor`:

```json
"decor": [
  { "type": "base:desk", "position": [4, 0, -11.2], "yaw": 180 },
  { "type": "meine_mod:lampe", "position": [4.4, 0.74, -11.3], "yaw": 20 }
]
```

- `position` ist die Mitte der Unterseite. Steht etwas genau auf einem anderen Teil (hier auf dem Tisch, 0,74 m hoch), geht es mit ihm kaputt.
- Dekoration hält **niemanden auf und auch keine Kugeln**. Wäre sie fest, würde Dagegenlaufen in Prop Hunt jeden Versteckten verraten. Deckung gehört in `boxes`.
- Höchstens 1000 Teile je Map. Über das Netz geht nur, was kaputt ist, etwa 8 Byte je Teil.
- `tools/assets/decor.py` stellt fertige Gruppen wie Schreibtische und Lagerecken an die Wände der eigenen Maps und prüft dabei, ob alles richtig steht. Bei Freibad, Karawanserei und Fischerdorf nimmt es die geprüften Plätze aus `tools/assets/decor_places`.

**In Skripten:**

| Ereignis | Felder |
|---|---|
| `DecorDamage` | `player` (leer bei Explosionen ohne Verursacher), `id`, `type`, `position`, `damage`, `weapon` (leer bei Gasflaschen und Skripten). `event.damage = 10` ändert, `event.cancel = true` verhindert |
| `DecorBroken` | `player` (oder leer), `id`, `type`, `position` |

| Funktion | Bedeutung |
|---|---|
| `game.decor()` | Alles, was noch steht. Jedes Teil hat `id`, `type`, `position`, `yaw` und `loaded` (etwas steht darauf) |
| `game.find_decor(von, richtung, weite, spielraum)` | Das erste Teil in einer Richtung, das nicht hinter einer Wand steht, oder nichts. `spielraum` in Metern erleichtert das Zielen |
| `game.decor_types()`, `game.decor_type(id)` | Alle Arten, und zu einer davon `name`, `model`, `size` (`x`, `y`, `z`), `health`, `material`, `explosive` |
| `game.add_decor{ type = …, position = …, yaw = … }` | Stellt etwas dazu und gibt die Nummer zurück. Es bleibt, bis das Feld geräumt wird |
| `game.break_decor(id, richtung, spieler)` | Zerbricht ein Teil mit allem, was darauf steht. Richtung und Spieler sind freiwillig |
| `game.remove_decor(id)` | Lässt es ohne Splitter und Geräusch verschwinden |
| `game.restore_decor(id)` | Stellt ein Teil wieder hin, ohne Nummer alle |

`game.clear_field()` stellt die ganze Dekoration wieder her und entfernt, was Skripte dazugestellt haben.

## Figuren

Die Größe der Trefferzonen legt das Spiel fest, nicht das Modell: 1,80 m stehend, 1,30 m geduckt. Die Figur schaut nach -Z und steht auf dem Boden bei Y = 0.

**Skelett:** `root`, `hips`, `spine`, `chest`, `neck`, `head`, `weapon` sowie für beide Seiten mit `_l` und `_r`: `shoulder`, `upper_arm`, `lower_arm`, `hand`, `upper_leg`, `lower_leg`, `foot`. An `weapon` hängt die Waffe, der Knochen gehört zu `chest`.

Mehr ist nicht nötig. Die Figuren des Grundspiels haben zusätzlich `spine_2` (zwischen `spine` und `chest`), `toe`, `upper_arm_twist`, `lower_arm_twist` und je Finger drei Knochen `hand_index_1` bis `hand_index_3` (ebenso `thumb`, `middle`, `ring`, `pinky`), alle mit `_l` und `_r`. Eigene Zusatzknochen gehen auch: Beginnt der Name mit `chest`, `shoulder`, `upper_arm`, `lower_arm`, `hand` oder `weapon`, folgen sie der Haltung der Waffe, sonst der Bewegung.

**Animationen**

| Name | Inhalt |
|---|---|
| `idle`, `walk`, `run` | Stehen, Gehen (1,42 m/s), Laufen (3,71 m/s) |
| `crouch`, `crouch_walk` | Geduckt stehen, geduckt gehen (1,28 m/s) |
| `jump`, `death` | In der Luft, Fallen |
| `hold_long`, `hold_short` | Haltung der Arme mit langer und kurzer Waffe |
| `hold_compact`, `hold_dual` | Mit Waffen, deren `support_hand` näher als 18 cm am Griff liegt, und mit einer Waffe in jeder Hand. Fehlen sie, gilt `hold_long` oder `hold_short` |
| `death_2`, `death_3` | Weitere Arten zu fallen, das Spiel wählt zufällig. Nicht nötig |
| `throw` | Wurf einer Granate mit den Armen, nach 0,42 s verlässt sie die Hand. Nicht nötig |

Brust und Arme folgen `hold_…`, alles andere der Bewegung. Fehlende Animationen werden übersprungen.

- `teamMaterials`: Namen der Materialien, die die Teamfarbe bekommen. Bitte gut sichtbare Flächen wählen.
- `arms`: Modell für die eigene Sicht mit den Objekten `right`, `left_long` und `left_short`, auf Wunsch auch `left_dual` (zweite Waffe) und `left_compact` (vorderer Griff kurzer Waffen).
- `side`: `"attackers"` (Terroristen) oder `"defenders"` (Anti-Terror-Einheit). Weglassen, wenn die Figur zu beiden passt.

**Wer welche Figur trägt,** entscheidet der Server:

| Modus | Figur |
|---|---|
| ohne Teams | die gewählte |
| mit zwei Teams | die gewählte, wenn sie zur Seite passt oder keine `side` hat, sonst die erste Figur der Seite. Rot greift an, solange das Skript nichts anderes sagt: `match.attackers(1)` |
| mit `"character": "base:raider"` in der Datei des Modus | alle dieselbe, damit sie nichts verrät. So machen es TTT und Prop Hunt |

Am schnellsten geht es mit `tools/assets/character.py`: Das Skript erzeugt Skelett und Animationen, du tauschst nur die Form aus. Die beiden Figuren des Grundspiels stehen in `figures.py` und tragen Kleidung (`outfit.py`) über einem menschlichen Körper (`human.py`), die Bewegungen stehen in `motion.py`, der Roboter der Beispiele in `character.py`.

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

Materialien der Waffen: `metal`, `steel`, `polymer`, `wood`, `glass`. Materialien der beiden Figuren `base:operator` und `base:raider`: `team`, `jacket`, `trousers`, `vest`, `gear`, `glove` (auch die Sturmhaube), `boots`, `sole`, `skin`, bei `base:operator` zusätzlich `helmet` und `lens`.

Ausgewählt werden Figuren und Skins im Spiel über **Esc → Aussehen**.

## Bilder und Speicher

Das Spiel kann Bilder nicht selbst für die Grafikkarte komprimieren, das kann nur der Godot-Editor. PNG und JPG belegen deshalb unkomprimiert Grafikspeicher: 1024 × 1024 etwa 5 MB, 2048 × 2048 etwa 21 MB.

- Bis 1024 × 1024 sind PNG und JPG in Ordnung.
- Für größere Bilder nimm **KTX2 mit Basis Universal** (zum Beispiel mit `toktx --t2 --encode uastc --genmipmap`). Das belegt nur ein Viertel davon.
- Mehr als 8192 Pixel je Seite sind nicht erlaubt.

## Skripte

Skripte laufen **nur auf dem Server**. Sie entscheiden alles Wichtige und schicken den Spielern, was sie sehen und hören sollen. Mitspieler führen nie fremden Code aus. (Einzige Ausnahme sind [Mods in C#](#mods-in-c), die jeder selbst installieren und erlauben muss.)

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
| `PlayerJoin` | `player`, `returned` (wahr nach einem Verbindungsabbruch, Geld und Punkte sind dann schon wieder da) |
| `PlayerLeave`, `PlayerSpawn` | `player` |
| `PlayerDamage` | `victim`, `attacker`, `damage`, `weapon`, `headshot`. `event.damage = 10` ändert, `event.cancel = true` verhindert |
| `PlayerDeath` | `victim`, `killer`, `weapon`, `headshot` |
| `WeaponFired`, `WeaponDropped`, `WeaponPickup` | `player`, `weapon` |
| `BuyRequest` | `player`, `id`, `price`. Preis ändern oder mit `event.cancel = true` ablehnen |
| `ItemBought` | `player`, `id`, `price` |
| `UsePressed`, `UseReleased` | `player` (Taste `E`) |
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
| `game.spawn{…}` | Objekt erzeugen: `position`, `size`, `color`, `shape` (`box` oder `sphere`), `model`, `rotation`, `velocity`, `gravity`, `bounce`, `lifetime`. Ein Modell behält seine natürliche Größe, `size` zählt für Berührungen |
| `game.sound(datei, position, weite)` | Ton an einem Ort |
| `game.line(von, nach, farbe, sekunden)` | Linie, zum Beispiel ein Seil |
| `game.explode{…}` | Explosion: `position`, `radius`, `damage`, `owner` |
| `game.banner(text, sekunden)` | Großer Text für alle |
| `game.clear_field()` | Waffen am Boden und Rauch entfernen |
| `game.weapon(id)` | Gibt `price`, `kill_reward`, `slot`, `class`, `name`, `banned` (gesperrt) und `party` (Spaßwaffe), oder nichts, wenn es sie nicht gibt |
| `game.weapons()` | Liste mit den Ids aller Waffen, auch der aus anderen Mods |
| `game.places(anzahl, abstand)` | Zufällige erreichbare Stellen am Boden, möglichst mit diesem Abstand. Gut, um Dinge auf jeder Map zu verteilen |
| `game.drop_weapon(id, position)` | Waffe zum Aufheben hinlegen |
| `game.action(name, text, taste)` | Neue Taste. Spieler können sie in den Optionen ändern |

Objekte haben `position()`, `set_position(p)`, `velocity()`, `set_velocity(v)`, `exists()` und `remove()`. Positionen sind `{ x = 1, y = 2, z = 3 }` oder `{ 1, 2, 3 }`.

### match

`match.phase(name, sekunden)`, `match.current_phase()`, `match.finish(sieger)`, `match.restart()`, `match.teams()`, `match.team_score(team)`, `match.add_team_score(team, punkte)`, `match.goal(zahl)` (Anzeige neben dem Punktestand), `match.attackers(team)` (dieses Team greift an, die Figuren folgen) und `match.setting(name)` mit `kill_limit`, `time_limit`, `respawn_time`, `max_health`, `friendly_fire` und allen Einstellungen des Modus.

### Spieler

- **Lesen:** `name()`, `team()`, `alive()`, `health()`, `kills()`, `deaths()`, `position()`, `velocity()`, `eye()`, `look()`, `on_ground()`, `crouching()`, `weapon()`
- **Ändern:** `set_team(t)`, `set_health(h)`, `hurt(schaden, angreifer)`, `respawn()`, `add_kills(n)`, `set_position(p)`, `set_velocity(v)`, `give(waffe)`
- **Ausrüstung und Geld:** `money()`, `set_money(n)`, `armor()`, `set_armor(n)`, `helmet()`, `set_helmet(b)`, `has_item(id)`, `give_item(id)`, `take_item(id)`, `set_shop(offen)`, `refill()` (Munition auffüllen), `reset_inventory()`
- **Runden:** `set_frozen(b)`, `set_spawn_group(name)`, `relocate()` (neuer Startpunkt, Ausrüstung bleibt), `bench()` (setzt aus), `using()` (hält `E`)
- **Bewegung:** `set_movement{ speed = 1.2, gravity = 0.5, jump = 1.5, air_jumps = 1 }`. Gilt bis zum nächsten Leben.
- **Verkleiden:** `disguise{ model = "assets/props/kiste.glb", size = { 0.9, 0.9, 0.9 } }`. Alle sehen das Modell statt der Figur, Treffer zählen nach der Größe, der Spieler selbst sieht sich von hinten. `disguise(nil)` beendet es, ein neuer Start auch. Der Ursprung des Modells liegt am Boden.
- **Anzeigen:** `cover("#000000", sekunden)` (Bildschirm verdecken, 0 beendet es), `notice(text)`, `message(text)` (Zeile oben rechts), `hud(name, text)` (leerer Text löscht die Zeile), `menu(titel, { "A", "B" }, funktion(nummer))`, `sound(datei, lautstärke)`
- `player.id` und `player.data`. In `data` kannst du eigene Werte ablegen, sie gelten bis der Spieler geht.

Texte sind am besten Loca-Schlüssel, dann sieht jeder seine Sprache. Werte folgen nach einem senkrechten Strich: `player:notice("meine.nachricht|" .. player:name())` füllt `{0}` im Text.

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

`teams` ist 0 oder 2. Weitere Angaben:

| Feld | Bedeutung |
|---|---|
| `shop` | Spieler haben Geld und können kaufen, sobald das Skript den Laden öffnet |
| `drops` | Waffen fallen zu Boden und lassen sich aufheben |
| `bannedWeapons` | Waffen, die es nur gibt, wenn der Host sie freigibt |
| `partyWeapons` | `false`, wenn Spaßwaffen nicht passen. Auch der Host kann sie dann nicht freigeben |
| `startWeapons` | Waffen zu Beginn, wenn `freeWeapons` aus ist |
| `bots` | `false`, wenn Bots den Modus nicht spielen können. Der Host kann dann keine hinzufügen |
| `character` | Alle tragen diese Figur, egal was sie gewählt haben |
| `secret` | Niemand erfährt während des Matches, wer wen getroffen hat: keine Meldungen, keine Zahlen in der Spielerliste, und auch im Netzwerk wird nichts davon verschickt |
| `settings` | Zahlen, die der Host ändern kann: `{ "id": "round_time", "nameKey": "…", "default": 105, "min": 15, "max": 3600 }`. Sie erscheinen von selbst im Menü „Regeln“ |

Vorlage ist [`deathmatch.lua`](../mods/base/gamemodes/deathmatch.lua), ein Modus mit eigener Waffenreihenfolge ist [`gungame.lua`](../mods/base/gamemodes/gungame.lua), geheime Rollen, Leichen und Läden zeigt [`ttt.lua`](../mods/base/gamemodes/ttt.lua), Verkleidungen [`prop_hunt.lua`](../mods/base/gamemodes/prop_hunt.lua), ein ausführliches Beispiel mit Runden und Geld ist [`tactical.lua`](../mods/base/gamemodes/tactical.lua), ein kleiner eigener Modus liegt in [`example_mode`](../mods/examples/example_mode/gamemodes/hot_crate.lua).

### Bots

Bots laufen auf jeder Map von selbst, das Wegenetz entsteht aus den Quadern. Ohne Anweisung suchen sie Gegner. Ein Modus kann ihnen Ziele geben:

```lua
for _, player in ipairs(game.players()) do
    if player:is_bot() then
        player:go_to(game.zone("site_a").position, { radius = 2, use = true })
    end
end
```

- `use = true` heißt: dort stehen bleiben und `E` halten.
- `player:go_to(nil)` lässt den Bot wieder selbst entscheiden.
- `player:buy(id)` kauft für ihn ein.

### Maps, Regeln und Spieler

`game.zone(name)` gibt `position` und `size` einer Zone. `match.maps()` nennt alle Maps, `match.next_map(id)` legt die nächste fest. `match.apply_settings()` übernimmt geänderte Regeln des Hosts, am besten zwischen zwei Runden. `player:kick()` schließt jemanden aus.

### Voreinstellungen

Fertige Regelsätze liegen in `presets/`:

```json
{ "id": "meine_mod:schnell", "nameKey": "preset.schnell", "mode": "base:tactical", "rules": { "win_rounds": 3 }, "bannedWeapons": [] }
```

### Geheimnisse

Was ein Mitspieler nicht wissen darf, sollte den Server nie verlassen. `notice`, `message`, `hud`, `menu` und `sound` gehen nur an den einen Spieler, `game.banner`, `game.spawn` und `game.sound` an alle. `player.data` bleibt auf dem Server.

### Grenzen

- Lua 5.2 mit `string`, `table`, `math` und den Grundfunktionen. Kein Zugriff auf Dateien, Netzwerk oder andere Programme.
- Je Aufruf höchstens 2 Millionen Schritte und 50 ms, je Mod 64 MB Speicher.
- Nach 20 Fehlern wird eine Mod bis zum Ende abgeschaltet. Die Meldung steht im Protokoll des Servers.
- Höchstens 512 Objekte und 16 Tasten gleichzeitig.

## Mods in C#

Fast alles geht mit Lua. C# lohnt sich nur für Dinge, die Lua nicht kann. Der Preis dafür: Der Code hat vollen Zugriff auf den Rechner. Deshalb gelten andere Regeln:

- C#-Mods liegen in einem eigenen Ordner `csharp_mods`, neben `mods` oder im Benutzerordner. Das Spiel zeigt den Ort an, wenn eine C#-Mod fehlt. Im normalen Ordner werden sie abgelehnt.
- Das Spiel überträgt **nie** eine DLL. Jeder kopiert sie selbst.
- Vor dem ersten Einschalten kommt eine Warnung. Die Erlaubnis gilt nur für genau diese Datei. Nach jeder Änderung fragt das Spiel neu.

`mod.json` bekommt einen zusätzlichen Eintrag:

```json
"csharp": { "file": "meine_mod.dll", "runs": "server" }
```

| `runs` | Bedeutung |
|---|---|
| `server` | Nur der Host braucht die DLL. Texte, Modelle und Lua-Skripte der Mod bekommen die Mitspieler wie immer automatisch. |
| `both` | Alle brauchen genau dieselbe Datei. Wem sie fehlt, der sieht vor dem Beitritt Name, Version und Prüfsumme. |

Die DLL enthält genau eine öffentliche Klasse mit `IServerMod`, bei `both` dazu eine mit `IClientMod`:

```csharp
public sealed class MeineMod : IServerMod
{
    public void Start(IServerModContext game)
    {
        game.On("PlayerDeath", happened => (happened["killer"] as IScriptPlayer)?.Notice("Treffer!"));
        game.Every(60, () => game.Log("Noch eine Minute vorbei"));
    }
}
```

- Ereignisse und Felder sind dieselben wie in Lua. `happened.Cancel = true` verhindert, `happened.Number` ändert Schaden oder Preis.
- `game.World` bietet Spieler, Objekte und Regeln. Alle Aufrufe kommen aus dem Thread des Servers. Eigene Threads dürfen darauf nicht zugreifen.
- Es gibt **keine** Zeit- und Speichergrenzen. Eine Endlosschleife hält den Server an.
- Nach 20 Fehlern wird eine Mod abgeschaltet, wie bei Lua.
- `IClientModContext` gibt den Knoten des laufenden Spiels (`Scene`) und die Verbindung (`Client`) als `object` heraus. Was darunter liegt, kann sich mit jeder Version ändern.

Fertiges Beispiel: [`examples/example_streak`](../examples/example_streak). `dotnet build examples/example_streak` legt die fertige Mod in `examples/example_streak/bin/example_streak`. Diesen Ordner nach `csharp_mods` kopieren.

Auf dem dedizierten Server gibt es kein Menü. Er nennt beim Start die Prüfsumme, erlaubt wird sie mit `--trust <Prüfsumme>`.

## Verteilung

- Jede Datei geht möglichst nur einmal vom Host ins Netz, in Blöcken von 1 MB. Den Rest geben die Spieler untereinander weiter. Jeder Block wird geprüft, bevor er benutzt oder weitergegeben wird.
- Einmal geladene Dateien bleiben gespeichert. Ändert sich eine Mod, wird nur das Neue geladen. Nach einem Abbruch geht es an derselben Stelle weiter.
- Der Host stellt unter **Regeln** die Bandbreite und die Wartezeit nach einem Mod-Wechsel ein. Jeder Spieler stellt unter **Optionen → Mods von Servern** ein, ob er weitergibt, wie viel Platz der Speicher belegen darf und wie viel er höchstens lädt.
- Der Host kann im laufenden Spiel unter **Esc → Mods** andere Mods wählen, nach dem Match oder sofort. Alle treten von selbst wieder bei.
