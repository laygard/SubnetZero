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
6. Damit im Menü ein richtiger Name statt `meine_mod` steht, `loca/de.json` und `loca/en.json` anlegen:

   ```json
   { "mod.meine_mod.name": "Meine erste Mod" }
   ```

Fehler zeigt das Mod-Menü mit Datei und Grund an.

**Etwas geändert?** Das Spiel liest die Dateien beim Start und beim Umschalten im Menü. Also die Mod unter **Mods** aus- und wieder einschalten. Im laufenden Spiel geht das als Host mit **Esc → Mods**, danach „Sofort verwenden“.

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
| `presets/` | [Fertige Regelsätze](#voreinstellungen) für den Host |
| `scripts/` | Allgemeine Lua-Skripte, laufen in jedem Modus |
| `loca/` | Texte, je Sprache eine Datei (`de.json`, `en.json`) |
| `assets/` | Modelle, Bilder, Töne |

**Regeln**

- Dateinamen nur mit `a-z`, `0-9`, `-`, `_` und `.`, alles klein geschrieben. So funktionieren sie unter Windows, Linux und macOS.
- Erlaubt sind `.json`, `.glb`, `.png`, `.jpg`, `.ktx2`, `.ogg`, `.wav`, `.txt`, `.md` und `.lua`.
- Teilen sich mehrere Modelle ein Bild, muss es nicht in jeder `.glb` stecken: Ein kleines Ersatzbild mit dem Namen der Datei, zum Beispiel `meine_mod:assets/stoff.ktx2`, wird beim Laden durch diese Datei ersetzt. Das spart Grafikspeicher. So machen es die Figuren des Grundspiels mit `tools/assets/figure_pictures.py`.
- Die Id einer Mod hat 2 bis 40 Zeichen aus `a-z`, `0-9`, `-` und `_` und beginnt mit einem Buchstaben.
- Neue Inhalte brauchen eine Id mit dem Namen der Mod: `"id": "meine_mod:falke"`.
- `"change": "andere_mod:id"` ändert nur die genannten Werte. Dieselbe `"id"` wie ein vorhandener Inhalt ersetzt ihn ganz.
- `"assets/bild.png"` meint die eigene Mod, `"base:assets/bild.png"` eine andere.
- Ändern zwei Mods dasselbe, gewinnt die später geladene. Das Mod-Menü zeigt solche Fälle an.
- Kommentare mit `//` sind in JSON-Dateien erlaubt. Ein Tippfehler in einem Feldnamen ist ein Fehler, nur in Maps wird er stillschweigend übergangen.
- `"nameKey"` ist ein Schlüssel aus `loca/`. Fehlt der Text in einer Sprache, gilt der englische, fehlt auch der, steht der Schlüssel selbst da.

## Waffen

Alle Werte stehen in den Dateien unter [`mods/base/weapons`](../mods/base/weapons). Am einfachsten kopierst du eine davon. `menuPosition` ist die Ziffer im Waffenmenü. `side` (`"attackers"` oder `"defenders"`) gibt die Waffe im Kaufmenü nur einer Seite, `counterpart` nennt dazu die Waffe, die die andere Seite beim Kauf einer Ausrüstung stattdessen bekommt.

**Bild im Kaufmenü:** ein weißer Umriss als `.png` mit demselben Namen neben dem Modell, Lauf nach rechts, mit durchsichtigen Lücken zwischen den Teilen. Ohne Bild fotografiert das Spiel das Modell selbst, das dauert beim ersten Öffnen einen Moment. `tools/assets/weapon_icons.py` erzeugt die Bilder und muss nach jeder Änderung am Modell noch einmal laufen.

**Scharfe Bilder für die eigene Hand:** Neben `waffe.glb` dürfen `waffe_close_albedo.jpg`, `waffe_close_normal.jpg` und `waffe_close_orm.jpg` liegen, mit derselben Aufteilung wie die Bilder im Modell, aber größer: bis 4096 × 4096, Breite und Höhe durch 4 teilbar. Bilder über 2048 × 2048 packt das Spiel beim Laden selbst für die Grafikkarte, sie belegen dann je rund 22 MB; kann die Karte das nicht, werden sie auf 2048 verkleinert. Das Spiel lädt sie ab mittlerer Grafik im Hintergrund nach, und nur für die Waffe, die man gerade selbst hält. Alle drei müssen vorhanden sein. Dasselbe gilt für die Arme einer Figur (`arme_close_albedo.jpg` und so weiter neben `arme.glb`).

**Modell** (`"model"`, `.glb`): Ursprung am Griff, Lauf entlang -Z, Y nach oben, Einheit Meter. Zwei leere Objekte dienen als Ankerpunkte:

| Name | Bedeutung |
|---|---|
| `muzzle` | Mündung, dort erscheint das Mündungsfeuer |
| `support_hand` | Position der zweiten Hand. Fehlt der Punkt, wird die Waffe einhändig gehalten |
| `sight` | Durch diesen Punkt schaut das Auge beim Zielen: Mitte der hinteren Visierung oder des Rings einer Optik |
| `eject` | Hier fliegen die Hülsen heraus. Fehlt der Punkt, passt meist die rechte Seite über dem Griff |
| `muzzle_left` | Nur für Waffen in beiden Händen: Mündung der linken. Das Modell enthält beide im Abstand von 34 cm, `support_hand` liegt dann am linken Griff |

**Hände:** Neben dem Modell darf eine Datei mit demselben Namen und der Endung `.grips.json` liegen, zum Beispiel `gewehr.glb` und `gewehr.grips.json`. Darin steht, wo beide Hände liegen und wie jeder Finger gebeugt ist: `grip`, `support` und fürs Nachladen `magazine`, `handle` oder `handle_right`, `shell` und `cover`. Ohne die Datei nimmt das Spiel die Hände einer ähnlichen Waffe. Erzeugen: Waffe in `WEAPONS` von `tools/assets/grips.py` eintragen und `python3.13 tools/assets/grips.py gewehr` starten. Nachmessen in eigener Sicht und an der Figur: `tools/assets/check_hands.py`, die Anleitung steht am Anfang der Datei.

**Bewegliche Teile:** Eigene Objekte im Modell mit diesen Namen bewegen sich von selbst. Alle sind freiwillig, ohne sie bewegt sich die ganze Waffe.

| Name | Bewegung |
|---|---|
| `bolt` | Verschluss, Schlitten oder Kammergriff |
| `pump`, `lever` | Vorderschaft oder Unterhebel, mit passendem `cycle` |
| `cylinder`, `barrels` | Trommel eines Revolvers oder Werfers, abklappende Läufe |
| `cover` | Deckel über dem Gurt, vorn aufgehängt. Klappt beim Nachladen mit `"reloadStyle": "belt"` auf |
| `magazine` | Wird beim Nachladen herausgenommen und fällt zu Boden. Fehlt es, nimmt das Spiel ein einfaches Magazin |
| `rounds` und `follower` | Unter `magazine`: die Patronen oben im Magazin und die Platte, die bei leerem Magazin hochkommt. Das Spiel zeigt immer nur eins davon. Beide dürfen fehlen. Erzeugen: `tools/assets/magazine_rounds.py` |
| `round` | Sichtbares Geschoss, zum Beispiel der Bolzen einer Armbrust. Verschwindet mit dem Schuss |
| `spinning` | Läufe, die sich mit `spinUpSeconds` drehen |

Bei den mitgelieferten Modellen trennt `tools/assets/weapon_split.py` diese Teile ab.

**Handhabung:**

| Feld | Bedeutung |
|---|---|
| `cycle` | `self` (Standard), `pump`, `bolt`, `lever` oder `none`. Bei den drei mittleren kommt die Hülse erst beim Durchladen heraus |
| `reloadStyle` | Ablauf des Nachladens: `magazine` (Standard), `shells` (Patrone für Patrone), `cylinder`, `break`, `belt`, `front`. Die Dauer kommt immer aus `reloadSeconds`, mal der Regel „Nachladezeit“ (normal 90 %) |
| `cases` | Hülsen: `none`, `pistol`, `rifle`, `large`, `shell`. Ohne Angabe nach der Klasse |
| `flash` | Größe des Mündungsfeuers, 1 wie bei einem Gewehr, 0 für keines |
| `swing` | Nahkampf: `stab`, `slash`, `swing`, `chop`, `slap`, `claw` (abwechselnd mit beiden leeren Händen) |
| `reserved` | `true`: Die Waffe steht in keinem Menü und keiner Liste, nur ein Skript kann sie geben, siehe `set_loadout`. So sind die Klauen der Zombies gebaut |

**Rückstoß:** `recoil` ist das Muster in Grad (rechts, oben) nach 0, 1, 2 … Schüssen. Die Ansicht wird schnell dorthin gestoßen, bleibt kurz stehen und kehrt weich zurück. Das Fadenkreuz zeigt immer, wohin der nächste Schuss geht. Waffen für einzelne Schüsse brauchen mindestens zwei Einträge, sonst haben sie keinen Rückstoß.

| Feld | Bedeutung |
|---|---|
| `recoilRecoveryPerSecond` | Tempo der Rückkehr. 8 braucht etwa 0,4 s, 4 etwa doppelt so lang |
| `recoilHoldSeconds` | Pause nach dem letzten Schuss, bevor die Rückkehr beginnt |
| `recoilRandom` | Zufälliger Anteil jedes Stoßes, 0.18 heißt 18 %. Auf Server und Client gleich |
| `bloomPerShot`, `bloomMax` | Zusätzliche Streuung in Grad je Schuss ab dem dritten einer Serie, und ihre Grenze |

Außer dem Tempo haben alle passende Werte je Klasse und können fehlen.

**Zielen über Kimme und Korn:** Geht mit der rechten Maustaste bei jeder Schusswaffe ohne `zoomFov`. Der Block `aim` ist freiwillig, was fehlt, kommt aus der Klasse:

```json
"aim": { "fov": 48, "spreadFactor": 0.4, "speedFactor": 0.7, "seconds": 0.2, "sight": [0, 0.11, -0.01], "eye": 0.2, "dot": true }
```

`fov` ist das Blickfeld (normal 62), `spreadFactor` der verbleibende Anteil der Streuung, `speedFactor` das Tempo beim Gehen. `sight` ist derselbe Punkt wie das leere Objekt im Modell und hat Vorrang, `eye` der Abstand des Auges dazu in Metern, `rise` hebt das Auge um so viele Meter über diesen Punkt und kippt die Mündung passend hoch (für Waffen, die nur vorn ein Korn haben), `dot` ein Leuchtpunkt in der Optik. `lens` ist der Radius des Glases in Metern: Der Leuchtpunkt liegt dann weit weg auf dem Ziel und nur innerhalb des Glases. `"enabled": false` schaltet das Zielen ab.

**Zielfernrohr mit echter Linse:** Eine Waffe mit `zoomFov` zeigt das vergrößerte Bild nur im Glas, wenn sie `"aim": { "lens": 0.0142 }` hat. `sight` ist dabei die Mitte des hinteren Glases und `lens` sein Radius in Metern, `eye` der Abstand des Auges. Ohne `lens` füllt das Zielfernrohr wie früher den ganzen Bildschirm.

**Feuermodus:** `"fireModes": ["automatic", "burst", "single"]` legt fest, was `V` durchschaltet. Der erste gilt am Anfang. `burst` braucht `"burst"` ab 2. Ohne Liste bekommen automatische Pistolen, Maschinenpistolen, Gewehre und Schrotflinten auch Einzelfeuer.

**Feuerstoß:** `"burst": 3` gibt drei Schüsse je Abzug im Takt von `burstRpm`. `fireRateRpm` bestimmt dann die Pause danach. Dazu gehört `"automatic": false`.

**Nahkampf:** Waffen mit `"slot": 3` ersetzen das Messer. Die mit `"default": true` hat jeder von Anfang an, sie lässt sich nicht sperren.

**Kaufen:** `price` ist der Preis, `killReward` das Geld für einen Kill (ohne Angabe gilt die Regel des Modus), `armorPenetration` der Anteil des Schadens, der durch eine Weste geht.

**Schaden nach Entfernung:** `damage` ist der Schaden aus der Nähe, bei mehreren Kugeln je Kugel. `"damageFalloff": [[5, 1], [12, 0.45], [20, 0.2]]` nennt Paare aus Metern und dem Anteil, der dort übrig ist: bis 5 m alles, auf 12 m 45 %, ab 20 m 20 %, dazwischen gleichmäßig. Die Meter müssen steigen, der Anteil darf nur sinken (über 0, höchstens 1), höchstens 16 Paare. Einfacher geht es mit `"damageKeptPer25m": 0.8`: Je 25 m bleiben 80 % übrig. Steht beides da, gilt `damageFalloff`. Ändert eine Mod bei einer vorhandenen Waffe nur `damageKeptPer25m`, fällt deren Kurve weg.

**Granaten** sind Waffen mit `"class": "grenade"`, `"slot": 4` und einem Block `grenade`:

```json
"grenade": { "effect": "smoke", "fuseSeconds": 1.9, "throwSpeed": 16, "radius": 3.6, "durationSeconds": 16 }
```

| `effect` | Wirkung |
|---|---|
| `explosion` | Schaden im Umkreis von `radius`, mal der Regel „Explosionsradius“ (normal 150 %, der Radius in der Datei gilt für 100 %). Mit `"sticky": true` bleibt sie an der ersten Wand oder dem ersten Mitspieler hängen |
| `flash`, `smoke` | Blendet, nimmt die Sicht |
| `fire` | Brennt `durationSeconds` lang am Boden. `damage` gilt hier je Sekunde. Rauch löscht das Feuer |
| `decoy` | Klingt wie die Waffe des Werfers |

`magazine` ist die Anzahl, die man höchstens tragen kann.

**Besondere Waffen** kommen ebenfalls ohne Code aus:

| Feld | Bedeutung |
|---|---|
| `projectile` | Geschoss mit Flugzeit statt sofortigem Treffer: `{ "speed": 30, "gravity": 1, "radius": 5, "model": "assets/geschoss.glb" }`. Mit `radius` explodiert es beim Aufprall, ohne trifft es nur eine Person und bleibt sonst in der Wand stecken. `loads` nennt Granaten, die stattdessen verschossen werden können, zum Beispiel `["base:grenade_smoke"]`. Gewechselt wird mit der Taste für den Feuermodus, die Granate wirkt beim Aufprall Auf Platz 3 wird daraus eine Wurfwaffe: `magazine` ist die Zahl der Stücke, sie drehen sich im Flug, lassen sich wieder aufheben, und nach dem letzten ist das Messer zurück |
| `twoHanded` | `true` für Waffen auf Platz 2 und 3, die beide Hände brauchen. Sie lassen sich nicht neben einem Schild benutzen |
| `shield` | Macht daraus einen Schild, siehe unten. Nur auf Platz 1, ohne Magazin |
| `burn` | Wer getroffen wird, brennt weiter: `{ "damagePerSecond": 12, "seconds": 3 }` |
| `spinUpSeconds` | So lange muss der Abzug vor dem ersten Schuss gehalten werden |
| `look` | Aussehen des Schusses: `bullet`, `hidden` (nur ein schwaches Glimmen an der Mündung, keine Spur), `flame`, `spark`, `confetti`, `paint` |
| `loudness` | 0 bis 1, wie weit man den Schuss hört. Auch Bots richten sich danach |
| `party` | Spaßwaffe. Es gibt sie nur in Modi, die solche Waffen erlauben |
| `harmless` | `true`: Die Waffe macht kaum Schaden, sie ist für etwas anderes da, wie der Laubbläser. Bots nehmen sie nicht, und Gun Game lässt sie aus |

**Schilde** sind Waffen auf Platz 1 mit einem Block `shield`. Die Waffenwerte selbst (`damage`, `range`, `fireRateRpm`) gelten für den Stoß damit. Alle Längen in Metern, alles ist freiwillig:

```json
"shield": { "width": 0.6, "height": 1.2, "windowWidth": 0.36, "windowHeight": 0.18, "windowBelowTop": 0.2, "windowHealth": 260, "raisedSpeed": 0.72, "blastShare": 0.35, "push": 6 }
```

| Wert | Bedeutung |
|---|---|
| `width`, `height`, `thickness` | So groß ist die Fläche, die Kugeln aufhält. Das Modell muss dazu passen: Mitte im Ursprung, Vorderseite nach -Z |
| `windowWidth`, `windowHeight`, `windowBelowTop` | Fenster, gemessen von der Oberkante bis zu seiner Mitte |
| `windowHealth`, `cracks` | Schaden, bis das Glas voller Risse ist (durchlässig wird es nie), und Bilder dafür. Sie liegen auf dem Teil `glass` des Modells |
| `distance`, `left` | Abstand vor den Augen und Versatz nach links, wenn er oben ist |
| `loweredLeft`, `loweredAbove`, `loweredTurn` | Wo er gesenkt hängt: Abstand zur Körpermitte, Höhe über dem Boden, Drehung in Grad |
| `raiseSeconds` | Zeit zum Heben und Senken |
| `raisedSpeed`, `loweredSpeed`, `raisedSpread` | Faktoren für Tempo und Streuung |
| `reloadSpeed` | Faktor für das Tempo, solange die Waffe daneben nachgeladen wird. Der Schild hängt dann immer an der Seite |
| `blastShare` | Anteil einer Explosion, der von vorne noch durchkommt |
| `push` | Wie schnell ein Stoß jemanden wegschiebt, in Metern pro Sekunde |

Leere Objekte im Modell zeigen, wo die Hände hingehören: `grip_left` am Griff, `grip_right` am Rand. Das Modell des Grundspiels kommt aus `tools/assets/shield.py`.

Die Klasse `special` erscheint im Menü zusammen mit den Nahkampfwaffen. Beispiele sind Armbrust, Granatwerfer und Flammenwerfer im Grundspiel und die mitgelieferte Mod [`mods/fun`](../mods/fun).

**Töne** (`"sounds"`): je eine `.ogg`- oder `.wav`-Datei oder eine Liste davon. Aus einer Liste nimmt das Spiel jedes Mal eine andere, so klingt Dauerfeuer nicht nach Maschine.

| Name | Wann |
|---|---|
| `shot` | Schuss, Schlag oder Wurf |
| `shot_far` | Schuss aus der Ferne, wird ab 35 m eingeblendet und ersetzt `shot` ab 75 m. Darf fehlen |
| `reload` | Nachladen, ein Ton über die ganze `reloadSeconds`. Das Spiel passt sein Tempo an die Regel „Nachladezeit“ an |
| `dry` | Abzug ohne Munition. Darf fehlen |
| `spin_up`, `spin_down` | Nur mit `spinUpSeconds`: Motor vom Anlaufen bis zum Ende des Feuers, danach das Auslaufen |

**Eigene Aufnahmen einsetzen:** Nur Aufnahmen verwenden, die du selbst gemacht hast oder deren Lizenz die Weitergabe erlaubt. Mono, 44,1 kHz, der Knall beginnt sofort (höchstens 1 ms Stille davor), Spitze bei etwa -1 dB, am Ende ausgeblendet. Bei automatischen Waffen sollte der Ton nach einem Schussabstand schon um etwa 15 dB gefallen sein, sonst verschwimmt das Dauerfeuer. Dann eine Mod mit den Dateien anlegen:

```json
{ "change": "base:rifle_allround", "sounds": { "shot": ["assets/knall_1.wav", "assets/knall_2.wav"], "reload": "assets/nachladen.wav" } }
```

`python tools/assets/sound_compare.py <mods/base>` findet Waffen, die zu leise oder einander zu ähnlich sind.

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

- **Beschreibung:** Ein Text mit dem Schlüssel des Namens und `.description` am Ende (hier `map.hof.description`) steht im Menü, in der Serverliste und auf dem Ladebildschirm. Ohne ihn bleibt die Stelle leer.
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
- **Für King of the Hill** ist nichts nötig, das Spiel sucht offene Stellen, die für beide Teams etwa gleich weit sind. Wer sie selbst festlegen will, setzt eine oder mehrere Zonen mit dem Namen `hill`. Es zählt der Boden unter ihrer Mitte, die Größe des Kreises bestimmt der Host.
- **Für Capture the Flag** ist auch nichts nötig. Mit den Startgruppen `defend` (Blau) und `attack` (Rot) steht jede Flagge bei ihren Startpunkten, sonst an den beiden Enden der Map, und die Teams starten dort. Wer die Stellen selbst festlegen will, setzt die Zonen `flag_1` (Blau) und `flag_2` (Rot). Auch hier zählt der Boden unter der Mitte.
- `zones` lösen in Skripten `ZoneEntered` und `ZoneLeft` aus.
- **Hühner:** In Zonen mit dem Namen `chickens` laufen Hühner herum, solange der Host Tiere erlaubt (`mods/base/scripts/animals.lua`). Es dürfen mehrere Zonen so heißen. Der Boden darin sollte möglichst eben sein.
- Für 32 Spieler sollten es mindestens 32 Startpunkte sein.
- Licht wird live berechnet. Vorberechnen ist nicht nötig.

**Andere Oberflächen ohne neues Modell:** `"looks": { "base:brick": "base:brick_photo" }` in einer Map zeichnet jede Fläche `base:brick` mit einem anderen Material. Schritte, Einschüsse und Durchschlag richten sich weiter nach dem ursprünglichen. Die Materialien mit `_photo` sind aus Fotos entstanden. Bei den bemalten Teilen geht das nur für `wear` (Spuren der Zeit) und `leaves` (Laub). Dafür braucht das neue Material `"sheet": true` und ein Bild mit derselben Aufteilung.

**Bilder auf dem Boden**, etwa Schlaglöcher, stehen in `overlays` (höchstens 64): `{ "look": "base:road_hole_1", "position": [5.5, 0, 9.5], "size": [3.4, 0.85], "yaw": 20 }`. `look` ist ein Material mit `"sheet": true`, `size` Breite und Länge in Metern. Sie ändern nur das Aussehen.

**Kleine Dinge fürs Auge**, etwa Unkraut an einer Wand, stehen in `details` (höchstens 600): `{ "model": "assets/details/weed_shrub.glb", "part": "weed_shrub_1", "position": [3.1, 0, 5.2], "yaw": 40, "scale": 0.9 }`. `part` ist ein einzelner Teil des Modells, ohne Angabe erscheint das ganze. `lean` kippt es um so viele Grad nach vorn, `stretch` macht es entlang seiner Breite länger (1 ist normal, 0,1 bis 10), so stehen die Bauzäune aus `site_fence.glb` in Reihen. Sie halten niemanden auf, gehen nicht kaputt und sind auf jeder Grafikstufe zu sehen. Heißt das Material eines Modells `weeds`, bewegt es sich leicht im Wind. `tools/assets/details.py` verteilt sie auf den eigenen Maps. Auch Möbel, die nur zu sehen sind, stehen dort. In den Maps des Spiels setzt `tools/assets/furnish.py` die Einrichtung aller Räume aus `room_furniture.py`.

**Rasen aus Halmen:** `"lawn": { "picture": "assets/maps/my_lawn.png", "look": "base:lawn", "reach": 42 }` lässt auf einer Map Gras wachsen. `reach` ist die halbe Breite der Fläche in Metern, von der Mitte der Map aus. `picture` ist doppelt so breit wie hoch: Links steht für jede Stelle die Länge der Halme im Rot (255 sind 16 cm, 0 kein Gras) und die Höhe des Bodens in Grün und Blau, rechts die Farbe des Bodens. `look` ist ein Material mit `"sheet": true`, oben kurzes und unten langes Gras. Für eigene Maps schreibt `tools/assets/lawn.py` beides aus dem fertigen Modell. Das Gras ist nur ein Bild, es hält niemanden auf und ist zu kurz, um sich darin zu verstecken. Im Kompatibilitäts-Renderer fehlt es und auf niedriger Grafikstufe auch. Auf mittlerer wächst etwas weniger.

**Laub und Efeu:** `"growth": { "litter": 1, "climbers": [{ "position": [-32.98, 0, 21.3], "yaw": -90, "width": 2, "height": 6.2, "seed": 3 }] }` lässt eine Map alt und bewohnt aussehen. `litter` von 0 bis 2 verteilt Laub, Steinchen und Gras in den Fugen, das meiste davon an den Wänden. Jeder Eintrag in `climbers` (höchstens 32) ist ein Efeu: `position` ist der Fuß direkt auf der Wand, `yaw` die Richtung, in die die Wand schaut, `width` und `height` in Metern bis 12, und eine andere Zahl bei `seed` ergibt eine andere Pflanze. Alles ist nur ein Bild und hält niemanden auf. Auf niedriger Grafikstufe und im Kompatibilitäts-Renderer fehlt es. Freie Stellen ohne Türen und Fenster sucht `python3 tools/assets/ivy_places.py mods/base MAP 12`, mit `--write` trägt es sie ein.

**Bäume in der Ferne:** `"forest": { "look": "base:far_trees", "tints": ["#5c6e3e"], "trees": [[64.9, 13.2, -80.3, 8.4, 0, 89, 0]] }` stellt Bäume auf die Hügel weit hinter der Grenze einer Map (höchstens 6000). Jede Zeile besteht aus x, y, z, Größe in Metern (0,5 bis 60), Art (Zeile im Bild, ab 0), Drehung in Grad und Nummer der Farbe in `tints`. Es sind Bilder, die sich zum Auge drehen, deshalb gehören sie mindestens 50 m weit weg. `look` ist ein Material mit `"sheet": true`: Jede Zeile zeigt einen Baum aus acht Richtungen, `normal` enthält die Richtung der Blätter in Rot und Grün und in Blau, wie offen eine Stelle liegt. Das Bild des Spiels stammt aus `tools/assets/photo_far_trees.py`: Art 0 und 1 sind Laubbäume, 2 und 3 Kiefern, 4 ist eine Zypresse (Modell aus `cypress.py`). Wälder und Hecken legt `python3 tools/assets/wild_woods.py mods/base MAP` auf die Hügel, einzeln gesetzte Bäume bleiben dabei stehen.

**Mehrere Stockwerke:** Das Radar zeigt sonst überall den tiefsten Boden. Liegen ganze Stockwerke übereinander, stehen ihre Höhen in `floors`, zum Beispiel `"floors": [0, 5, 10]`. Dann zeigt es immer das Stockwerk, auf dem man gerade ist.

**Kriechgänge:** Gänge unter 1,8 m Höhe gehen nur geduckt (mindestens 1,35 m hoch, 1,2 m breit). Mit `"crawlways": true` benutzen auch Bots sie.

**Alarm:** Auf Maps mit `redAlert` im Licht blinken die Lampen rot, und eine Hupe läuft, solange die Ladung tickt. `"alarmButtons": [[35.3, 4.5, 3.4]]` nennt die Mitte jedes Knopfes an der Wand, mit dem man den Alarm für alle an- und ausschaltet. Den Knopf selbst zeigt das Modell der Map. Mit der Regel `permanent_alarm` läuft der Alarm auf solchen Maps das ganze Match, nur ein Teil der Lampen bleibt als rote Notbeleuchtung an, und die Knöpfe schalten nichts ab.

**Steigendes Wasser** steht in `water`. Es bedeckt immer die ganze Map, es zählt also nur die Höhe:

```json
"water": { "start": -0.4, "steps": [4.6, 9.6, 14.6], "last": 16.4 }
```

| Feld | Bedeutung |
|---|---|
| `start` | Höhe am Anfang, meistens knapp unter dem tiefsten Boden |
| `steps` | Höhen, auf denen es stehen bleibt, von unten nach oben |
| `last` | Eine weitere Stufe für Modi, in denen niemand während der Runde zurückkommt. Danach sollte noch ein kleiner Platz trocken sein |
| `dry`, `rise`, `wait` | Sekunden bis zur ersten Stufe, für jede Stufe und dazwischen, ohne Angabe 60, 40 und 35 |
| `warn` | So lange vor jeder Stufe heult die Sirene, ohne Angabe 15 |
| `stay`, `drain` | In Modi mit neuem Leben: Sekunden auf der höchsten Stufe und zum Abfließen, ohne Angabe 80 und 60. Danach beginnt alles von vorn |

Die Zeit beginnt mit jeder Runde neu, also mit `game.clear_field()`, und steht still, solange die Phase `waiting` läuft. Startpunkte unter Wasser benutzt das Spiel nicht. Deshalb braucht jede Ebene eigene, auch die höchste.

**Becken und Meer** stehen in `pools`: `"pools": [{ "center": [0, -0.73, -2], "size": [18, 1.14, 8] }]`. Die Oberseite ist die Wasserfläche, die Unterseite liegt knapp unter dem Grund. Das Wasser selbst zeichnet das Modell der Map. In einem Becken schwimmen nur lose Sachen, Spieler nicht. Was treiben soll, steht in `decor` auf dem Grund des Beckens, das Spiel hebt es an die Oberfläche.

**Zerstörbare Wände** stehen in `breaches`. An diesen Stellen öffnen Explosionen die Wand in Stufen: erst Risse und ein Guckloch, dann ein schmaler Durchgang von etwa 1,4 m, und weitere oder stärkere Treffer machen ihn breiter, bis höchstens zur ganzen `size`. Unter etwa 2 m Breite gibt es nur zwei Größen, unter 1,65 m nur eine. Ab 2,6 m Höhe bricht immer die ganze Höhe heraus. Der schmale Durchgang liegt bis zu 25 cm neben der Mitte, damit Bots ihn benutzen können.

```json
"breaches": [
  { "kind": "brick", "center": [12.2, 1.2, 2.75], "size": [0.4, 2.4, 2.4] }
]
```

Ziegel (`brick`) brechen entlang der Fugen: eine Reihe ist 7 cm hoch, ein Ziegel 23,3 cm lang, gezählt vom Nullpunkt der Map. Ein eigenes Bild für `base:brick` passt am Lochrand genau, wenn es dieses Raster hat (wie `base:brick_photo`: 1,4 m mit 20 Reihen und 6 Ziegeln). Abgeplatzter Putz aus dem Bogen `wear` (`loss_1`, `loss_2`) gibt nur die Form vor und zeigt dieselbe Mauer. Lose Ziegel nehmen ihre Farben aus dem Bild. `base:mud_brick` ist dieselbe Mauer aus Lehmziegeln, dazu passt `"base:brick_rubble": "base:mud_rubble"`. Dinge, die direkt neben einer aufbrechenden Wand stehen, bekommen 60 Schaden, außer sie können explodieren.

| Feld | Bedeutung |
|---|---|
| `kind` | `concrete` (Beton mit Eisen), `brick` (Ziegel mit Putz), `sheet` (Blech) oder `wood` (Holz). Bestimmt das Aussehen und wie viel die Wand aushält: Beton am meisten, Holz am wenigsten. Holz lässt sich auch zerschießen |
| `center`, `size` | Mitte und Größe des Stücks. Die kürzeste Seite geht durch die Wand und ist so dick wie sie. Erlaubt sind 1,4 bis 6 m Breite, 2,1 bis 6 m Höhe (in Decken ab 1,4 m) und höchstens 1,2 m Dicke |
| `variant` | Form des Lochs, eine von dreien. Ohne Angabe wechseln sie sich von Stelle zu Stelle ab |

- Das Loch wird beim Laden aus dem Modell geschnitten, das Modell braucht dafür nichts Besonderes. Nur ein Netz, das mehrmals auf der Map steht, bleibt ganz. Ohne Modell sieht man kein Loch. Die Bruchstücke baut das Spiel.
- Auf beiden Seiten muss Boden und Platz zum Durchgehen sein. Bots finden den neuen Weg von selbst.
- Was am Modell der Wand hängt, etwa ein Regal, bleibt in der Luft stehen. Solche Stellen besser auslassen, ebenso die Wände am Rand der Map.
- Höchstens 200 Stellen je Map. Wände, die der Host nicht sprengen lassen will, schaltet er mit der Regel `breakable_walls` ab.
- `--autotest walls --map meine_mod:hof --screenshots ordner` sprengt je zwei Wände jeder Art und macht Bilder davon, mit `--numbers 3,7` nur die mit diesen Nummern, gezählt ab 0.

**Große Sachen, die wegfliegen können,** stehen in `things`: freistehende Kisten, Säcke und Sonnenschirme. Explosionen kippen sie um und schleudern sie weg, in der nächsten Runde stehen sie wieder da. In Modi mit `stillDecor` bleiben sie fest.

```json
"things": [
  { "kind": "crate", "center": [-8, 0.9, 8], "size": [1.8, 1.8, 1.8], "material": "wood" },
  { "kind": "parasol", "center": [5.5, 1.4, 9.5], "size": [3, 2.8, 3], "material": "metal" }
]
```

| Feld | Bedeutung |
|---|---|
| `kind` | `crate` für alles in Form eines Quaders, `parasol` für einen Sonnenschirm |
| `center`, `size` | Der Raum, den die Sache einnimmt. Alle Quader aus `boxes`, die ganz darin liegen, gehören dazu. Alles aus dem Modell, was ganz darin liegt, fliegt mit (8 cm Spielraum) |
| `material` | `wood`, `metal` oder `plant` (Säcke). Bestimmt Gewicht und Klang |

- Höchstens 255 je Map, Fahrzeuge, Zaunfelder und Zaunfüße zählen mit. Schmutz-Bilder am Boden rund um eine Kiste verschwinden mit ihr.
- Feste Fahrzeuge und die Felder von `site_fence.glb` erkennt das Spiel selbst, sie brauchen keinen Eintrag.
- Eine Sache, die einen Weg versperren oder jemanden einsperren würde, fliegt weniger weit oder bleibt stehen.
- `tools/assets/things.py` trägt die Kisten und Schirme der mitgelieferten Maps ein. Nach einem Neubau eines Modells prüft der Test `ThingsThatCanMoveAreInTheModels`, ob alles noch an seinem Platz steht.

**Wetter und Tageszeit** stehen in `light`. Alle Angaben sind freiwillig:

```json
"light": { "sunHeight": 30, "sunYaw": 34, "sunColor": "#ffe2bc", "clouds": 0.45, "haze": 1.6 }
```

| Feld | Bedeutung |
|---|---|
| `sunHeight` | Höhe der Sonne in Grad, 8 bis 90, ohne Angabe 43 |
| `sunYaw` | Richtung, in die das Licht scheint, in Grad wie bei Startpunkten, ohne Angabe -37 |
| `sunColor`, `sunEnergy` | Farbe und Stärke (0 bis 3, ohne Angabe 1.5) der Sonne. Mit 0 gibt es auf der Map weder Tag noch Nacht, auch wenn der Host es will |
| `ambient` | Helligkeit im Schatten, 0.4 bis 2, ohne Angabe 0.8. Mit gestreutem Licht (hohe Grafik) wirken erst Werte über 1.25 |
| `zenithColor`, `horizonColor` | Himmel oben und am Rand |
| `clouds` | 0 ist klar, 1 bedeckt, ohne Angabe 0.5 |
| `sky` | Fotografierter Himmel für den Tag statt des berechneten, zum Beispiel `base:assets/textures/sky_clouds.ktx2`. Dazu passt `sunHeight` 47, die Richtung stellt sich nach `sunYaw`. Eigene Bilder macht `tools/assets/photo_sky.py` aus einer `.hdr`-Datei |
| `skyLight` | Wie stark der fotografierte Himmel die Map beleuchtet, ohne Angabe 1. Darunter werden die Schatten dunkler, der sichtbare Himmel bleibt gleich |
| `hazeColor`, `haze` | Farbe und Stärke des Dunstes, 0 bis 5, ohne Angabe 1 |
| `wet` | Nasse Stellen und Pfützen am Boden, 0 (Standard) ist trocken, 1 nach starkem Regen |
| `weather` | Was ohne andere Vorgabe des Hosts vom Himmel kommt: `dry` (Standard), `rain` oder `storm` |
| `snow` | Für eine Map im Winter: Dort schneit es, statt zu regnen, bei `storm` als Schneesturm ohne Blitze, und der Wind ist zu hören. Die Zahl sagt, wie viele Flocken auch bei `dry` fallen, von 0.05 (einzelne) bis 1. 0 (Standard) ist eine Map mit Regen |
| `hasWeather` | `false` für einen Ort ohne Himmel. Dort regnet es auch dann nicht, wenn der Host es will |
| `lamps` | Bis zu 64 Lampen für Innenräume: `{ "position": [4, 2.6, 7], "color": "#ffe2b8", "energy": 1, "range": 7 }`. Sie leuchten durch Wände, `range` (1 bis 20) sollte also kurz dahinter enden |
| `fires` | Bis zu 8 Feuer, die immer brennen, etwa im Kamin: `{ "position": [4, 2.5, 7], "radius": 0.3 }`. Sie knistern, tun aber niemandem weh. Ihr Licht kommt aus einem Eintrag in `lamps` an derselben Stelle |
| `sounds` | Bis zu 8 Geräusche, die immer an einer Stelle zu hören sind, etwa eine Maschine: `{ "file": "base:assets/sounds/lift.ogg", "position": [3, 5, 2], "range": 18, "volume": 0.5 }`. `range` ist die Entfernung in Metern, ab der nichts mehr zu hören ist. Die Aufnahme muss ohne Sprung an ihren eigenen Anfang passen |
| `evenShadows` | `true` gibt allen Sonnenschatten gleich weiche Kanten. Sonst werden sie weicher, je weiter weg das ist, was den Schatten wirft, und die Suche danach kostet in einer großen Halle an jeder Stelle Zeit, auch wo nie Sonne hinkommt |
| `indoors` | `true` für eine Map, die fast ganz in einem Gebäude liegt. Dann gibt es auch bei hoher Grafik kein zurückgeworfenes Sonnenlicht, das drinnen nur dunkler macht, und alle sehen gleich viel |
| `redAlert` | `true` für eine Map, deren Lampen rot werden, sobald eine Ladung tickt (Phase `planted` im Taktik-Modus). Dazu läuft die ganze Zeit der Alarm aus einem U-Boot. Das Glas der Lampen färbt sich mit, wenn sein Material mit `lamp_` anfängt |
| `isNight` | `true` für eine Map, die von sich aus bei Nacht spielt |
| `night` | Aussehen bei Nacht, siehe unten |

**Regen und Gewitter:** Der Host wählt mit der Regel `weather`: 0 wie die Map, 1 trocken, 2 Regen, 3 Gewitter, 4 Zufall je Match. Jede Map funktioniert ohne eigene Angaben:

- Wolken, graues Licht, Dunst und nasse Böden stellt das Spiel selbst ein, auch bei Nacht. Eigene Angaben zur Sonne gelten nur, wenn es trocken ist.
- Unter allem, was Kollision hat oder im Modell steht, bleibt es trocken, auch unter Vordächern und Markisen. Pflanzen halten keinen Regen ab.
- Wo Regen hinkommt, wird aus der obersten Fläche an jeder Stelle berechnet. Unter einem Dach mit einem offenen Stockwerk darüber regnet es also nicht hinein.

**Nacht:** Der Host wählt mit der Regel `time_of_day`: 0 wie die Map, 1 Tag, 2 Nacht, 3 Zufall je Match. Jede Map funktioniert ohne eigene Angaben:

- Flächen mit dem Material `lamp` im Modell leuchten und bekommen ein Licht. Liegen sie näher als 5 m zusammen, teilen sie sich eins.
- Wo etwas steht und im Umkreis von 11 m keine Lampe ist, hängt das Spiel selbst eine Laterne an die nächste Wand. Ist keine Wand in der Nähe, steht sie am Boden.
- Hinter einem Teil der aufrechten Flächen mit dem Material `window` brennt Licht. Jedes Fenster muss dafür eine eigene Fläche sein, mindestens 0,5 × 0,5 m.
- Alle Lampen zusammen sind höchstens 64, die aus `lamps` und `night.lamps` zuerst.

Mit `night` innerhalb von `light` passt man das an. Alle Angaben sind freiwillig:

```json
"night": { "moonHeight": 35, "ambient": 0.45, "autoLamps": false, "lamps": [{ "position": [4, 2.6, 7], "range": 9 }] }
```

| Feld | Bedeutung |
|---|---|
| `moonHeight`, `moonYaw` | Stand des Mondes, 20 bis 90 Grad, ohne Angabe 48. Ohne `moonYaw` scheint er aus der Richtung der Sonne |
| `moonColor`, `moonEnergy` | Farbe und Stärke (0 bis 1, ohne Angabe 0.34) |
| `ambient` | Helligkeit im Schatten, 0.3 bis 1, ohne Angabe 0.6. Dunkler geht nicht, damit man Spieler überall sieht |
| `zenithColor`, `horizonColor`, `clouds`, `hazeColor`, `haze` | Wie am Tag, `haze` hier höchstens 2 |
| `stars` | 0 ohne Sterne und Mond, etwa in einem Raum, 1 (Standard) klare Nacht |
| `windows` | Anteil der Fenster mit Licht, 0 bis 1, ohne Angabe 0.3 |
| `autoLamps` | `false` schaltet die Laternen des Spiels ab |
| `lamps` | Lampen, die nur nachts brennen, Felder wie bei `lamps` am Tag |

`tools/assets/maps.py` baut aus den Quadern automatisch ein Modell mit Sockeln, Rahmen und Kanten. So ist die Testhalle entstanden.

Das Kraftwerk hat ein eigenes Skript, `tools/assets/power_plant.py`. Es zeigt, wie man ein Modell von Hand ausbaut, und prüft dabei, ob es zu den Quadern passt. Schilder und Markierungen zeichnet `tools/assets/decals.py`. `tools/assets/map_preview.py` macht Bilder einer Map ohne das Spiel.

Freibad, Karawanserei, Fischerdorf, Wadi, Pegelturm, Borgo, Güterhof, Skigebiet, Flugzeughalle, U-Boot, Switch und Arena entstehen ganz aus einem Skript (`tools/assets/freibad.py`, `karawanserei.py`, `fischerdorf.py`, `wadi.py` mit `wadi_parts.py`, `pegelturm.py`, `borgo.py`, `freight_yard.py`, `skigebiet.py`, `flugzeughalle.py` und `uboot.py` mit ihren Dateien `_parts.py` und `_look.py`, `switch.py`, `arena.py`). Dabei beschreibt `map_plan.py` Kollision und Aussehen in einem Schritt, zum Beispiel `plan.wall(…)` mit Türen oder `plan.stairs(…)`, und berechnet Laufwege und Zeiten zu den Zielen. Mit `--plan bild.png` bekommt man in wenigen Sekunden einen Grundriss. Ränder, über die man hinwegsieht (Zäune, eingestürzte Mauern, Seile), und alles, was dahinter steht, kommen aus `map_edges.py`, Schäden wie Risse, Einschusslöcher und Rost aus `scars.py`. `edges.drop_unseen(plan)` lässt weg, was niemand sehen kann.

Den letzten Schliff gibt allen großen Maps `map_finish.py`: feinere Netze, leicht unebene Linien, abgeplatzte Kanten, Schmutz, Sandwehen und Unkraut an den Wandfüßen, eine Landschaft ohne Kachelmuster und weiches Licht in den Ecken. Die Zahl hinter dem Ordner ist die Qualität dieses Lichts, mit `0` ist ein Versuch schnell fertig. Eine große Map sollte unter 450.000 Dreiecken und 18 MB bleiben. `check_backs.py` sucht Flächen, die man nur von hinten sieht: Das Spiel zeichnet sie nicht, dort wäre ein Loch. `check_slits.py` sucht schmale Spalte zwischen zwei Teilen, durch die der Himmel scheint. Bei offenen Fensterläden meldet es auch die Lücken zwischen den Lamellen, die sind gewollt.

- **Pflanzen:** Bäume, Büsche und Gras baut `plants.py`, die Bilder ihrer Zweige `leaf_sheet.py`. Flächen mit dem Material `leaves` (Zweige, zwei Reihen auf dem Bild, unten der Ansatz) und `fronds` (Halme, die zweite Texturkoordinate ist 0 an der Wurzel und 1 an der Spitze) lassen im Spiel Licht durch und wiegen sich im Wind. Drähte heißen `wire`, damit sie stillstehen.
- **Wasser:** Flächen mit dem Material `water` im Modell bewegen sich im Spiel. Sie haben keine Kollision, schwimmen kann man nicht. Becken deshalb höchstens etwa 1,20 m tief bauen, mit Treppen nach draußen.
- **Rand:** Vier unsichtbare Quader um die ganze Fläche, deutlich höher als alles, worauf man stehen kann. Statt hoher Mauern stehen direkt dahinter Bauzäune, Betonleitwände, Schranken oder Schutt aus `map_outskirts.py`, danach geht die Welt weiter. Was hinter dem Rand steht, braucht keine Kollision.
- **Für Bots:** Stufen bis 0,30 m werden gelaufen, bis 0,95 m gesprungen. Durchgänge mindestens 1,20 m breit, dünne Pfosten besser auf ein Raster von 0,50 m setzen.

### Foto für die Auswahl

Liegt neben dem Modell der Map ein Bild mit demselben Namen und der Endung `.jpg`, also `assets/halle.jpg` zu `assets/halle.glb`, zeigt die Auswahl beim Hosten dieses Foto. 800 × 450 Pixel reichen.

Der Ladebildschirm zeigt dasselbe Foto bildschirmfüllend. Schärfer wird er mit einem zweiten Bild in 1920 × 1080, dessen Name auf `_wide.jpg` endet, also `assets/halle_wide.jpg`. Ohne beide Bilder erscheint das Titelbild des Spiels.

## Zerstörbare Dekoration

Lose Dinge wie Stühle, Kisten oder Flaschen bekommen durch Schüsse, Nahkampf und Explosionen Löcher, Dellen und Risse, fallen um, fliegen weg und gehen kaputt. Zu Beginn jeder Runde ist alles wieder da. In Prop Hunt sind sie die Gegenstände, zwischen denen man sich versteckt.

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
| `size` | Breite, Höhe und Tiefe in Metern, je 0,02 bis 5 (mit `solids` bis 10). Zählt für Treffer. Der Ursprung des Modells liegt unten in der Mitte, vorne ist -Z |
| `health` | So viel Schaden hält es aus (gleiche Skala wie bei Spielern), ohne Angabe 40 |
| `material` | `wood`, `metal`, `glass`, `plastic`, `ceramic`, `cardboard` oder `plant`. Bestimmt Geräusch, Schäden und Bruchstücke. Metall zerbricht nicht, sondern bleibt verbeult liegen, außer es explodiert |
| `color` | Farbe der Splitter, freiwillig |
| `floats` | Es schwimmt: Anteil der Höhe, der dabei unter Wasser liegt, 0 bis 1. Ohne Angabe geht es unter. Was mehr als 1,3-mal so hoch wie breit ist, legt sich im Wasser hin, mit `"floatsUpright": true` nicht |
| `kilos` | Gewicht, 0,05 bis 2000. Leichtes fliegt weit, Schweres bewegt sich kaum. Ohne Angabe schätzt das Spiel es aus Größe und Material |
| `round` | `"x"`, `"y"` oder `"z"`: Um diese Achse ist es rund und kann rollen, zum Beispiel `"y"` für ein stehendes Fass |
| `fastened` | `true` für Dinge, die festgeschraubt sind. Sie fallen nicht um und verschwinden, wenn sie kaputt sind |
| `explosive` | Nur für Dinge, die beim Zerbrechen explodieren, zum Beispiel Gasflaschen |

**Auf der Map** stehen sie in der Liste `decor`:

```json
"decor": [
  { "type": "base:desk", "position": [4, 0, -11.2], "yaw": 180 },
  { "type": "meine_mod:lampe", "position": [4.4, 0.74, -11.3], "yaw": 20 }
]
```

- `position` ist die Mitte der Unterseite. Steht etwas genau auf einem anderen Teil (hier auf dem Tisch, 0,74 m hoch), fällt es herunter, sobald das andere Teil umfällt oder zerbricht. Glas und Keramik zerspringen dabei.
- `sink` (optional) zeichnet ein Teil um so viele Meter tiefer, falls die Unterlage niedriger aussieht als ihre Kollision, etwa eine Kiste mit vertieftem Deckel. `python tools/assets/settle.py <Map>` misst das nach und trägt es ein.
- Dekoration hält **niemanden auf und auch keine Kugeln**. Wäre sie fest, würde Dagegenlaufen in Prop Hunt jeden Versteckten verraten. Deckung gehört in `boxes`.
- Höchstens 1000 Teile je Map. Über das Netz geht nur, was beschädigt, umgeworfen oder kaputt ist.
- Schäden und Bruchstücke entstehen von selbst aus dem Modell. Es braucht dafür nur ein normales Material mit eigenen Texturkoordinaten. Durchscheinende Flächen bleiben, wie sie sind.
- In Modi mit `stillDecor` wie Prop Hunt bewegt sich nichts, und Schäden sind nicht zu sehen. Dort sind Dinge ganz oder kaputt.
- `tools/assets/decor.py` stellt fertige Gruppen wie Schreibtische und Lagerecken an die Wände der eigenen Maps und prüft dabei, ob alles richtig steht. Bei Freibad, Karawanserei, Fischerdorf, Wadi, Borgo und Güterhof nimmt es die geprüften Plätze aus `tools/assets/decor_places`.

### Fahrzeuge und andere feste Dinge

Mit `solids` wird aus der Dekoration etwas Festes, zum Beispiel ein Auto: Es steht das ganze Match da, hält Spieler auf und gibt Deckung. Nur seine Scheiben (`panes`) gehen kaputt. Vorlage: `mods/base/decor/compact.json`, geschrieben von `tools/assets/vehicles.py`.

```json
"solids": [
  { "kind": "sheet", "center": [0, 0.56, 0.5], "size": [1.64, 0.73, 2.9] },
  { "kind": "glass", "center": [0, 1.15, 0.7], "size": [1.34, 0.45, 2.1] },
  { "kind": "block", "center": [0, 0.5, -1.36], "size": [0.72, 0.48, 0.72] }
],
"panes": [
  { "id": "windscreen", "model": "assets/auto_scheibe.glb", "position": [0, 0.9, -0.48], "size": [1.36, 0.44, 0.79], "out": [0, 0.87, -0.49] }
]
```

| `kind` | Für Kugeln |
|---|---|
| `sheet` | Hohl mit Blech außen. Jede Seite kostet so viel Durchschlag wie 3,5 cm Wand |
| `glass` | Hohl mit Scheiben außen, jede Seite wie 1,2 cm Wand. Das gilt auch, wenn die Scheibe schon fehlt |
| `block` | Hier kommt nichts durch, zum Beispiel Motor und Räder |

- Auf der Map steht es wie alles andere in `decor`. `yaw` muss ein **Vielfaches von 90** sein, weil die Kollision aus geraden Quadern besteht.
- Eine Scheibe hat ihren Ursprung unten in der Mitte. `position` zählt ab dem Ursprung des Fahrzeugs, `out` zeigt nach außen, `health` ist ohne Angabe 8.
- Die Oberfläche des Modells entscheidet über Einschusslöcher: Materialien namens `plastic`, `rubber`, `wood` und `lens` verhalten sich so, alles andere ist Blech.
- **Andere Lackfarbe:** Heißt eine Oberfläche des Modells `paint` und steht in der Datei der Art `"paint": "#2e5269"` (die Farbe im Modell), dann kann die Map mit `"paint": "#8c2f22"` eine andere wählen. Schmutz und Rost bleiben, und das Modell wird nur einmal geladen.
- **Kennzeichen:** `plates` sagt, wo Kennzeichen sitzen. Das Spiel schreibt beim Laden auf jedes Fahrzeug ein anderes, erfundenes aus Hannover und den Kreisen darum herum, auf allen Rechnern dasselbe. Beispiel: `"plates": [ { "kind": "long", "position": [0, 0.68, 1.922], "rear": true, "tilt": 3 } ]`. `kind` ist `long` (52 × 11 cm), `small` (25,5 × 13 cm, zweizeilig) oder `bike` (18 × 20 cm), `position` die Mitte der Vorderseite. `rear` heißt hinten, mit Prüfplakette. Freiwillig: `tilt` (Grad nach oben), `roll` (Grad schief) und `burnt` (verkohlt). Höchstens 4 je Fahrzeug.
- Skripte sehen feste Dinge und ihre Scheiben nicht (`game.decor()`, `DecorDamage` usw.) und können sie nicht hinzufügen. So wird in Prop Hunt niemand zur Windschutzscheibe.

**In Skripten:**

| Ereignis | Felder |
|---|---|
| `DecorDamage` | `player` (leer bei Explosionen ohne Verursacher), `id`, `type`, `position`, `damage`, `weapon` (leer bei Gasflaschen und Skripten). `event.damage = 10` ändert, `event.cancel = true` verhindert |
| `DecorBroken` | `player` (oder leer), `id`, `type`, `position`. Kommt auch einmal für Metall, das danach als Wrack liegen bleibt |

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

**Hinter der Grenze**, wo niemand hinkommt, stehen Fahrzeuge in der Liste `scenery` der Map, mit denselben Feldern wie in `decor`. Sie sind nur Bild: ohne Kollision, ihre Scheiben bleiben ganz, und `yaw` darf jeder Winkel sein.

## Materialien

Oberflächen für die Quader von Maps, zum Beispiel `materials/rot.json`:

```json
{ "id": "meine_mod:rot", "color": "#b03020", "roughness": 0.8, "metallic": 0 }
```

| Feld | Bedeutung |
|---|---|
| `color` | Farbe. Zusammen mit `albedo` tönt sie das Bild |
| `albedo`, `normal`, `orm` | Bilder für Farbe, Struktur und Oberfläche. `orm` enthält Schatten in Spalten (Rot), Rauheit (Grün) und Metall (Blau), wie bei glTF |
| `height`, `depth` | Graues Bild der Höhen (Weiß ist oben) und der Abstand zwischen Schwarz und Weiß in Metern, höchstens 0.2. Fugen haben damit bei hoher Grafik echte Tiefe |
| `joints` | 0 bis 1: So dunkel wird die untere Hälfte von `height`, damit man Fugen auch im Stehen sieht. Ohne Angabe 0 |
| `roughness`, `metallic` | 0 bis 1, Standard 0.9 und 0. Zählen nur ohne `orm` |
| `meters` | So viele Meter deckt eine Wiederholung des Bildes ab, Standard 2 |
| `scatter` | `true` mischt das Bild mit sich selbst an anderen Stellen, damit man die Wiederholung nicht sieht. Nur für Oberflächen ohne Muster, also nicht für Ziegel |
| `sheet` | `true` für ein Bild mit Transparenz, das nach den Texturkoordinaten eines Map-Modells oder mit `overlays` auf den Boden gelegt wird |
| `worn`, `wornShare` | Name eines zweiten Materials, das stellenweise durchkommt, etwa Ziegel unter Putz, und sein Anteil (0 bis 1, ohne Angabe 0.3). Ab mittlerer Grafik |
| `stain` | Wie stark die Farben eines Map-Modells den Farbton des Bildes ändern, 0 bis 1, ohne Angabe 1. Die Helligkeit ändern sie immer |
| `grain` | Feine Rauheit direkt vor den Augen, 0 für glatten Lack und blankes Metall, ohne Angabe 1 |
| `surface` | Woraus es ist: `concrete` (Standard, auch Stein und Putz), `wood`, `metal`, `sand`, `grass`, `tiles`, `water`, `glass` oder `plastic`. Bestimmt Einschusslöcher, Splitter und Funken |
| `steps` | Wie Schritte und Landungen klingen, wenn es genauer sein soll als `surface`: `concrete`, `asphalt`, `stone` (Pflaster, Fels), `gravel` (Kies, Schotter), `earth`, `mud`, `leaves`, `sand`, `snow`, `grass`, `wood`, `metal`, `tiles` oder `plastic`. Ohne Angabe gilt `surface`. Wasser erkennt das Spiel selbst, ab 50 cm Tiefe klingt es nach Waten |
| `boards` | Dicke der Bretter in Metern, wenn Quader aus diesem Material hohl sind, wie Holzkisten. Kugeln gehen dann durch zwei Bretter statt durch den ganzen Quader. Standard 0: massiv |
| `density` | Wie schwer Kugeln hindurchkommen, je Meter und verglichen mit einer normalen Wand. Standard 1 |

Für Schritte und Treffer zählt das Material im Modell der Map an genau dieser Stelle, erst ohne Modell das des Quaders. Von den eingebauten Materialien sind `water` Wasser, `window`, `pane`, `lamp` und `glow` Glas.

Fenster gehen von allein kaputt. Das Spiel sucht im Modell der Map (glTF) flache, senkrechte Rechtecke von 18 cm bis 6 m, jede Scheibe mit eigenen Eckpunkten:

- Material `window`: Fenster vor einer geschlossenen Wand. Ist es zerbrochen, sieht man einen gezeichneten dunklen Raum dahinter.
- Ganze Fenster mit Rahmen, Vorhang und Läden dürfen als Bild auf einem Rechteck liegen, für Häuser weit hinter der Grenze. Dafür braucht die Map `"looks": { "window": "base:windows" }`, das Rechteck Texturkoordinaten auf dem Bild (Plätze in `tools/assets/window_sheet.py`) und Eckfarben mit einer Deckkraft unter 0,5. Solche Fenster zerbrechen nicht. Eine Deckkraft von 0,1 bis 0,4 legt fest, welche nachts zuerst leuchten, bei 0 bleiben sie dunkel und zählen für Treffer als Holz, so sind Läden und Türen gemeint. Mit eigenem Bild muss die Ecke oben links weiß bleiben, sie gehört dem einfachen Glas.
- Material `glow`: dasselbe mit Licht im Raum. Material `daylight`: Glasbausteine, hinter denen der Himmel liegt.
- Fenster in Häusern hinter der unsichtbaren Grenze der Map zerbrechen auch, bis 45 m weit und nur, wenn nichts davor steht.
- Material `pane`: durchsichtiges Glas in einer echten Öffnung. Dort darf kein Quader der Kollision stehen. Schüsse gehen hindurch, und wer dagegen rennt oder springt, zerbricht die Scheibe.

Jeder Treffer macht Risse, danach fällt die Scheibe heraus. Große Scheiben halten mehr aus. In der nächsten Runde ist alles wieder heil. Glas im Bereich einer sprengbaren Wand (`breaches`) fällt mit der Wand. Höchstens 6000 Scheiben je Map.

Die Bilder werden von außen aufgelegt, UV-Karten sind nicht nötig. In einer Map heißt das Material dann `"material": "meine_mod:rot"`.

## Figuren

```json
{ "id": "meine_mod:roboter", "nameKey": "character.roboter", "model": "assets/roboter.glb", "arms": "assets/roboter_arme.glb", "teamMaterials": ["team"] }
```

Nur `arms`, `gloves`, `looks` und `teamMaterials` dürfen fehlen. Die Größe der Trefferzonen legt das Spiel fest, nicht das Modell: 1,80 m stehend, 1,30 m geduckt. Die Figur schaut nach -Z und steht auf dem Boden bei Y = 0.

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
| `hold_melee` | Mit allem auf Platz 3: Klinge aufrecht vor der Faust, die andere Hand als Deckung. Fehlt sie, gilt `hold_short` |
| `death_2`, `death_3`, `death_funny` | Nach hinten fallen, nach hinten geschleudert werden, Purzelbaum. Das Spiel wählt nach der Richtung des Schusses. Was fehlt, ersetzt `death`, in dem die Figur nach vorn auf das Gesicht fällt |
| `throw` | Wurf einer Granate mit den Armen, nach 0,42 s verlässt sie die Hand. Nicht nötig |

Brust und Arme folgen `hold_…`, alles andere der Bewegung. Fehlende Animationen werden übersprungen.

- `teamMaterials`: Namen der Materialien, die die Teamfarbe bekommen. Bitte gut sichtbare Flächen wählen.
- `arms`: Modell für die eigene Sicht mit den Objekten `right`, `left_long` und `left_short`, auf Wunsch auch `left_dual` (zweite Waffe) und `left_compact` (vorderer Griff kurzer Waffen). `right_melee` ist die Faust um einen Stiel, der längs der Waffe liegt (Platz 3). Ohne dieses Objekt gilt `right`. Schöner sind Arme mit Gelenken: ein Skelett mit den Knochen `lower_arm_r`, `hand_r`, `hand_thumb_1_r` und so weiter und zwei Oberflächen `right` und `left`. Dann greifen die Finger jede Waffe richtig. `character.py --arms-only` erzeugt sie.
- `looks`: weitere Personen derselben Figur, zum Beispiel `[{ "model": "assets/roboter_2.glb", "arms": "assets/roboter_2_arme.glb" }]`. Welche ein Spieler bekommt, richtet sich nach seiner Nummer und ist bei allen gleich. So besteht ein Team nicht aus Zwillingen. Skelett und Animationen braucht jede Datei selbst.
- `gloves`: andere Arme mit denselben Handschuhen, deren große Bilder (`…_close_albedo.jpg` und so weiter) diese Arme mitbenutzen. Geht auch in `looks`.
- `reserved`: `true`, wenn niemand die Figur wählen kann und nur ein Skript sie mit `set_figure` verteilt.
- `side`: `"attackers"` (Terroristen) oder `"defenders"` (Anti-Terror-Einheit). Weglassen, wenn die Figur zu beiden passt.

**Wer welche Figur trägt,** entscheidet der Server:

| Modus | Figur |
|---|---|
| ohne Teams | die gewählte |
| mit zwei Teams | die gewählte, wenn sie zur Seite passt oder keine `side` hat, sonst die erste Figur der Seite. Rot greift an, solange das Skript nichts anderes sagt: `match.attackers(1)` |
| nach `player:set_figure("meine_mod:zombie")` im Skript | diese, vor allen anderen Regeln, bis `set_figure(nil)`. So macht es Infektion |
| mit `"character": "base:raider"` in der Datei des Modus | alle dieselbe, damit sie nichts verrät. So machen es TTT und Prop Hunt |

Am schnellsten geht es mit `tools/assets/character.py`: Das Skript erzeugt Skelett und Animationen, du tauschst nur die Form aus. Ein fertiges Modell mit eigenem Skelett bringt `figure_fit.py` auf unser Skelett, so sind die neun Personen des Grundspiels entstanden, und die vier Zombies (`figure_zombie.py`, Hände aus `zombie_hands.py`). `figures.py` baut zwei weitere Figuren mit Kleidung (`outfit.py`) über einem menschlichen Körper (`human.py`), die Bewegungen stehen in `motion.py`, der Roboter der Beispiele in `character.py`.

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

`materials` nennt die Materialnamen im Modell. Die Farbe ersetzt das alte Bild, die feinen Strukturen bleiben erhalten. `"pattern"` von 0 bis 1 lässt dabei auch Nähte und Muster des alten Bildes durchscheinen, gut für Stoff (Beispiel `operator_winter`). Mit `albedo` (und auf Wunsch `normal` und `orm`) kannst du eigene Bilder angeben. Sie werden von außen aufgelegt, du brauchst also keine UV-Karte.

Materialien der Waffen: `metal`, `steel`, `polymer`, `wood`, `glass`. Farbige Markierungen `mark` oder `stripe`. Welche ein Modell hat, zeigt Blender oder ein glTF-Betrachter. Unbekannte Namen bleiben ohne Wirkung. Materialien der beiden Figuren `base:operator` und `base:raider`: `team` (Armbinden), `clothes` (Kleidung samt Schuhen), `skin` (Gesicht und nackte Arme), `glove` und `gear` (Handschuhe), je nach Person auch `mask`, `knit`, `scarf`, `cap`, `shell` (Helm und Geräte), `lens`, `web` (Gurte) und `vest` (Weste).

Ausgewählt werden Figuren und Skins im Spiel über **Esc → Aussehen**.

## Bilder und Speicher

Bis auf die großen Bilder der eigenen Waffe (`…_close_…`) packt das Spiel Bilder nicht für die Grafikkarte. PNG und JPG belegen deshalb unkomprimiert Grafikspeicher: 1024 × 1024 etwa 5 MB, 2048 × 2048 etwa 21 MB.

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

`print("Text")` schreibt in das Protokoll des Servers. Dort stehen auch alle Fehler, mit Datei und Zeile. Hostest du im Spiel, ist das die Datei `logs/godot.log` neben dem Ordner für eigene Mods. Der dedizierte Server schreibt direkt in sein Fenster.

### Ereignisse

| Ereignis | Felder |
|---|---|
| `MatchStart` | |
| `MatchEnd` | `winner`: Id des Spielers oder Nummer des Teams, 0 bei Unentschieden |
| `PhaseChanged`, `PhaseEnded` | `phase`, `seconds` (nur bei Changed) |
| `PlayerJoin` | `player`, `returned` (wahr nach einem Verbindungsabbruch, Geld und Punkte sind dann schon wieder da) |
| `PlayerLeave`, `PlayerSpawn` | `player` |
| `TeamChanged` (vor dem nächsten Start, nicht nach `set_team`) | `player` |
| `PlayerDamage` | `victim`, `attacker`, `damage`, `weapon`, `headshot`. `event.damage = 10` ändert, `event.cancel = true` verhindert. `attacker` und `weapon` können leer sein |
| `PlayerDeath` | `victim`, `killer`, `weapon`, `headshot`. `killer` und `weapon` sind leer, wenn niemand schuld war, zum Beispiel nach einem Sturz. Wer sich selbst trifft, ist beides: `victim` und `killer` |
| `WeaponFired`, `WeaponDropped`, `WeaponPickup` | `player`, `weapon` |
| `ProjectileLanded` | `player` (leer, wenn er gegangen ist), `weapon`, `position`, `victim` (leer bei Boden oder Wand), `distance` (Meter vom Start). Kommt bei Geschossen ohne Explosion. `event.cancel = true` lässt das Geschoss verschwinden, statt dass es stecken bleibt, dann kann das Skript etwas Eigenes daraus machen |
| `BuyRequest` | `player`, `id`, `price`. Preis ändern oder mit `event.cancel = true` ablehnen |
| `ItemBought` | `player`, `id`, `price` |
| `WallBroken` | `player` (leer, wenn niemand schuld war), `id`, `kind`, `position`, `open` (falsch bei Rissen, wahr beim Durchgang und jedes Mal, wenn er größer wird) |
| `UsePressed`, `UseReleased` | `player` (Taste zum Benutzen, sonst `E`) |
| `ZoneEntered`, `ZoneLeft` | `player`, `zone` |
| `ActionPressed`, `ActionReleased` | `player`, `action` (vollständige Id wie `meine_mod:haken`, die auch `game.action` zurückgibt) |
| `EntityTouched` | `entity` (leer, wenn das Objekt einem anderen Mod gehört, ebenso bei `EntityAlarmed`), `player` (leer bei Boden oder Wand) |
| `EntityAlarmed` | `entity`, `player` (leer, wenn niemand schuld war), `position` (nächster Punkt auf dem Weg der Kugel oder Mitte der Explosion), `distance`, `hit` (wahr, wenn die Kugel durch das Objekt ging oder es im Umkreis der Explosion liegt). Nur für Objekte mit `senses`. Dauerfeuer zählt höchstens viermal pro Sekunde, Treffer immer |
| `Tick` | `time`. Läuft 64-mal pro Sekunde, meistens reicht `game.every` |

Eigene Ereignisse heißen `"meine_mod:name"`. Andere Mods empfangen sie mit `game.on`. Mitgeschickte Tabellen werden kopiert. Einen Spieler schickst du deshalb als `player.id`, der Empfänger holt ihn mit `game.player(id)`. Mods in C# hören Ereignisse aus Lua nicht, umgekehrt geht es.

### game

| Funktion | Bedeutung |
|---|---|
| `game.on(name, funktion)` | Auf ein Ereignis reagieren |
| `game.emit("meine_mod:name", daten)` | Eigenes Ereignis auslösen |
| `game.time()` | Sekunden seit dem Start des Servers |
| `game.after(sekunden, funktion)`, `game.every(…)`, `game.cancel(id)` | Zeitgeber: einmal, immer wieder, beenden. Die ersten beiden geben die Id zurück |
| `game.players()`, `game.player(id)` | Alle Spieler als Liste, oder einer (leer, wenn er nicht da ist) |
| `game.raycast(von, richtung, weite, ohne_spieler)` | Gibt `position`, `distance`, `hit` (wahr, wenn etwas im Weg war), `player` (falls es ein Spieler war) |
| `game.spawn{…}` | Objekt erzeugen: `position`, `size`, `color`, `shape` (`box` oder `sphere`), `model`, `rotation`, `velocity`, `gravity`, `bounce`, `lifetime`, `senses`, `hovers` (dreht sich und schwebt auf und ab, nur als Bild). Ein Modell behält seine natürliche Größe, `size` zählt für Berührungen. Hat es Materialien mit dem Namen `team` oder `cloth`, bekommen sie die Farbe `color`, auch `team_1` und `team_2`. Ohne `lifetime` verschwindet das Objekt nach 30 s, höchstens sind 3600 möglich. Ohne `gravity` schwebt es, 1 ist normal. Mit `senses = 8` meldet `EntityAlarmed` Schüsse und Explosionen im Umkreis von 8 m, höchstens 50. Objekte halten keine Kugeln auf |
| `game.sound(datei, position, weite)` | Ton an einem Ort |
| `game.line(von, nach, farbe, sekunden)` | Linie, zum Beispiel ein Seil |
| `game.explode{…}` | Explosion: `position`, `radius`, `damage`, `owner` |
| `game.push{…}` | Wind oder Sog in einem Kegel: bewegt Spieler, Granaten, Geschosse, Waffen am Boden und lose Dinge. `position`, `direction`, `range` (Meter), `angle` (Grad von Rand zu Rand), `speed` (Meter je Sekunde direkt davor, unter 0 zieht es heran, weiter Entferntes stärker), `lift` (nach oben), `most` (schneller wird davon niemand), `players = false` (nur Dinge), `owner` (bleibt stehen, sein Team auch, solange Eigenbeschuss aus ist). Wände halten es auf. Objekte aus `game.spawn` bewegt das Skript selbst. Gibt zurück, wie viel erreicht wurde |
| `game.banner(text, sekunden)` | Großer Text für alle, ohne Angabe 4 s |
| `game.clear_field()` | Waffen am Boden und Rauch entfernen |
| `game.weapon(id)` | Gibt `price`, `kill_reward`, `slot`, `class`, `name`, `banned` (gesperrt), `party` (Spaßwaffe) und `harmless` (macht kaum Schaden), oder nichts, wenn es sie nicht gibt |
| `game.weapons()` | Liste mit den Ids aller Waffen, auch der aus anderen Mods |
| `game.places(anzahl, abstand, zone)` | Zufällige erreichbare Stellen am Boden, möglichst mit diesem Abstand. Gut, um Dinge auf jeder Map zu verteilen. Mit dem Namen einer Zone nur Stellen in allen Zonen, die so heißen, dann auch weniger als gewünscht |
| `game.zones(name)` | Alle Zonen mit diesem Namen als Liste, jede mit `position` und `size` |
| `game.water_level(sekunden)` | Höchster Stand des steigenden Wassers ab jetzt bis in so vielen Sekunden, ohne Angabe jetzt. `nil` auf Maps ohne Wasser |
| `game.fair_places(anzahl, abstand, radius)` | Offene Stellen, die für beide Seiten etwa gleich weit sind, die beste zuerst. `abstand` in Metern zwischen zwei Stellen, `radius` ist der Platz darum herum. Kleine Maps haben auch weniger. Auf derselben Map immer dieselben Stellen |
| `game.team_places(radius)` | Für jedes Team eine offene Stelle auf seiner Seite, zuerst Team 1. Hat die Map keine festen Seiten, liegen sie an ihren beiden Enden. `radius` ist der Platz darum herum, ohne Angabe 3. Auf derselben Map immer dieselben Stellen |
| `game.marker(name, {…})` | Markiert eine Stelle für alle: in der Welt, auf der kleinen Karte und mit Entfernung am Bildschirm. `position`, `radius` (Ring am Boden, ohne Angabe keiner), `color`, `label` (Text an der Stelle), `status` (Text oben am Bildschirm). `color` kann auch `team_1` oder `team_2` sein, dann passt sie zu den Farben, die jeder eingestellt hat. Mit `player` statt `position` wandert sie mit diesem Spieler mit. Zwei Texte aus `status` stehen nebeneinander, geordnet nach dem Namen. Derselbe Name ändert die Markierung, `game.marker(name, nil)` entfernt sie. Höchstens 32 |
| `game.drop_weapon(id, position)` | Waffe zum Aufheben hinlegen. Gibt falsch zurück, wenn schon zu viele Objekte da sind |
| `game.action(name, text, taste)` | Neue Taste. Spieler können sie in den Optionen ändern. Gibt die Id für `ActionPressed` zurück |

```lua
local haken = game.action("haken", "action.haken", "F")

game.on("ActionPressed", function(event)
    if event.action == haken then event.player:notice("Taste gedrückt") end
end)
```

Tasten heißen wie in Godot: `"F"`, `"F5"`, `"Shift"`, Ziffern `"Key5"`, Maus `"MouseMiddle"`, `"MouseXbutton1"`. Nach der Installation vom Spiel belegt sind `W` `A` `S` `D` `E` `R` `Q` `G` `J` `H` `B` `M` `V` `F`, Ziffern, Leertaste, `Shift`, `Ctrl`, `Tab`, `Alt`, `Esc`, `F1` bis `F8`, vom Grundspiel als Mod `N`, `X`, `C` und `T`.

Schreib Tasten nie fest in Texte, denn jeder kann sie ändern. In den Dateien unter `loca` setzt das Spiel für `{key:use}` die Taste ein, die der Spieler wirklich hat, und für `{key:meine_mod:haken}` die einer eigenen Aktion (Id der Mod, Doppelpunkt, Name). Die wichtigsten Namen: `use`, `fire`, `aim`, `reload`, `jump`, `crouch`, `drop`, `buy`, `team`, `score`. Alle stehen in `src/Core/KeyBindings.cs`.

**Tiere, die sich bewegen:** Hat das Modell aus `game.spawn` Objekte mit diesen Namen, bewegt das Spiel sie auf jedem Computer selbst. Das Skript gibt nur Position oder Geschwindigkeit an. Das Tier dreht sich in seine Laufrichtung, macht Schritte passend zum Tempo, flattert beim Rennen und in der Luft und pickt oder schaut sich um, wenn es steht. Alle Teile außer einem Bein sind freiwillig. Der Ursprung liegt wie bei allen Objekten in der Mitte, vorne ist -Z.

| Objekt | Bewegung |
|---|---|
| `leg_l`, `leg_r` | Schritte. Der Ursprung sitzt an der Hüfte. Vierbeiner haben zusätzlich `leg_back_l` und `leg_back_r` |
| `body` | Wippt und neigt sich beim Picken. Kopf und Flügel am besten als Kinder davon |
| `head` | Ruckt beim Gehen, pickt und schaut sich um. Ursprung am Halsansatz |
| `neck` | Neigt sich beim Picken halb so weit und nimmt den Kopf mit. Liegt neben `head`, nicht darüber. Ursprung am unteren Ende des Halses |
| `wing_l`, `wing_r` | Schlagen nach außen. Ursprung an der Schulter |

Ein Beispiel sind die Hühner aus `tools/assets/photo_hen.py` mit dem Skript `mods/base/scripts/animals.lua`.

Objekte haben `id`, `position()`, `set_position(p)`, `velocity()`, `set_velocity(v)`, `exists()` und `remove()`. Positionen sind `{ x = 1, y = 2, z = 3 }` oder `{ 1, 2, 3 }`.

### match

`match.phase(name, sekunden)`, `match.current_phase()`, `match.finish(sieger)`, `match.restart()`, `match.teams()`, `match.team_score(team)`, `match.add_team_score(team, punkte)`, `match.goal(zahl)` (Anzeige neben dem Punktestand), `match.attackers(team)` (dieses Team greift an, die Figuren folgen) und `match.setting(name)` mit `kill_limit`, `time_limit`, `respawn_time`, `max_health`, `friendly_fire`, `bot_skill` (was der Host gewählt hat: 0 leicht, 1 mittel, 2 schwer, 3 gemischt, 4 Hardcore, 5 Anfänger) und allen Einstellungen des Modus.

- `match.teams()` ist 0 oder 2. Die Teams haben die Nummern 1 (Blau) und 2 (Rot).
- `match.finish(sieger)` nimmt die Id eines Spielers, bei zwei Teams die Nummer des Teams, 0 heißt unentschieden.
- `match.show_last_kill()` zeigt allen den letzten Abschuss aus der Sicht des Schützen. Ruf es auf, wenn eine Runde entschieden ist, direkt nach dem Beginn der nächsten Phase. Die Wiederholung passt sich an die Länge dieser Phase an, bis zum Ende kann niemand verletzt werden. Bei `match.finish` passiert es von selbst.
- `match.bracket{ players = …, duels = …, open = true }` zeigt allen einen Turnierbaum, `match.bracket(nil)` nimmt ihn weg. `players` ist eine Liste aus `{ id = 3, name = "Ada" }` (Id 0, wenn jemand gegangen ist), höchstens 128. `duels` nennt alle Duelle Runde für Runde: `{ round = 1, first = 1, second = 2, first_wins = 0, second_wins = 1, winner = 0, bye = false, live = true }`. `first` und `second` sind Plätze in `players`, leer solange niemand feststeht, `winner` ist 0, 1 oder 2, `bye` ein Freilos. Die erste Runde braucht 1, 2, 4, 8 … Duelle, jede weitere halb so viele. Mit `open` liegt der Baum über dem Bild, sonst erscheint er mit der Taste für den Punktestand. Das Duell mit `live` steht oben am Bildschirm. Gesendet wird nur, was sich geändert hat. Vorlage: [`duel.lua`](../mods/base/gamemodes/duel.lua).
- `match.phase(name, 0)` hat kein Ende. Gibt es einen Text `phase.<name>`, steht er oben am Bildschirm.

### Spieler

- **Lesen:** `name()`, `team()`, `alive()`, `health()`, `kills()`, `deaths()`, `position()`, `velocity()`, `eye()`, `look()`, `on_ground()`, `crouching()`, `weapon()`
- **Ändern:** `set_team(t)`, `set_health(h)`, `hurt(schaden, angreifer)`, `respawn()`, `add_kills(n)`, `set_position(p)`, `set_velocity(v)`, `give(waffe)`, `face(p)` (Blick zu einem Punkt, wirkt bei Spielern nur in `PlayerSpawn`)
- **Ausrüstung und Geld:** `money()`, `set_money(n)`, `armor()`, `set_armor(n)`, `helmet()`, `set_helmet(b)`, `has_item(id)`, `give_item(id)`, `take_item(id)`, `set_shop(offen)`, `refill()` (Munition auffüllen, bei freier Waffenwahl auch die Granaten vom Start), `reset_inventory()`
- **Rolle:** `set_loadout({ "base:zombie_claws" })` gibt ab dem nächsten Leben genau diese Waffen, ohne Granaten und ohne eigene Wahl, `set_loadout(nil)` hebt es auf. `set_figure(id)` gibt eine andere Figur, `set_figure(nil)` die normale. Beides gilt, bis das Skript es ändert, auch über den Tod hinaus.
- **Können eines Bots:** `set_skill(2)` lässt nur diesen Bot so gut spielen, mit den Zahlen von `bot_skill`. `set_skill(nil)` nimmt wieder, was der Host gewählt hat.
- **Runden:** `set_frozen(b)`, `set_spawn_group(name)`, `set_spawn_near(position)` (startet auf Maps ohne diese Gruppe in der Nähe, `nil` überall), `relocate()` (neuer Startpunkt, Ausrüstung bleibt), `bench()` (setzt aus), `using()` (hält `E`)
- **Bewegung:** `set_movement{ speed = 1.2, gravity = 0.5, jump = 1.5, air_jumps = 1 }`. Gilt bis zum nächsten Leben.
- **Verkleiden:** `disguised()` sagt, ob jemand gerade anders aussieht. `disguise{ model = "assets/props/kiste.glb", size = { 0.9, 0.9, 0.9 } }`. Alle sehen das Modell statt der Figur, Treffer zählen nach der Größe, der Spieler selbst sieht sich von hinten. `disguise(nil)` beendet es, ein neuer Start auch. Der Ursprung des Modells liegt am Boden.
- **Am Körper tragen:** `wear("name", { model = "assets/props/fahne.glb", color = "team_1", bone = "chest", position = { 0, 0, 0 } })`. Alle sehen das Modell an diesem Knochen, bis `wear("name", nil)` oder bis zum Ende des Lebens. Der Ursprung des Modells liegt am Knochen, vorne ist -Z. Nur `model` ist nötig, höchstens 8 Dinge je Spieler. Flächen mit dem Material `cloth` wehen im Wind: Die erste Texturkoordinate ist 0 an der Stange und 1 am losen Ende, weiße Teile des Bildes bleiben weiß.
- **Anzeigen:** `cover("#000000", sekunden)` (Bildschirm verdecken, 0 beendet es), `notice(text)`, `message(text)` (Zeile oben rechts), `hud(name, text)` (leerer Text löscht die Zeile), `menu(titel, { "A", "B" }, funktion(nummer))`, `sound(datei, lautstärke)`
- Texte dürfen höchstens 100 Zeichen haben, ein Menü höchstens 9 Einträge. Hat der Spieler schon ein Menü offen, erscheint das neue nicht.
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

Dazu gehört das Skript. Dieses hier ist schon ein vollständiger Modus: Wer zuerst fünf Kills hat, gewinnt.

```lua
game.on("MatchStart", function()
    match.goal(5)
    match.phase("running", 300)
end)

game.on("PlayerDeath", function(event)
    if event.killer and event.killer:kills() >= 5 then match.finish(event.killer.id) end
end)

game.on("PhaseEnded", function(event)
    if event.phase == "running" then match.finish(0) else match.restart() end
end)
```

`match.finish` zeigt das Ergebnis und beginnt die Phase `result`. Ist sie zu Ende, muss das Skript `match.restart()` aufrufen, sonst geht es nicht weiter. Mit `"respawn": false` startet auch niemand von selbst: Dann ruft das Skript `player:respawn()` auf.

`teams` ist 0 oder 2, `respawn` und `freeWeapons` sind ohne Angabe an. Weitere Angaben:

| Feld | Bedeutung |
|---|---|
| `shop` | Spieler haben Geld und können kaufen, sobald das Skript den Laden öffnet |
| `drops` | Waffen fallen zu Boden und lassen sich aufheben |
| `bannedWeapons` | Waffen, die es nur gibt, wenn der Host sie freigibt |
| `descriptionKey` | Text, der den Modus im Menü in ein bis zwei Sätzen erklärt |
| `needsZones` | Zonen, ohne die der Modus nicht geht: `["site_a", "site_b"]`. Maps ohne sie sind im Menü grau |
| `bestMap` | Id der Map, für die der Modus gemacht ist. Sie steht im Menü vorn |
| `partyWeapons` | `false`, wenn Spaßwaffen nicht passen. Auch der Host kann sie dann nicht freigeben |
| `grenades` | `false`: keine Granaten zu Beginn und keine Regel dafür im Menü. Ohne Angabe gibt es sie, wo Waffen frei wählbar oder käuflich sind. `true`: Das Skript verteilt sie selbst, die Zahl steht in `match.setting("grenades")` |
| `startWeapons` | Waffen zu Beginn, wenn `freeWeapons` aus ist. Stehen für einen Platz zwei Waffen mit verschiedener `side` darin, bekommt jeder die seiner Seite |
| `bots` | `false`, wenn Bots den Modus nicht spielen können. Der Host kann dann keine hinzufügen |
| `teamChoice` | `false`, wenn bei zwei Teams das Skript die Spieler verteilt. Dann fragt das Spiel beim Beitreten nicht nach dem Team, niemand kann wechseln, und der Ausgleich der Teams ist aus |
| `teamNames` | Zwei Textschlüssel für die Namen der Teams: `["infection.survivors", "infection.zombies"]`. Ohne Angabe heißen sie wie immer |
| `botSettings` | Für Modi, in denen alle zusammen gegen Bots spielen: die Einstellungen, deren Summe die Zahl der Bots ist, wie `["waves_at_once", "waves_helpers"]`. Die Zahl des Hosts gilt dann nicht, im Menü wählt er nur, wie gut sie spielen. Gewinnt Team 1, heißt es am Ende „Geschafft!“ |
| `playerWins` | `true`: Trotz zweier Teams gewinnt am Ende ein einzelner Spieler. `match.finish` bekommt seine `id` |
| `character` | Alle tragen diese Figur, egal was sie gewählt haben |
| `secret` | Niemand erfährt während des Matches, wer wen getroffen hat: keine Meldungen, keine Zahlen in der Spielerliste, und auch im Netzwerk wird nichts davon verschickt |
| `killCam` | `"death"`: Wer stirbt, sieht den Tod aus der Sicht des Schützen. `"roundEnd"`: nur der letzte Abschuss für alle, wenn alles entschieden ist. `"off"`: nie. Ohne Angabe gilt `death` in Modi mit `respawn` und sonst `roundEnd`. Mit `secret` gibt es während der Runde nie eine Wiederholung, auch wenn der Host sie einschaltet |
| `corpses` | `false`, wenn das Skript selbst Leichen hinlegt wie in TTT. Sonst bleiben Gefallene eine Weile liegen. Das ist nur Dekoration auf jedem Rechner für sich: Skripte sehen sie nicht, und sie halten niemanden auf. `game.clear_field()` räumt sie weg |
| `stillDecor` | `true`, wenn lose Dinge weder treiben noch umfallen noch Schäden zeigen dürfen, wie in Prop Hunt. Sachen in Becken liegen dann unbewegt an der Oberfläche, und sprengbare Wände bleiben ganz |
| `still` | `true`: Explosionen bringen nichts zum Schwingen, weder Lampen noch Planen. Für Modi mit verkleideten Spielern, denn Bewegung verriete, was echt ist |
| `rules` | Allgemeine Regeln, die in diesem Modus einen anderen Standard haben: `{ "respawn_time": 5 }`. Der Host kann sie weiter ändern |
| `settings` | Zahlen, die der Host ändern kann: `{ "id": "round_time", "nameKey": "…", "default": 105, "min": 15, "max": 3600 }`. Sie erscheinen von selbst im Menü „Alle Regeln“. Die wichtigsten bekommen `"main": true` und stehen dann schon auf der letzten Seite vor dem Start, ohne diese Angabe sind es die ersten vier. Die kurze Erklärung dazu steht in der Sprachdatei unter demselben Schlüssel mit `_help` am Ende. Ohne sie bleibt die Erklärung leer. Namen der allgemeinen Regeln wie `max_health` oder `speed` sind schon vergeben. Eine Einstellung mit der Id `shop` (0 oder 1) lässt den Host wählen: Bei 1 gibt es Geld und Laden, bei 0 freie Waffenwahl. `shop`, `freeWeapons` und `drops` richten sich dann danach. Ohne eigene Einstellungen zeigt das Menü „Kills bis zum Sieg“ und „Zeit in Minuten“ |

Vorlage ist [`deathmatch.lua`](../mods/base/gamemodes/deathmatch.lua), ein Modus mit eigener Waffenreihenfolge ist [`gungame.lua`](../mods/base/gamemodes/gungame.lua), geheime Rollen, Leichen und Läden zeigt [`ttt.lua`](../mods/base/gamemodes/ttt.lua), Verkleidungen [`prop_hunt.lua`](../mods/base/gamemodes/prop_hunt.lua), markierte Stellen und Bots, die sie halten, [`king_of_the_hill.lua`](../mods/base/gamemodes/king_of_the_hill.lua), Rollen, die im Spiel wechseln, eigene Waffen und Figuren dafür [`infection.lua`](../mods/base/gamemodes/infection.lua), Wellen von Bots, die immer stärker werden [`waves.lua`](../mods/base/gamemodes/waves.lua), Dinge zum Tragen und Bots mit verschiedenen Aufgaben [`capture_the_flag.lua`](../mods/base/gamemodes/capture_the_flag.lua), ein ausführliches Beispiel mit Runden und Geld ist [`tactical.lua`](../mods/base/gamemodes/tactical.lua), ein kleiner eigener Modus liegt in [`example_mode`](../mods/examples/example_mode/gamemodes/hot_crate.lua).

### Zeitlich begrenzte Effekte

`player:effect("name", { … })` verändert einen Spieler für eine Weile. Der Server rechnet damit, und der Rechner des Spielers rechnet genauso voraus, deshalb ruckelt nichts. Die Anzeige zeigt Name, Zeichen und Restzeit.

```lua
player:effect("turbo", { seconds = 8, label = "meinmod.turbo", icon = "speed", color = "#ffc61a", speed = 1.5, damage = 1.2 })
```

| Feld | Bedeutung |
|---|---|
| `seconds` | Dauer, 0,1 bis 600, ohne Angabe 10 |
| `label`, `color` | Text und Farbe in der Anzeige. Ohne `label` zeigt sie nichts |
| `icon` | `shield`, `health`, `speed`, `damage`, `inverted`, `bullet`, `spread`, `slow`, `feather`, `big`, `small`, `ice`, `hop`, `drunk`, `voice`, `chicken` oder `target` |
| `speed`, `gravity`, `jump` | Faktoren für Tempo, Schwerkraft und Sprung |
| `grip` | Halt am Boden: 1 wie immer, 0,05 wie auf Eis |
| `inverted` | `true` vertauscht vor und zurück, links und rechts |
| `hopping` | `true` lässt den Spieler ständig hüpfen |
| `spread` | So viele Grad streuen alle Waffen mehr |
| `single_shot` | `true`: nur ein Schuss je Magazin. Die übrige Munition geht nicht verloren |
| `unarmed` | `true`: Der Spieler kann keine Waffe benutzen |
| `form` | Alle sehen ein Modell statt der Figur, der Spieler sieht sich von hinten: `{ model = "assets/props/huhn.glb", size = { 0.4, 0.6, 0.4 }, scale = 1.3 }`. `size` zählt für Treffer, `scale` vergrößert das Modell. Heißen seine Teile wie bei Tieren (siehe oben), läuft und flattert es, und der Ursprung liegt wie bei ihnen in der Mitte. An Wände stößt der Spieler wie immer. Wer schon verkleidet ist, bleibt es |
| `size` | Größe von 0,3 bis 3 für Figur, Trefferfläche und Augenhöhe. An Wände und Türen stößt der Spieler wie immer, er bleibt also nirgends stecken |
| `damage`, `taken` | Faktoren für den Schaden, den er macht und den er bekommt |
| `heal` | Leben je Sekunde bis zum üblichen Höchstwert |
| `view` | `drunk`: Das Bild schwankt um das Fadenkreuz |

- Mehrere Effekte wirken zusammen: Faktoren werden malgenommen, Streuung wird addiert. Höchstens 12 je Spieler.
- Derselbe Name beginnt von vorn, `player:effect("name", nil)` beendet ihn. Mit dem Leben enden alle.
- `player:effect_left("name")` sagt, wie viele Sekunden übrig sind, sonst 0.
- Ein Effekt gehört zu deinem Mod. Gleiche Namen anderer Mods stören nicht.
- `set_movement` gilt daneben weiter und hat keine Zeit.

Vorlagen: [`power_ups.lua`](../mods/base/scripts/power_ups.lua) mit schwebenden Dingen zum Einsammeln und [`funny_hits.lua`](../mods/base/scripts/funny_hits.lua), wo jeder Treffer etwas auslöst. Waffen mit eigener Wirkung stehen in [`mods/fun/scripts`](../mods/fun/scripts): eine Falle zum Werfen, Wind, ein Seil und ein Strahl, der schrumpft.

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
- `hold = true` heißt: dort bleiben und kämpfen, statt Gegnern nachzulaufen, die außer Sicht sind.
- `hurry = true` zusammen mit `hold`: läuft auf jeden Fall dorthin und schießt nur im Laufen. Gut für jemanden, der etwas trägt.
- Ein Ziel, das sich bewegt, darfst du immer wieder neu angeben. Der Bot läuft weiter, während er den neuen Weg sucht.
- `player:detour(position, seconds)` lässt den Bot kurz etwas in der Nähe holen. Danach macht er mit dem weiter, was `go_to` zuletzt gesagt hat. So stört ein Skript den Modus nicht.
- `player:go_to(nil)` lässt den Bot wieder selbst entscheiden.
- `player:buy(id)` kauft für ihn ein und gibt zurück, ob es geklappt hat. Das geht auch bei echten Spielern.

### Maps, Regeln und Spieler

`game.zone(name)` gibt `position` und `size` einer Zone. `match.maps()` nennt alle Maps als Liste mit `id` und `name`, `match.next_map(id)` legt die nächste fest. `match.apply_settings()` übernimmt geänderte Regeln des Hosts und gleicht die Teams aus, am besten zwischen zwei Runden und bevor alle neu starten. `player:kick()` schließt jemanden aus.

### Voreinstellungen

Fertige Regelsätze liegen in `presets/`:

```json
{ "id": "meine_mod:schnell", "nameKey": "preset.schnell", "mode": "base:tactical", "rules": { "win_rounds": 3 }, "bannedWeapons": [] }
```

Ohne `mode` passt eine Voreinstellung zu allen Modi. `rules` nimmt die Einstellungen des Modus und die allgemeinen: `max_health`, `respawn_time`, `spawn_protection`, `friendly_fire`, `balance_teams`, `fall_damage`, `time_of_day`, `permanent_alarm`, `weather`, `speed`, `gravity`, `jump`, `kill_cam` (0 aus, 1 wie der Modus es will, 2 immer), `kill_cam_time`, `mod_speed` und `mod_wait`.

### Geheimnisse

Was ein Mitspieler nicht wissen darf, sollte den Server nie verlassen. `notice`, `message`, `hud`, `menu` und `sound` gehen nur an den einen Spieler, `game.banner`, `game.spawn` und `game.sound` an alle. `player.data` bleibt auf dem Server.

### Grenzen

- Lua 5.2 mit `string`, `table`, `math` und den Grundfunktionen. Kein Zugriff auf Dateien, Netzwerk oder andere Programme, auch kein `require`, `load` und keine Koroutinen. Jede Mod hat ihre eigenen Variablen, alle Skripte derselben Mod teilen sie sich.
- Je Aufruf höchstens 2 Millionen Schritte und 200 ms, je Mod 64 MB Speicher.
- Nach 20 Fehlern wird eine Mod bis zum Ende abgeschaltet. Die Meldung steht im Protokoll des Servers.
- Höchstens 512 Objekte (auch Waffen am Boden zählen) und 16 Tasten gleichzeitig, je Mod 1000 Zeitgeber.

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

- Oben in die Datei gehört `using SubnetZero.ModApi;`.
- Ereignisse und Felder sind dieselben wie in Lua. `happened.Cancel = true` verhindert, `happened.Number` ändert Schaden oder Preis.
- `game.World` bietet Spieler, Objekte und Regeln. Alle Aufrufe kommen aus dem Thread des Servers. Eigene Threads dürfen darauf nicht zugreifen.
- Es gibt **keine** Zeit- und Speichergrenzen. Eine Endlosschleife hält den Server an.
- Nach 20 Fehlern wird eine Mod abgeschaltet, wie bei Lua.
- Außerdem gibt es `After`, `Cancel` und `Emit("meine_mod:name", ("feld", wert))`, wie bei Lua.
- `IClientModContext` meldet jedes Bild mit `Updated` und das Verlassen des Servers mit `Closed`. Dann bitte alles rückgängig machen. Außerdem gibt es den Knoten des laufenden Spiels (`Scene`) und die Verbindung (`Client`) als `object`. Was darunter liegt, kann sich mit jeder Version ändern.

Fertiges Beispiel: [`examples/example_streak`](../examples/example_streak). `dotnet build examples/example_streak` legt die fertige Mod in `examples/example_streak/bin/example_streak`. Diesen Ordner nach `csharp_mods` kopieren.

Auf dem dedizierten Server gibt es kein Menü. Er nennt beim Start die Prüfsumme, erlaubt wird sie mit `trustedMods` in `server.json`, mit `--trust <Prüfsumme>` oder in der Konsole mit `mods trust <Prüfsumme>`.

## Verteilung

- Jede Datei geht möglichst nur einmal vom Host ins Netz, in Blöcken von 1 MB. Den Rest geben die Spieler untereinander weiter. Jeder Block wird geprüft, bevor er benutzt oder weitergegeben wird.
- Einmal geladene Dateien bleiben gespeichert. Ändert sich eine Mod, wird nur das Neue geladen. Nach einem Abbruch geht es an derselben Stelle weiter.
- Der Host stellt unter **Regeln** die Bandbreite und die Wartezeit nach einem Mod-Wechsel ein. Jeder Spieler stellt unter **Optionen → Mods von Servern** ein, ob er weitergibt, wie viel Platz der Speicher belegen darf und wie viel er höchstens lädt.
- Der Host kann im laufenden Spiel unter **Esc → Mods** andere Mods wählen, nach dem Match oder sofort. Alle treten von selbst wieder bei.
