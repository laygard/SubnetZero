# Aufgaben aus dem ersten Spieltest

Stand der Liste des Besitzers. **Ursache** ist im Code geprüft.

## Fehler

| Punkt | Ursache oder Stand | Paket |
|---|---|---|
| Nur Arme und Waffe werfen Schatten | Der eigene Körper wird nicht gezeichnet | Körper |
| LOD wirkt seltsam | Modelle haben keine LOD-Stufen. Verdacht: Schatten enden sichtbar nach 40 bis 70 m | Körper |
| Mündungsfeuer oder Schussanimation fehlt | Erledigt. Fehlte bei Schalldämpfern und Werfern und beim Blick durch das Zielfernrohr | Waffen |
| Einige Waffen ohne Rückstoß, Rückstoß endet abrupt | Erledigt: schneller Stoß, kurzer Halt, weiche Rückkehr | Waffen |
| Keine Reaktion auf eigene Treffer, keine Richtung | Es gibt nur einen Ton | HUD |
| Keine Nachlade-Animation | Erledigt | Waffen |
| Keine Hülsen und Magazine | Erledigt | Waffen |
| Keine Nahkampf-Animation | Erledigt | Waffen |
| Waffen klingen gleich oder gar nicht | Jede Waffe hat eigene Dateien. Lautstärke und Unterschiede zu prüfen | Körper |
| Keine Schritte | Andere haben welche, die eigenen fehlen | Körper |
| Leichen verschwinden sofort | Nur kurze feste Zeit | Körper |

## Wünsche

| Punkt | Stand | Paket |
|---|---|---|
| Eigener Schaden je Waffe | Ist da, siehe `docs/WAFFEN.md` | fertig |
| Klänge austauschbar | Geht über Mods, siehe `docs/MODS.md` | fertig |
| Jeder gegen jeden und Teams, Friendly Fire | Ist da, aber schwer zu finden | Regeln |
| Feuermodus umschalten | Erledigt, Taste `V` | Waffen |
| Zielen über Kimme und Korn | Erledigt | Waffen |
| Ausrüstung wie bei Taktik-Shootern, Waffen aufheben | Aufheben ist da, Anzeige fehlt | HUD |
| Eigene Waffen je Seite | Fertig, abschaltbar | Regeln |
| Zuschauen nach dem Tod | Erst in Modi mit Runden | HUD |
| Blut, einstellbar | Fehlt | Körper |
| Sterbe-Schrei und lustiges Fallen | Fehlt. Eigener Schrei, keine Aufnahme aus Filmen | Körper |
| Splitter und Staub je Material | Nur Staub | Körper |
| Schießstand | Fertig: eigene Map und eigener Modus mit Anzeige von Schaden und Entfernung | Regeln |
| Mehrere Lager mit vielen Startpunkten | Fertig, 6 bis 9 Lager je Map | Regeln |
| Bots mit allen Waffen | Fertig, auch Armbrust und Granatwerfer | Regeln |
| Kaufmenü mit Maus und Vorschau, bessere Auswahl, Map-Bild von oben | Fehlt. Ziffern bleiben | HUD |
| Map mit neuen Regeln neu starten | Server kann es, Menü im Paket HUD | Regeln |
| Modi verständlich erklären | Texte fertig, Anzeige im Paket HUD | Regeln |
| Duck-Jump | Fertig, in der Luft ducken | Regeln |
| Modernes HUD | Fehlt | HUD |
| Zufällige Fallen | Später | später |
