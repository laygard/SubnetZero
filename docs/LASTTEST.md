# Lasttest mit 64 simulierten Clients

**Ergebnis:** Der dedizierte Server hält mit 64 Clients 64 Ticks pro Sekunde. Ein Tick dauert im Mittel unter 1 ms, erlaubt sind 15,6 ms. Im längsten Lauf (180 s) fielen nur beim gleichzeitigen Beitritt aller 64 Ticks aus (63), danach keiner mehr. In anderen Läufen gab es auch später einzelne Aussetzer, siehe unten.

## Aufbau

| | |
|---|---|
| Datum | 23.12.2026 |
| Rechner | Virtuelle Maschine mit **2 Kernen** (Intel Xeon 2,3 GHz), 8 GB RAM, Linux, .NET 10 |
| Clients | 64 simulierte auf **demselben Rechner**, über Loopback. Jeder läuft, schießt und wechselt Waffen zufällig und schickt 64-mal pro Sekunde Eingaben |
| Spiel | Deathmatch auf `base:arena`, 64 Ticks, Standardregeln |
| Nebenbei | **Der Rechner war nicht frei.** Während aller Messungen liefen andere schwere Aufgaben, die Systemlast lag bei 7 bis 12 auf 2 Kernen |

Die Zeiten enthalten also auch Wartezeiten auf einen freien Kern. Auf einem Rechner nur für den Server sind sie eher kürzer. Über echte Netzwerkkarten wurde nicht gemessen.

## Messwerte

Server als eigenes Programm, Clients in einem zweiten. Die Ticks stammen aus dem Befehl `status`, alle 2 s abgefragt. Er zeigt immer die letzte Sekunde, ein einzelner noch längerer Tick kann also dazwischen liegen. Ausgelassene Ticks zählt der Server lückenlos.

| Aufbau | Dauer | Tick im Mittel | längster Tick | gesendet | ausgelassen beim Beitreten | danach |
|---|---:|---:|---:|---:|---:|---:|
| **64 Clients, Deathmatch** | 180 s | **0,76 ms** | 16,2 ms | 3,5 MiB/s | 63 | **0** |
| 64 Clients, Deathmatch | 60 s | 0,98 ms | 26,8 ms | 3,4 MiB/s | 60 | 0 |
| 64 Clients, Taktik auf `base:power_plant` | 45 s | 1,04 ms | 16,1 ms | 3,1 MiB/s | 34 | 16 |
| 32 Clients und 32 Bots | 45 s | 0,94 ms | 21,9 ms | 1,9 MiB/s | 42 | 0 |
| 128 Clients | 45 s | 3,58 ms | 57,1 ms | 13,5 MiB/s | 150 | 0 |

- Alle Clients blieben bis zum Ende verbunden.
- Der Server brauchte ungefähr 13 % eines Kerns und bis zu 330 MB RAM.
- 64 Spieler brauchen rund 30 Mbit/s. Ein LAN mit 1 Gbit/s reicht weit, WLAN für den Server nicht. Der Verkehr wächst mit dem Quadrat der Spielerzahl.

**Alles in einem Prozess** (`--load 64 60`, so läuft auch der Test in GitHub Actions mit 32 Clients), zwei Läufe:

| Tick im Mittel | längster Tick | Ticks pro Sekunde | ausgelassen beim Beitreten | danach |
|---:|---:|---:|---:|---:|
| 0,85 ms | 80,9 ms | 62,8 | 50 | 25 |
| 0,66 ms | 74,0 ms | 62,6 | 57 | 26 |

Hier teilen sich Server und 64 Clients Speicher und Prozessorzeit, deshalb gibt es einzelne Aussetzer auch im Spiel. Das spricht für den dedizierten Server auf einem eigenen Rechner.

## Woher kommen die Aussetzer beim Beitreten?

Treten 64 Clients gleichzeitig einem frisch gestarteten Server bei, fallen einmal 30 bis 75 Ticks aus, also bis gut 1 s. Verlassen danach alle den Server und treten noch einmal bei, fällt **kein** Tick mehr aus (zwei Läufe mit je drei Wellen). Es liegt also nicht am Beitreten selbst, sondern daran, dass .NET den Code beim ersten Aufruf übersetzt. Vorübersetzen beim Veröffentlichen (`PublishReadyToRun`) sollte das verkürzen, ist aber noch nicht gemessen.

Am Netzcode wurde nichts geändert: Im laufenden Spiel ist ein Tick weit unter der Grenze, ein klarer Gewinn war nicht zu erwarten.

## Selbst messen

```sh
# Server und Clients in einem Prozess: Anzahl, Sekunden
dotnet run -c Release --project tests/SubnetZero.Tests -- --load 64 60

# Getrennt: Server starten, dann nur die Clients. Im Server zeigt "status" die Tickzeit
dotnet run -c Release --project src/DedicatedServer -- --port 48888 --players 64
dotnet run -c Release --project tests/SubnetZero.Tests -- --load 64 60 48888
```
