# Testanleitung Phase 1

Was automatische Tests nicht beurteilen können: echtes Netzwerk, Spielgefühl und der Mac. Dauer: etwa 15 Minuten mit zwei Rechnern im selben Netz.

## Spiel besorgen

1. Auf GitHub den Reiter **Actions** öffnen und den neuesten grünen Lauf wählen (Anmeldung nötig).
2. Unten bei **Artifacts** das passende System herunterladen und entpacken.
3. Starten:
   - **Windows:** `SubnetZero.exe`. SmartScreen warnt, weil das Programm nicht signiert ist: „Weitere Informationen“, dann „Trotzdem ausführen“.
   - **Linux:** `linux.tar.gz` entpacken, `SubnetZero.x86_64` starten.
   - **macOS:** `SubnetZero.zip` entpacken. Beim ersten Start blockiert macOS die App. Unter Systemeinstellungen, Datenschutz & Sicherheit lässt sie sich freigeben. Den Zugriff auf das lokale Netzwerk erlauben.

Alle brauchen denselben Stand.

## Prüfen

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Rechner A: `2` Spiel erstellen, `1` Starten. Firewall für **private** Netzwerke erlauben | Testhalle erscheint, links steht die IP |
| 2 | Rechner B: `1` Spiel suchen | A erscheint nach höchstens 2 Sekunden |
| 3 | B: `2` drücken | B ist im Spiel |
| 4 | Beide laufen, springen (Leertaste), ducken (Strg), gehen (Umschalt) | Bewegungen des anderen sind flüssig |
| 5 | Aufeinander schießen (linke Maustaste) | 3 Treffer am Körper oder 1 am Kopf, danach neuer Start |
| 6 | `Tab` halten | Punktestand mit Ping |
| 7 | A: `Esc`, dann `3` | B sieht „Der Host hat den Server beendet“ |
| 8 | Noch einmal mit Passwort hosten | B wird nach dem Passwort gefragt |
| 9 | Einmal per Kabel, einmal per WLAN | Unterschied notieren |

## Rückmeldung

Wichtig sind vor allem: Fühlt sich Laufen und Schießen direkt an? Ruckelt etwas? Wurde der Server gefunden? Dazu bitte System, Kabel oder WLAN und den angezeigten Ping nennen.
