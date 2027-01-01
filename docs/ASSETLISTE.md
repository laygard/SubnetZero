# Fehlende Assets

Alles, was noch fehlt oder besser werden darf. Modelle, Figuren und Oberflächen sind seit Phase 3 vorhanden (erzeugt mit `tools/assets`), wirken aber noch einfach. Töne fehlen ganz. Wer etwas beisteuern möchte: bitte vorher kurz ein Issue öffnen, damit nichts doppelt entsteht.

**Bedingungen:** eigene Arbeit oder eine Lizenz, die das Weitergeben der Rohdateien erlaubt (am liebsten CC0). Keine echten Hersteller, Modellnamen oder Logos. Stil: realistisch, PBR.

**Format:** glTF (`.glb`), Einheit Meter, Y nach oben, vorne ist -Z. Texturen als PNG, meist 2048 × 2048. Töne als OGG oder WAV, mono.

## Waffen

Ursprung am Griff, Lauf entlang -Z. Bis 30.000 Dreiecke in der Ich-Ansicht, dazu eine Stufe mit etwa 3.000 für andere Spieler. Ankerpunkte: `muzzle` (Mündung), `support_hand` (zweite Hand).

| Waffe | Art | Länge | Töne |
|---|---|---|---|
| Kestrel R5 | Sturmgewehr der Verteidiger, Schienen am Handschutz, Schiebeschaft | ca. 0,85 m | Schuss, Nachladen |
| Nightjar S4 | dieselbe Bauart mit langem Handschutz und Schalldämpfer, nur Verteidiger | ca. 0,95 m | Schuss, Nachladen |
| Boar R7 | Sturmgewehr der Angreifer, mit Holz | ca. 0,87 m | Schuss, Nachladen |
| Lynx R8 | dasselbe mit Zielfernrohr an der Seite, schwarzer Kunststoff | ca. 0,92 m | Schuss, Nachladen |
| Wasp 9 | kompakte Maschinenpistole | ca. 0,5 m | Schuss, Nachladen |
| Beaver 12 | Pump-Action-Schrotflinte | ca. 1,0 m | Schuss, Durchladen, Patrone einlegen |
| Horizon 50 | schweres Repetiergewehr mit Zielfernrohr | ca. 1,2 m | Schuss, Repetieren, Nachladen |
| Finch 9 | eckige Startpistole der Angreifer | ca. 0,2 m | Schuss, Nachladen |
| Owlet 9 | Startpistole der Verteidiger mit Hahn und Schalldämpfer | ca. 0,35 m | Schuss, Nachladen |
| Mule 44 | schwerer Revolver | ca. 0,3 m | Schuss, Nachladen |
| Messer | Kampfmesser | ca. 0,3 m | Schwung, Treffer |
| Woodpecker 9 | Pistole mit Feuerstoß | ca. 0,25 m | Schuss, Nachladen |
| Duet 9 | zwei schlanke Pistolen, eine je Hand | je ca. 0,2 m | Schuss, Nachladen |
| Ferret 12 | abgesägte Schrotflinte mit zwei Läufen | ca. 0,4 m | Schuss, zwei Patronen einlegen |
| Midge 45 | kleine Maschinenpistole aus Blech, Magazin im Griff, nur Angreifer | ca. 0,35 m | Schuss, Nachladen |
| Moth 9 | Maschinenpistole aus Kunststoff mit Schalldämpfer und Klappschaft, nur Verteidiger | ca. 0,65 m | Schuss, Nachladen |
| Dragonfly 10 | sehr kurze, schnelle Maschinenpistole | ca. 0,3 m | Schuss, Nachladen |
| Owl A1 | günstiges Sturmgewehr der Angreifer, Handschutz aus Holz, Klappschaft aus Rohr | ca. 0,92 m | Schuss, Nachladen |
| Jackdaw B2 | günstiges Sturmgewehr der Verteidiger, Magazin hinter dem Griff, langer Tragebügel | ca. 0,8 m | Schuss, Nachladen |
| Crane B3 | Gewehr mit Feuerstoß | ca. 0,95 m | Schuss, Nachladen |
| Heron 30 | leichtes Repetiergewehr mit Holz | ca. 1,0 m | Schuss, Repetieren, Nachladen |
| Goshawk A2 | halbautomatisches Präzisionsgewehr der Angreifer, schwarz | ca. 1,05 m | Schuss, Nachladen |
| Buzzard D8 | halbautomatisches Präzisionsgewehr der Verteidiger, sandfarben | ca. 1,05 m | Schuss, Nachladen |
| Hamster L5 | leichtes Maschinengewehr mit Trommel | ca. 1,0 m | Schuss, Nachladen |
| Walrus M6 | mittleres Maschinengewehr mit Gurt | ca. 1,1 m | Schuss, Gurt einlegen |
| Brandflasche | braune Flasche mit brennendem Lappen, nur Angreifer | ca. 0,25 m | Wurf |
| Machete | breite Klinge, Holzgriff | ca. 0,55 m | Schwung, Treffer |

## Figuren

