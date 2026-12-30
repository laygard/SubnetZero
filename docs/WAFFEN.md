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
| Finch 9 | 200 | 26 | 0.60 s | 0.60 s | 27 % | 26 % | 46 % |
| Owlet 9 | 200 | 25 | 0.63 s | 0.79 s | 25 % | 26 % | 40 % |
| Woodpecker 9 | 400 | 23 | 0.62 s | 0.77 s | 22 % | 26 % | 40 % |
| Duet 9 | 500 | 27 | 0.50 s | 0.62 s | 22 % | 29 % | 46 % |
| Hornet 9 | 600 | 24 | 0.28 s | 0.35 s | 21 % | 29 % | 37 % |
| Mule 44 | 700 | 54 | 0.36 s | 0.73 s | 31 % | 20 % | 39 % |
| Ferret 12 | 1000 | 12 × 16 | 3.10 s | – | 66 % | 30 % | 11 % |
| Beaver 12 | 1200 | 9 × 17 | 0.88 s | > 10 s | 70 % | 36 % | 25 % |
| Marten 12 | 1700 | 9 × 15 | 0.30 s | > 10 s | 66 % | 33 % | 29 % |
| Glutton 12 | 2000 | 9 × 13 | 0.64 s | > 10 s | 56 % | 35 % | 24 % |
| Midge 45 | 1000 | 26 | 0.41 s | 0.52 s | 28 % | 24 % | 43 % |
| Wasp 9 | 1200 | 25 | 0.30 s | 0.38 s | 26 % | 23 % | 44 % |
| Moth 9 | 1500 | 24 | 0.34 s | 0.51 s | 24 % | 25 % | 41 % |
| Dragonfly 10 | 1500 | 22 | 0.29 s | 0.40 s | 26 % | 24 % | 43 % |
| Locust 9 | 1900 | 23 | 0.32 s | 0.48 s | 25 % | 25 % | 43 % |
| Stingray 5 | 2200 | 26 | 0.28 s | 0.35 s | 25 % | 24 % | 45 % |
| Owl A1 | 1800 | 29 | 0.29 s | 0.29 s | 23 % | 24 % | 50 % |
| Jackdaw B2 | 2100 | 27 | 0.25 s | 0.33 s | 23 % | 23 % | 50 % |
| Kestrel R5 | 2900 | 31 | 0.27 s | 0.27 s | 24 % | 22 % | – |
| Boar R7 | 2700 | 36 | 0.20 s | 0.20 s | 21 % | 26 % | 51 % |
| Nightjar S4 | 3000 | 30 | 0.29 s | 0.29 s | 24 % | 23 % | 46 % |
| Crane B3 | 2500 | 31 | 0.47 s | 0.47 s | 22 % | 20 % | 50 % |
| Sparrowhawk V8 | 3300 | 32 | 0.30 s | 0.30 s | 22 % | 24 % | 50 % |
| Lynx R8 | 3200 | 35 | 0.22 s | 0.22 s | 24 % | 25 % | 53 % |
| Heron 30 | 1700 | 84 | 1.03 s | 1.03 s | 34 % | 17 % | 36 % |
| Ocelot 38 | 2000 | 64 | 0.63 s | 0.63 s | 32 % | 18 % | 38 % |
| Goshawk A2 | 3500 | 68 | 0.29 s | 0.29 s | 25 % | 29 % | 51 % |
| Buzzard D8 | 4000 | 72 | 0.32 s | 0.32 s | 28 % | 22 % | 51 % |
| Horizon 50 | 4700 | 115 | sofort | sofort | 36 % | 17 % | 42 % |
| Hamster L5 | 3100 | 29 | 0.24 s | 0.24 s | 24 % | 22 % | 55 % |
| Walrus M6 | 3900 | 35 | 0.18 s | 0.27 s | 22 % | 24 % | 54 % |
| Buffalo X9 | 3600 | 29 | 0.73 s | 0.73 s | 26 % | 30 % | 41 % |
| Messer | 0 | 45 | – | – | 77 % | 35 % | 14 % |
| Machete | 100 | 65 | – | – | 86 % | 39 % | 14 % |
| Brechstange | 200 | 52 | – | – | 72 % | 35 % | 15 % |
| Axt | 300 | 95 | – | – | 84 % | 31 % | 15 % |
| Buttermesser | 50 | 20 | – | – | nicht gemessen | | |
| Wurfmesser | 400 | 70 | 0.80 s | 0.80 s | – | – | – |
| Elektroschocker | 200 | 180 | – | – | 96 % | 22 % | 19 % |
| Armbrust | 1500 | 96 | 3.00 s | 3.00 s | – | – | – |
| Granatwerfer | 3500 | 110 | sofort | sofort | – | – | – |
| Flammenwerfer | 2800 | 3 × 6 | – | – | 75 % | 28 % | 17 % |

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
