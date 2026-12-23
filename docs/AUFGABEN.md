# Aufgaben aus dem ersten Spieltest

Stand der Liste des Besitzers. **Ursache** ist im Code geprüft.

## Fehler

| Punkt | Ursache oder Stand | Paket |
|---|---|---|
| Nur Arme und Waffe werfen Schatten | Gebaut: Der ganze eigene Körper wirft den Schatten, dazu Beine beim Blick nach unten. Im Spiel anzusehen | Körper |
| LOD wirkt seltsam | Gebaut: Schatten reichen über die Map und gehen weich ineinander über, schwere Modelle haben Detailstufen. Im Spiel anzusehen | Körper |
| Mündungsfeuer oder Schussanimation fehlt | Je Waffe zu prüfen | Waffen |
| Einige Waffen ohne Rückstoß, Rückstoß endet abrupt | Werte sind da, die Ansicht springt zu schnell zurück | Waffen |
| Keine Reaktion auf eigene Treffer, keine Richtung | Es gibt nur einen Ton | HUD |
| Keine Nachlade-Animation | Die Waffe senkt sich nur ab | Waffen |
| Keine Hülsen und Magazine | Fehlt | Waffen |
| Keine Nahkampf-Animation | Fehlt | Waffen |
| Waffen klingen gleich oder gar nicht | Gebaut: Gemessen klangen 87 Paare fast gleich, jetzt keines mehr. Nahe Schüsse wurden zudem übersteuert. Nach Gehör zu prüfen | Körper |
| Keine Schritte | Gebaut: eigene und fremde, je nach Boden. Nach Gehör zu prüfen | Körper |
| Leichen verschwinden sofort | Gebaut: 20 s, einstellbar | Körper |

## Wünsche

| Punkt | Stand | Paket |
|---|---|---|
| Eigener Schaden je Waffe | Ist da, siehe `docs/WAFFEN.md` | fertig |
| Klänge austauschbar | Geht über Mods, siehe `docs/MODS.md` | fertig |
| Jeder gegen jeden und Teams, Friendly Fire | Ist da, aber schwer zu finden | Regeln |
| Feuermodus umschalten | Fehlt | Waffen |
| Zielen über Kimme und Korn | Nur Zielfernrohre | Waffen |
| Ausrüstung wie bei Taktik-Shootern, Waffen aufheben | Aufheben ist da, Anzeige fehlt | HUD |
| Eigene Waffen je Seite | Fehlt | Regeln |
| Zuschauen nach dem Tod | Erst in Modi mit Runden | HUD |
| Blut, einstellbar | Gebaut: keins, wenig, normal. Eintrag im Menü fehlt noch | Körper |
| Sterbe-Schrei und lustiges Fallen | Gebaut, Häufigkeit einstellbar. Eintrag im Menü fehlt noch | Körper |
| Splitter und Staub je Material | Gebaut | Körper |
| Schießstand | Fehlt | Regeln |
| Mehrere Lager mit vielen Startpunkten | Fehlt | Regeln |
| Bots mit allen Waffen | Zu prüfen | Regeln |
| Kaufmenü mit Maus und Vorschau, bessere Auswahl, Map-Bild von oben | Fehlt. Ziffern bleiben | HUD |
| Map mit neuen Regeln neu starten | Fehlt | Regeln |
| Modi verständlich erklären | Fehlt | Regeln |
| Duck-Jump | Fehlt | Regeln |
| Modernes HUD | Fehlt | HUD |
| Zufällige Fallen | Später | später |