Eine Figur je Team (Blau und Rot), 1,80 m groß, bis 25.000 Dreiecke, dazu eine Stufe mit etwa 5.000. Skelett und Animationen stehen in [MODS.md](MODS.md#figuren). Es fehlt noch eine Animation zum Nachladen.

## Umgebung

Vorhanden: Beton, Boden, Asphalt, Ziegel, Putz, Holz, Trapezblech, lackiertes Metall (dunkel und hell zum Einfärben), heller Kalkputz zum Einfärben, Sand, Gehwegplatten aus Beton, unregelmäßige Natursteinplatten mit Sand, kleines Granitpflaster, Bruchsteinmauer, Fliesen, Rasen, Dachziegel, Wasser.

Das Kraftwerk (Taktik-Map) hat seine endgültige Grafik: Hallen, Maschinen, Rohre, Schilder, Markierungen Absperrungen und das Werk dahinter, erzeugt mit `tools/assets/power_plant.py`. Die Arena ist der Hof einer abgerissenen Fabrik (`tools/assets/arena.py`). Auch Freibad, Karawanserei und Fischerdorf sind fertig gestaltet, mit eigenen Grundrissen nach dem Vorbild echter Orte. Wadi ist eine weiß gekalkte Wüstenstadt an einem trockenen Flussbett (`tools/assets/wadi.py`, Häuserteile in `wadi_parts.py`). Der Pegelturm ist der Entnahmeturm eines Stausees mit sechs Ebenen um einen runden Schacht (`tools/assets/pegelturm.py`). Borgo ist eine italienische Stadt am Hang (`borgo.py`), Güterhof ein Umschlagplatz zwischen Gleisen (`freight_yard.py`), das Skigebiet ein Berghotel mit Seilbahn und warmem Außenbad im Schnee (`skigebiet.py`). Diese Maps und die Arena haben zusätzlich Alterungsspuren und vorberechnetes weiches Licht in den Ecken (`tools/assets/map_finish.py`). Nur die Testhalle ist noch einfach. Lose Dinge für Schwimmbad, Markt und Hafen (Sonnenliegen, Tonkrüge, Fischernetze, Körbe und mehr) baut `tools/assets/props_outdoor.py`. Das U-Boot (`tools/assets/uboot.py`) spielt ganz innen: drei Decks und Turm eines erfundenen großen Raketen-U-Boots mit Schwimmbad, Kriechgängen und einem Raketenraum über drei Decks.

## Weitere Töne

Schritte auf Beton (mindestens 4 Varianten), Einschlag in Beton, Holz und Metall, Treffer.

## Herkunft fremder Oberflächen

Alle von [Poly Haven](https://polyhaven.com/license), CC0. Umgerechnet mit `tools/assets/broken_surfaces.py`.

| Oberfläche im Spiel | Vorlage | Urheber |
|---|---|---|
| `broken_concrete` (Bruchflächen im Beton) | [concrete_debris](https://polyhaven.com/a/concrete_debris) | Amal Kumar |
| `broken_grain` (Körnung für Ziegel, Mörtel, Splitter) | [granular_concrete](https://polyhaven.com/a/granular_concrete) | Dario Barresi, Michael Jenkins |
| `brick_rubble` (Schutt unter Ziegelwänden) | [brick_gravel](https://polyhaven.com/a/brick_gravel) und `concrete_debris` | Dimitrios Savva, Amal Kumar |
| `mud_brick`, `mud_rubble` (Lehmziegel und ihr Schutt im Wadi und in der Karawanserei) | [red_brick](https://polyhaven.com/a/red_brick) und `brick_rubble`, in Lehmfarbe | siehe `ASSETS.md` |

**Feine Details der Waffen:** Gravuren, Fugen, Nummern auf Schienen, Fischhaut und Kratzer zeichnet `tools/assets/weapon_details.py` mit `etch.py` als flache Bilder, `weapons.py` legt sie beim Backen über das Modell. Alle Namen, Nummern und Zeichen sind erfunden, echte Waffen waren nur Vorbild für die Form. Die Schrift ist [Inter](https://rsms.me/inter/) (SIL Open Font License, Paket `fonts-inter`), sie steckt nur als Bild in den Texturen. Nach einem Neubau folgen `rounder.py 0.25`, `chambers.py` und `magazine_rounds.py`.

**Rund und nichts schwebt:** `tools/assets/rounder.py` rundet Fässer, Reifen, Krüge, Waffen und Fahrzeuge nach, deren Umriss Ecken zeigt (Gegenstände 0,6 mm, Waffen 0,25 mm, Fahrzeuge ohne ihre Scheiben 1,2 mm erlaubte Abweichung). `tools/assets/chambers.py` öffnet danach die Trommel des Granatwerfers, legt Patronen in das Magazin der `shotgun_auto` und setzt das helle Korn der `shotgun_pump`. `tools/assets/settle.py` senkt alles ab, was auf den Maps über seiner Unterlage schwebt. Wer ein Modell neu baut, lässt beide danach noch einmal laufen. In den Maps rundet `rounder.py --map` Weinfässer, Tanks, Rohre, Kissen und Ähnliches bis 3 mm Abweichung (Wadi gröber, wegen der Grenze von 450.000 Dreiecken) und speichert die Normalen kleiner; der Bau der taktischen Maps macht das selbst, `settle.py` bleibt danach nötig. `tools/assets/cells.py` teilt das fertige Modell der Flugzeughalle in Felder, damit das Spiel nur zeichnet, was im Blick ist, und trennt ab, was nie Sonne bekommt und deshalb keinen Sonnenschatten braucht (Teile mit `_shade` am Ende des Namens). Der Bau dieser Map ruft es selbst auf.

**Kulisse:** Das Auto unter der Plane (`assets/details/covered_car.glb`) ist [covered_car](https://polyhaven.com/a/covered_car) von Poly Haven, CC0, umgerechnet mit `tools/assets/photo_objects.py`. Der Bauzaun (`assets/details/site_fence.glb`) mit Drahtgitter, Betonfüßen, Schellen und Planen kommt aus `tools/assets/site_fence.py`: Maße echter Zäune, die Falten der Planen sind als Stoff berechnet. `scenery.py` setzt ihn beim Bau einer Map. Alle anderen Fahrzeuge, auch der alte Haubenlaster `lorry`, kommen aus `tools/assets/vehicles.py`.
