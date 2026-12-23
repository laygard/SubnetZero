# Testanleitung Phase 8

Am besten mit mindestens drei Rechnern. Woher du das Spiel bekommst, steht in der [Anleitung zu Phase 1](TEST-PHASE-1.md). Alle brauchen dieselbe Version.

## Verteilung

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Host schaltet unter „Mods“ einige Beispiele ein und startet | In der Serverliste steht bei den anderen „lädt … Mods, … MB“ |
| 2 | Alle treten gleichzeitig bei | Fortschritt mit Mod, Prozent und Restzeit |
| 3 | Während des Ladens `Esc`, abbrechen, neu beitreten | Geht dort weiter, wo es aufgehört hat |
| 4 | Verlassen und nochmal beitreten | Nichts wird geladen |
| 5 | Einen großen Ordner als Mod anlegen (zum Beispiel mehrere WAV-Dateien) und alle gleichzeitig beitreten lassen | Der Host sendet ungefähr einmal die Größe der Mod, nicht einmal je Spieler |

## Mods im laufenden Spiel wechseln

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Host: `Esc` → Mods, etwas ändern, „Nach diesem Match verwenden“ | Alle lesen eine Meldung |
| 2 | Match zu Ende spielen | Alle treten von selbst wieder bei, das Spiel wartet auf Nachzügler |
| 3 | Dasselbe mit „Sofort verwenden“ | Geht ohne Warten auf das Ende |

## Mod in C#

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | `example_streak` (Artefakt aus GitHub Actions) beim Host nach `csharp_mods` kopieren | Erscheint unter „Mods“ mit dem Zusatz „C#“ |
| 2 | Einschalten | Warnung mit Prüfsumme. „Nein“ ist der erste Eintrag |
| 3 | Erlauben, Spiel starten, drei Kills ohne Tod | Meldung bei allen, auch bei Mitspielern ohne die Mod |

## Rückmeldung

Wie lange dauert das Laden bei euch, mit Kabel und mit WLAN? Steigt der Ping, wenn jemand während eines Matches lädt?
