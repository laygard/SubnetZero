# Aufgaben aus dem ersten Spieltest

Stand der Liste des Besitzers. **Ursache** ist im Code geprüft.

## Fehler

| Punkt | Ursache oder Stand | Paket |
|---|---|---|
| Nur Arme und Waffe werfen Schatten | Gebaut: Der ganze eigene Körper wirft den Schatten, im Bild geprüft. Eigene Beine beim Blick nach unten gibt es als Option, sie sehen noch nicht gut aus | Körper |
| LOD wirkt seltsam | Gebaut: Schatten reichen über die Map und gehen weich ineinander über, schwere Modelle haben Detailstufen. Im Spiel anzusehen | Körper |
| Mündungsfeuer oder Schussanimation fehlt | Erledigt. Fehlte bei Schalldämpfern und Werfern und beim Blick durch das Zielfernrohr | Waffen |
| Einige Waffen ohne Rückstoß, Rückstoß endet abrupt | Erledigt: schneller Stoß, kurzer Halt, weiche Rückkehr | Waffen |
| Keine Reaktion auf eigene Treffer, keine Richtung | Fertig: roter Bogen mit Richtung, kurzer roter Rand, Warnung bei wenig Leben | HUD |
| Keine Nachlade-Animation | Erledigt | Waffen |
| Keine Hülsen und Magazine | Erledigt | Waffen |
| Keine Nahkampf-Animation | Erledigt | Waffen |
| Waffen klingen gleich oder gar nicht | Gebaut: Schüsse und Nachladen aus Aufnahmen echter Waffen (CC0), nahe Schüsse nicht mehr übersteuert. Nach Gehör zu prüfen | Körper |
| Keine Schritte | Gebaut: eigene und fremde, je nach Boden. Nach Gehör zu prüfen | Körper |
| Leichen verschwinden sofort | Gebaut: 20 s, einstellbar | Körper |

## Wünsche

