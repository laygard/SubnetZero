## Neu / New

**Deutsch**

- **Waffen mit viel mehr Details**: Schrauben, Riffelung, Beschriftung und Kratzer sind aus der Nähe scharf
- **Raytracing kennt im Match die ganze Map**: In 0.21.0 fehlten den Strahlen die meisten Wände und Böden, das Licht war dadurch schwächer und ging durch Wände. Mit Raytracing wartet das Bild am Anfang eines Matches auch nicht mehr auf die Grafikkarte
- **Wasser spiegelt mit Raytracing** wirklich, was darum herum steht
- **Echte Zielfernrohre**: Beim Zielen ist nur das Bild in der Linse vergrößert, Waffe und Umgebung bleiben zu sehen. Das kostet beim Zielen Bildrate. Schneller ist unter „Optionen“ und „Grafik“ die Einstellung „Zielfernrohr: ganzer Bildschirm“
- **Der Rotpunkt liegt auf dem Ziel** statt auf dem Glas
- **Waffen liegen näher an den Augen**, und der linke Arm ist gerade
- **Lackiertes Metall ist glatt** und sieht nicht mehr aus wie Leder
- **Behoben**: In Räumen wächst kein Gras mehr, und unter Dachkanten gibt es keine geraden Streifen aus Moos. Beim Wechsel der Map hält Raytracing an, bis die neue Map fertig geladen ist, damit die Grafikkarte nicht hängen bleibt

**Wer noch 0.21.0 spielt, lässt Raytracing dort besser aus.** Es sieht nicht richtig aus, und beim Wechsel der Map kann das Spiel damit abstürzen.

**English**

- **Weapons with far more details**: screws, grooves, letters and scratches are sharp from close up
- **Ray tracing knows the whole map in a match**: in 0.21.0 the rays missed most walls and floors, so the light was weaker and went through walls. With ray tracing the picture also no longer waits for the graphics card at the start of a match
- **Water mirrors with ray tracing** what really stands around it
- **Real scopes**: only the picture in the lens is magnified while aiming, the weapon and everything around it stay visible. This costs frame rate while aiming. "Scope: whole screen" under "Options" and "Graphics" is faster
- **The red dot lies on the target** instead of on the glass
- **Weapons are held closer to the eyes**, and the left arm is straight
- **Painted metal is smooth** and no longer looks like leather
- **Fixed**: no more grass grows in rooms, and there are no straight strips of moss below the edges of roofs. Ray tracing stops while the next map is loaded, so that the graphics card does not get stuck

**If you still play 0.21.0, better leave ray tracing off there.** It does not look right, and the game can crash with it when the map changes.

Das erste Laden nach dem Update dauert länger, etwa ein bis anderthalb Minuten. Danach geht es wieder schnell. / The first loading after the update takes longer, about one to one and a half minutes. After that it is fast again.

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
