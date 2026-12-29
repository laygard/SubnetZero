# Waffen im Vergleich

Erzeugt mit `dotnet run -c Release --project tests/SubnetZero.Tests -- --balance 60 tabelle.md`. Die Werte helfen, Ausreißer zu finden. Echte Runden ersetzen sie nicht.

- **Bis zum Kill:** gerechnet, lauter Treffer auf die Brust ohne Weste. „sofort“ heißt, ein Treffer reicht.
- **Treffer, Kopf, Anteil:** gemessen. Je Waffe kämpfen acht mittelstarke Bots 60 Spielminuten in der Arena. Die eine Hälfte hat die Waffe, die andere den Allrounder Kestrel R5. 50 % heißt gleich stark.
- Bots zielen ab 14 m über Kimme und Korn und gleichen den Rückstoß nur zum Teil aus.
- Bots halten Abstand. Schrotflinten, Nahkampf und Flammenwerfer schneiden deshalb schlechter ab als bei Menschen, die sich anschleichen.
- Armbrust, Granatwerfer und Wurfmesser benutzen Bots nicht.
- Unterschiede von ein bis zwei Prozentpunkten sind Zufall.
- Ziel: In jeder Klasse bringt mehr Geld auch mehr, und niemand gewinnt nur wegen der Waffe.

| Waffe | Preis | Schaden | Bis zum Kill auf 10 m | auf 30 m | Treffer der Bots | davon Kopf | Anteil der Kills gegen den Allrounder |
|---|---:|---:|---:|---:|---:|---:|---:|
| Finch 9 | 200 | 26 | 0.60 s | 0.60 s | 26 % | 25 % | 44 % |
| Owlet 9 | 300 | 25 | 0.63 s | 0.79 s | 25 % | 27 % | 40 % |
| Woodpecker 9 | 400 | 23 | 0.62 s | 0.77 s | 22 % | 25 % | 41 % |
| Duet 9 | 500 | 27 | 0.50 s | 0.62 s | 21 % | 27 % | 44 % |
| Hornet 9 | 600 | 23 | 0.28 s | 0.42 s | 21 % | 30 % | 37 % |
| Mule 44 | 700 | 54 | 0.36 s | 0.73 s | 32 % | 20 % | 39 % |
| Ferret 12 | 1000 | 12 × 16 | 3.10 s | – | 67 % | 31 % | 12 % |
| Beaver 12 | 1200 | 9 × 17 | 0.88 s | > 10 s | 70 % | 37 % | 26 % |
| Marten 12 | 1700 | 9 × 14 | 0.60 s | > 10 s | 67 % | 33 % | 27 % |
| Glutton 12 | 2000 | 9 × 12 | 0.64 s | > 10 s | 55 % | 34 % | 22 % |
| Midge 45 | 1000 | 26 | 0.41 s | 0.52 s | 27 % | 24 % | 41 % |
| Wasp 9 | 1200 | 23 | 0.30 s | 0.45 s | 26 % | 24 % | 43 % |
| Moth 9 | 1500 | 23 | 0.34 s | 0.51 s | 24 % | 26 % | 42 % |
| Dragonfly 10 | 1500 | 21 | 0.29 s | 0.40 s | 26 % | 24 % | 40 % |
| Locust 9 | 1900 | 22 | 0.40 s | 0.48 s | 24 % | 27 % | 42 % |
| Stingray 5 | 2200 | 25 | 0.28 s | 0.35 s | 24 % | 25 % | 44 % |
| Owl A1 | 1800 | 29 | 0.29 s | 0.29 s | 23 % | 25 % | 50 % |
| Jackdaw B2 | 2100 | 27 | 0.25 s | 0.33 s | 21 % | 25 % | 49 % |
| Kestrel R5 | 2700 | 31 | 0.27 s | 0.27 s | 24 % | 23 % | – |
| Boar R7 | 2900 | 36 | 0.20 s | 0.20 s | 21 % | 25 % | 52 % |
| Nightjar S4 | 3000 | 30 | 0.29 s | 0.29 s | 23 % | 23 % | 47 % |
| Crane B3 | 2500 | 31 | 0.47 s | 0.47 s | 22 % | 19 % | 52 % |
| Sparrowhawk V8 | 3300 | 32 | 0.30 s | 0.30 s | 21 % | 24 % | 50 % |
| Heron 30 | 1700 | 76 | 1.03 s | 1.03 s | 32 % | 18 % | 33 % |
| Ocelot 38 | 2000 | 64 | 0.63 s | 0.63 s | 32 % | 18 % | 40 % |
| Goshawk A2 | 3500 | 68 | 0.29 s | 0.29 s | 24 % | 26 % | 49 % |
| Buzzard D8 | 4000 | 72 | 0.32 s | 0.32 s | 28 % | 20 % | 54 % |
| Horizon 50 | 4700 | 115 | sofort | sofort | 34 % | 18 % | 42 % |
| Hamster L5 | 3100 | 29 | 0.24 s | 0.24 s | 23 % | 22 % | 54 % |
| Walrus M6 | 3900 | 35 | 0.18 s | 0.27 s | 23 % | 23 % | 53 % |
| Buffalo X9 | 4700 | 29 | 0.53 s | 0.53 s | 26 % | 26 % | 43 % |
| Messer | 0 | 45 | – | – | 72 % | 38 % | 14 % |
| Machete | 100 | 65 | – | – | 82 % | 36 % | 16 % |
| Brechstange | 200 | 52 | – | – | 72 % | 34 % | 16 % |
| Axt | 300 | 95 | – | – | 84 % | 28 % | 15 % |
| Butter Knife | 50 | 20 | – | – | nicht gemessen | | |
| Throwing Knives | 400 | 70 | 0.80 s | 0.80 s | – | – | – |
| Elektroschocker | 200 | 180 | – | – | 94 % | 18 % | 21 % |
| Armbrust | 1500 | 96 | 3.00 s | 3.00 s | – | – | – |
| Granatwerfer | 3500 | 110 | sofort | sofort | – | – | – |
| Flammenwerfer | 2800 | 3 × 6 | – | – | 73 % | 27 % | 18 % |

## Tempo mit einer Klinge in der Hand

`speedFactor` der Nahkampfwaffen. Zum Vergleich: Gewehre liegen bei 0,89 bis 0,95, Pistolen bei etwa 1.

| Waffe | Tempo |
|---|---:|
| Butter Knife | 1,14 |
| Messer, Throwing Knives | 1,12 |
| Machete | 1,10 |
| Brechstange | 1,08 |
| Axt | 1,05 |

Throwing Knives nehmen den Platz des Messers ein, drei Stück für 400. Ein Treffer am Kopf tötet, am Körper macht er 70 Schaden. Was in der Wand steckt, bleibt 40 Sekunden dort und kann von jedem im Vorbeigehen herausgezogen werden, der ein gewöhnliches Messer oder noch Platz hat. Ist das letzte geworfen, ist das Messer zurück.
