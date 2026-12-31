## Neu / New

**Deutsch**

Kleine Korrektur für 0.21.0. Beide Versionen können zusammen spielen.

- **Raytracing kennt im Match wieder die ganze Map**: In 0.21.0 fehlten den Strahlen die meisten Wände und Böden, das Licht war dadurch schwächer und ging durch Wände. Ohne Raytracing ändert sich nichts
- **Weniger Ruckeln am Anfang**: Mit Raytracing wartet das Bild in den ersten Sekunden eines Matches nicht mehr auf die Grafikkarte

Alles andere Neue steht bei [0.21.0](https://github.com/laygard/SubnetZero/releases/tag/v0.21.0-alpha1).

**English**

A small correction for 0.21.0. Both versions can play together.

- **Ray tracing knows the whole map in a match again**: in 0.21.0 the rays missed most walls and floors, so the light was weaker and went through walls. Without ray tracing nothing changes
- **Less stutter at the start**: with ray tracing the picture no longer waits for the graphics card in the first seconds of a match

Everything else that is new is listed at [0.21.0](https://github.com/laygard/SubnetZero/releases/tag/v0.21.0-alpha1).

Das erste Laden nach dem Update dauert länger, etwa eine Minute. / The first loading after the update takes longer, about a minute.

## Download

| System | Datei / file |
|---|---|
| **Windows**, zum Installieren / to install | `SubnetZero-@VERSION@-windows-setup.exe` |
| **Windows**, ohne Installation / portable | `SubnetZero-@VERSION@-windows.zip` |
| **Linux** (x86_64) | `SubnetZero-@VERSION@-linux.tar.gz` |
| Dedizierter Server / dedicated server | `SubnetZero-Server-@VERSION@-…` für / for `win-x64`, `linux-x64`, `linux-arm64` |

**Deutsch:** Installieren oder entpacken, starten, `1` Spiel suchen oder `2` Spiel erstellen. Alle brauchen dieselbe Version. Das Spiel ist nicht signiert, deshalb warnt Windows beim ersten Start. Was dann zu tun ist, steht in der [Spielanleitung](https://github.com/laygard/SubnetZero/blob/v@VERSION@/docs/SPIELANLEITUNG.md).

**English:** Install or unpack, start, `1` to find a game or `2` to create one. Everybody needs the same version. The game is not signed, so Windows warns at the first start. `README.txt` in the package explains what to do.

Prüfsummen / checksums: `sha256sum --check --ignore-missing SHA256SUMS`