| Punkt | Stand | Paket |
|---|---|---|
| Eigener Schaden je Waffe | Ist da, siehe `docs/WAFFEN.md` | fertig |
| Klänge austauschbar | Geht über Mods, siehe `docs/MODS.md` | fertig |
| Jeder gegen jeden und Teams, Friendly Fire | Fertig, steht oben unter „Regeln“ | Regeln |
| Feuermodus umschalten | Erledigt, Taste `V` | Waffen |
| Zielen über Kimme und Korn | Erledigt | Waffen |
| Ausrüstung wie bei Taktik-Shootern, Waffen aufheben | Fertig: Leiste mit Umrissen der Waffen | HUD |
| Eigene Waffen je Seite | Fertig, abschaltbar | Regeln |
| Zuschauen nach dem Tod | Fertig, in jedem Modus | HUD |
| Blut, einstellbar | Gebaut: keins, wenig, normal, unter Optionen | Körper |
| Sterbe-Schrei und lustiges Fallen | Gebaut, Häufigkeit einstellbar, unter Optionen | Körper |
| Splitter und Staub je Material | Gebaut | Körper |
| Schießstand | Fertig: eigene Map und eigener Modus mit Anzeige von Schaden und Entfernung | Regeln |
| Mehrere Lager mit vielen Startpunkten | Fertig, 6 bis 9 Lager je Map | Regeln |
| Bots mit allen Waffen | Fertig, auch Armbrust und Granatwerfer | Regeln |
| Kaufmenü mit Maus und Vorschau, bessere Auswahl, Map-Bild von oben | Fertig, die Ziffern sind geblieben | HUD |
| Map mit neuen Regeln neu starten | Fertig, im Menü des Hosts | Regeln |
| Modi verständlich erklären | Fertig, neben der Auswahl und in der Serverliste | Regeln |
| Duck-Jump | Fertig, in der Luft ducken | Regeln |
| Modernes HUD | Fertig, auf echten Bildern noch zu prüfen | HUD |
| Titelbildschirm im Stil alter Shooter | Gebaut: eigenes Motiv, Menü unten links | HUD |
| Kaufmenü übersichtlicher | Gebaut: alle Waffen auf einer Seite, nach Klassen | HUD |
| Ausrüstungen zusammenstellen und sofort kaufen | Gebaut: fünf Plätze, `F3` bis `F7` | HUD |
| Im laufenden Spiel verwalten | Gebaut: `F8` für den Host | HUD |
| Natürliche Arm- und Schulterhaltung | Gebaut, für beide Figuren | Körper |
| Alle Tasten frei belegen, einzeln oder ganz zurücksetzen | Gebaut: Optionen → Tasten, runder Pfeil an jeder geänderten Einstellung | HUD |
| Spielereien mit der Waffe | Gebaut: Taste `F` | Waffen |
| Waffennamen nicht übersetzen | Fertig: ein englischer Name für alle Sprachen | Waffen |
| Viel mehr Details an den Waffen | Gebaut: Gravuren, Griffe mit Fingermulden, Sichtfenster im Magazin, feinere Kanten, doppelte Auflösung in der eigenen Hand | Waffen |
| Alle Waffen untereinander ausgewogen | Gemessen mit 60 Spielminuten je Waffe, 13 Waffen angepasst, siehe `docs/WAFFEN.md`. Mit Menschen zu prüfen | Waffen |
| Map im Switch, wie auf dem Titel der Broschüre | Gebaut: „Switch“ mit zwei Zielbereichen, für alle Modi | Maps |
| Zufällige Fallen | Fertig: Regel „Zufällige Fallen und Geschenke“, 0 bis 40 je Map, in jedem Modus. Mine, Sprungteller, Mausefalle, Blitz, Sirene, Geschenk | Regeln |
| Low Gravity und zufällige Gravitation | Fertig: Voreinstellungen „Low Gravity“, „Zufalls-Gravitation“ und „Chaos“, dazu die Regeln einzeln | Regeln |
| Map beschädigen, mehr Realismus | Gebaut: Putz, Holz, Metall, Fliesen, Kunststoff und Sand brechen verschieden auf, Trümmer bleiben liegen, Explosionen hinterlassen Brandflecken | Maps |
| Wasser reagiert | Gebaut: Ringe und Spritzer bei Schritten, Schüssen, Granaten und Trümmern, dazu Lichtmuster am Grund | Maps |
| Menüs modern und einfach, jede Einstellung mit Erklärung | Gebaut: Reiter, Regler, Schalter und Karten, unten steht die Erklärung. Das Kaufmenü bleibt wie es ist | Menüs |
| Map-Grenzen ohne dicke Mauern | Gebaut: Zäune, Absperrungen und Trümmer, dahinter geht es sichtbar weiter | Maps |
| Grafik und Details näher an großen Produktionen | Erster Schritt gebaut: Licht, Oberflächen, Pfützen, Kanten. Pflanzen und Figuren sind nachgezogen | Grafik |
| Bäume und Büsche realistischer | Gebaut | Grafik |
| Hühner im Fischerdorf | Gebaut: laufen, picken, gackern, flüchten | Maps |
| Neue Map im Stil der Klassiker | Gebaut: Wadi, Borgo und Güterhof | Maps |
| Stärke der Bots wirkte verdreht | Behoben: gilt jetzt sofort, auch für Bots im laufenden Spiel | Bots |
| Bots Hardcore | Gebaut | Bots |
| Bots „Alte-Leute-Modus“, schwächer als leicht | Gebaut | Bots |
| Granaten in allen Modi außer Prop Hunt und Gun Game | Gebaut: Seite im Waffenmenü und Regel | Regeln |
| Granate sofort werfen mit `G` | Gebaut, Fallenlassen liegt jetzt auf `J` | Waffen |
| Nur Kopftreffer | Gebaut: Regel und Voreinstellung | Regeln |
| Taktisches Nachladen | Gebaut: Regel, normal aus | Regeln |
| Nachladen etwas kürzer und einstellbar | Gebaut: Regel „Nachladezeit“, normal 90 % | Regeln |
| Explosionsradius der Granaten einstellbar | Gebaut: Regel „Explosionsradius“, normal 150 %, bis 500 % | Regeln |
| Nacht für jede Map | Gebaut: Regel „Tageszeit“ und Voreinstellung | Regeln |
| Regen und Gewitter für jede Map | Gebaut: Regel „Wetter“ und Voreinstellung | Regeln |
| King of the Hill, fest und wandernd | Gebaut | Regeln |
| Granatwerfer flacher und mit mehreren Granaten | Gebaut | Waffen |
| Blut bis extrem | Gebaut | Grafik |
| Gegenstände bekommen Schäden, fallen um, fliegen weg und zerbrechen in echte Teile | Gebaut, in Prop Hunt bleibt alles fest | Grafik |
| Hülsen bleiben liegen | Gebaut, Dauer einstellbar | Grafik |
| Capture the Flag | Gebaut | Regeln |
| Infektion: Getroffene werden Zombies, der letzte Überlebende gewinnt | Gebaut, mit eigenen Figuren, Klauen und Klängen | Regeln |
| Gemeinsam gegen Bots: eine Stellung halten, jede Welle wird härter | Gebaut | Regeln |
| 1 gegen 1 mit Turnierbaum, die anderen schauen zu | Gebaut | Regeln |
| Power-ups und Flüche | Gebaut: Regel „Power-ups und Flüche“ und Voreinstellung | Regeln |
| Verrückte Treffer: wenig Schaden, lustige Effekte | Gebaut: Regel und Voreinstellung | Regeln |
| Kill-Cam und Schild | Gebaut | Regeln |
| Schusswinkel in der Kill-Cam farbig | Gebaut | – |
| Nachladeanimationen, Haltung, taktisches Nachladen | Gebaut | Waffen |
| Fahrzeuge als Deckung, Verbindungsbildschirm, Granate mit einer Taste, Bots „Alte-Leute-Modus“ | Gebaut | – |
| Zerstörbare Wände | Gebaut: Regel „Zerstörbare Wände“ | Regeln |
| Autobalance der Teams | Gebaut: Regel „Teams ausgleichen“ | Regeln |
| Glas splittert in Fenstern und Autos | Gebaut | – |
| Begehbare Gebäude: Kraftwerk 3, Fischerdorf 2, Karawanserei 2, Wadi 1 | Gebaut, Grundrisse von Domi freigegeben | Maps |
| Grafik mit Fotos auf allen Maps, eingerichtete Räume, Klänge aus Aufnahmen | Gebaut | Grafik |
| Steigendes Wasser und Ertrinken, Map Pegelturm | Gebaut: Regeln „Steigendes Wasser“, „Tempo des Wassers“ und „Luft unter Wasser“ | Regeln, Maps |
| Schritte und Landungen je nach Boden | Gebaut, von Domi angehört | – |
