# Waffen im Vergleich

Erzeugt mit `dotnet run -c Release --project tests/SubnetZero.Tests -- --balance 20 tabelle.md`. Die Werte helfen, Ausreißer zu finden. Echte Runden ersetzen sie nicht. Mit einer Waffe dahinter, etwa `base:rifle_heavy_scoped`, wird nur sie gemessen.

- **Bis zum Kill:** gerechnet, lauter Treffer auf die Brust ohne Weste. „sofort“ heißt, ein Treffer reicht.
- **Treffer, Kopf, Anteil:** gemessen. Je Waffe kämpfen acht mittelstarke Bots 20 Spielminuten in der Arena. Die eine Hälfte hat die Waffe, die andere den Allrounder Kestrel R5. 50 % heißt gleich stark.
- Bots zielen ab 14 m über Kimme und Korn und gleichen den Rückstoß nur zum Teil aus.
- Bots halten Abstand. Schrotflinten, Nahkampf und Flammenwerfer schneiden deshalb schlechter ab als bei Menschen, die sich anschleichen.
- Armbrust, Granatwerfer und Wurfmesser benutzen Bots nicht.
- **Schaden** ist der Wert aus der Nähe. Wie er mit der Entfernung fällt, steht je Waffe in `damageFalloff`.
- Unterschiede von ein bis zwei Prozentpunkten sind Zufall.
- Ziel: In jeder Klasse bringt mehr Geld auch mehr, und niemand gewinnt nur wegen der Waffe.

| Waffe | Preis | Schaden | Bis zum Kill auf 10 m | auf 30 m | Treffer der Bots | davon Kopf | Anteil der Kills gegen den Allrounder |
|---|---:|---:|---:|---:|---:|---:|---:|
| Finch 9 | 200 | 26 | 0.45 s | 0.75 s | 20 % | 2 % | 39 % |
| Owlet 9 | 200 | 25 | 0.47 s | 0.79 s | 20 % | 1 % | 38 % |
| Woodpecker 9 | 400 | 23 | 0.62 s | 0.92 s | 17 % | 10 % | 39 % |
| Duet 9 | 500 | 27 | 0.38 s | 0.62 s | 18 % | 7 % | 46 % |
| Hornet 9 | 600 | 24 | 0.28 s | 0.42 s | 18 % | 14 % | 42 % |
| Mule 44 | 700 | 54 | 0.36 s | 0.73 s | 20 % | 2 % | 34 % |
| Ferret 12 | 1000 | 12 × 22 | 2.80 s | – | 71 % | 26 % | 18 % |
| Beaver 12 | 1200 | 9 × 24 | sofort | > 10 s | 67 % | 26 % | 40 % |
| Marten 12 | 1700 | 9 × 19 | 0.30 s | > 10 s | 63 % | 20 % | 41 % |
| Glutton 12 | 2000 | 9 × 16 | 0.43 s | > 10 s | 64 % | 22 % | 44 % |
| Midge 45 | 1000 | 26 | 0.31 s | 0.62 s | 19 % | 4 % | 39 % |
| Wasp 9 | 1200 | 25 | 0.23 s | 0.45 s | 18 % | 6 % | 43 % |
| Moth 9 | 1500 | 24 | 0.34 s | 0.51 s | 19 % | 7 % | 43 % |
| Dragonfly 10 | 1500 | 22 | 0.23 s | 0.46 s | 17 % | 6 % | 38 % |
| Locust 9 | 1900 | 23 | 0.32 s | 0.56 s | 18 % | 8 % | 43 % |
| Stingray 5 | 2200 | 26 | 0.21 s | 0.35 s | 19 % | 5 % | 47 % |
| Owl A1 | 1800 | 29 | 0.29 s | 0.29 s | 18 % | 6 % | 48 % |
| Jackdaw B2 | 2100 | 27 | 0.25 s | 0.25 s | 18 % | 8 % | 49 % |
| Kestrel R5 | 2900 | 31 | 0.27 s | 0.27 s | 18 % | 5 % | – |
| Boar R7 | 2700 | 36 | 0.20 s | 0.20 s | 17 % | 6 % | 54 % |
| Nightjar S4 | 3000 | 30 | 0.29 s | 0.29 s | 18 % | 4 % | 44 % |
| Crane B3 | 2500 | 31 | 0.47 s | 0.47 s | 16 % | 4 % | 50 % |
| Sparrowhawk V8 | 3300 | 32 | 0.30 s | 0.30 s | 17 % | 5 % | 49 % |
| Lynx R8 | 3200 | 35 | 0.22 s | 0.22 s | 18 % | 5 % | 53 % |
| Heron 30 | 1700 | 84 | 1.03 s | 1.03 s | 21 % | 3 % | 36 % |
| Ocelot 38 | 2000 | 64 | 0.63 s | 0.63 s | 21 % | 2 % | 37 % |
| Goshawk A2 | 3500 | 68 | 0.29 s | 0.29 s | 18 % | 2 % | 50 % |
| Buzzard D8 | 4000 | 72 | 0.32 s | 0.32 s | 18 % | 1 % | 51 % |
| Horizon 50 | 4700 | 115 | sofort | sofort | 22 % | 3 % | 39 % |
| Hamster L5 | 3100 | 29 | 0.24 s | 0.24 s | 18 % | 4 % | 53 % |
| Walrus M6 | 3900 | 35 | 0.18 s | 0.18 s | 17 % | 5 % | 55 % |
| Buffalo X9 | 3600 | 29 | 0.73 s | 0.73 s | 20 % | 12 % | 48 % |
| Messer | 0 | 52 | – | – | 79 % | 20 % | 32 % |
| Machete | 100 | 75 | – | – | 82 % | 20 % | 33 % |
| Brechstange | 200 | 70 | – | – | 81 % | 19 % | 32 % |
| Axt | 300 | 130 | – | – | 93 % | 8 % | 42 % |
| Einsatzschild | 1100 | 45 | – | – | 82 % | 22 % | 19 % |
| Buttermesser | 50 | 35 | – | – | 79 % | 30 % | 33 % |
| Wurfmesser | 400 | 70 | 0.80 s | 0.80 s | – | – | – |
| Elektroschocker | 200 | 180 | – | – | 93 % | 5 % | 37 % |
| Armbrust | 1500 | 96 | 3.00 s | 3.00 s | – | – | – |
| Granatwerfer | 3500 | 110 | sofort | sofort | – | – | – |
| Flammenwerfer | 2800 | 3 × 6 | – | – | 79 % | 21 % | 37 % |

## Tempo mit einer Klinge in der Hand

`speedFactor` der Nahkampfwaffen. Zum Vergleich: Gewehre liegen bei 0,89 bis 0,95, Pistolen bei etwa 1.

| Waffe | Tempo |
|---|---:|
| Buttermesser | 1,14 |
| Messer, Wurfmesser | 1,12 |
| Machete | 1,10 |
| Brechstange | 1,08 |
| Axt | 1,05 |

Wurfmesser nehmen den Platz des Messers ein, drei Stück für 400. Ein Treffer am Kopf tötet, am Körper macht er 70 Schaden. Was in der Wand steckt, bleibt 40 Sekunden dort und kann von jedem im Vorbeigehen herausgezogen werden, der ein gewöhnliches Messer oder noch Platz hat. Ist das letzte geworfen, ist das Messer zurück.
