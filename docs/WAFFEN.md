# Waffen im Vergleich

Erzeugt mit `dotnet run -c Release --project tests/SubnetZero.Tests -- --balance 4 tabelle.md`. Die Werte helfen, Ausreißer zu finden. Echte Runden ersetzen sie nicht.

- **Bis zum Kill:** gerechnet, lauter Treffer auf die Brust ohne Weste. „sofort“ heißt, ein Treffer reicht.
- **Treffer, Kopf, Anteil:** gemessen. Je Waffe kämpfen acht mittelstarke Bots vier Spielminuten in der Arena. Die eine Hälfte hat die Waffe, die andere den Allrounder Kestrel R5. 50 % heißt gleich stark.
- Bots zielen ab 14 m über Kimme und Korn und gleichen den Rückstoß nur zum Teil aus.
- Bots halten Abstand. Schrotflinten, Nahkampf und Flammenwerfer schneiden deshalb schlechter ab als bei Menschen, die sich anschleichen.
- Armbrust und Granatwerfer benutzen Bots nicht.
- Vier Minuten sind wenig. Unterschiede von einigen Prozentpunkten sind Zufall.

| Waffe | Preis | Schaden | Bis zum Kill auf 10 m | auf 30 m | Treffer der Bots | davon Kopf | Anteil der Kills gegen den Allrounder |
|---|---:|---:|---:|---:|---:|---:|---:|
| Finch 9 | 200 | 26 | 0.60 s | 0.60 s | 29 % | 19 % | 49 % |
| Owlet 9 | 300 | 25 | 0.63 s | 0.79 s | 26 % | 25 % | 43 % |
| Woodpecker 9 | 400 | 23 | 0.62 s | 0.77 s | 22 % | 23 % | 40 % |
| Duet 9 | 500 | 27 | 0.50 s | 0.62 s | 21 % | 29 % | 50 % |
| Hornet 9 | 700 | 22 | 0.35 s | 0.42 s | 21 % | 27 % | 35 % |
| Mule 44 | 800 | 54 | 0.40 s | 0.80 s | 32 % | 19 % | 40 % |
| Ferret 12 | 1000 | 12 × 16 | 3.10 s | – | 71 % | 33 % | 14 % |
| Beaver 12 | 1200 | 9 × 17 | 0.88 s | > 10 s | 69 % | 39 % | 26 % |
| Marten 12 | 1700 | 9 × 14 | 0.60 s | > 10 s | 67 % | 28 % | 25 % |
| Glutton 12 | 2000 | 9 × 11 | 0.86 s | > 10 s | 55 % | 30 % | 20 % |
| Midge 45 | 1000 | 26 | 0.41 s | 0.52 s | 27 % | 27 % | 43 % |
| Wasp 9 | 1200 | 23 | 0.30 s | 0.45 s | 24 % | 26 % | 41 % |
| Moth 9 | 1500 | 23 | 0.34 s | 0.51 s | 23 % | 26 % | 41 % |
| Dragonfly 10 | 1700 | 20 | 0.29 s | 0.40 s | 27 % | 23 % | 36 % |
| Locust 9 | 2000 | 22 | 0.40 s | 0.48 s | 24 % | 26 % | 41 % |
| Stingray 5 | 2300 | 24 | 0.28 s | 0.35 s | 24 % | 24 % | 42 % |
| Owl A1 | 1800 | 29 | 0.29 s | 0.29 s | 22 % | 22 % | 46 % |
| Jackdaw B2 | 2000 | 27 | 0.25 s | 0.33 s | 22 % | 24 % | 45 % |
| Kestrel R5 | 2700 | 31 | 0.27 s | 0.27 s | 23 % | 21 % | – |
| Boar R7 | 2900 | 36 | 0.20 s | 0.20 s | 19 % | 20 % | 53 % |
| Nightjar S4 | 3000 | 30 | 0.29 s | 0.29 s | 24 % | 18 % | 48 % |
| Crane B3 | 2300 | 31 | 0.44 s | 0.44 s | 21 % | 19 % | 52 % |
| Sparrowhawk V8 | 3300 | 32 | 0.30 s | 0.30 s | 22 % | 24 % | 49 % |
| Heron 30 | 1700 | 76 | 1.15 s | 1.15 s | 33 % | 17 % | 28 % |
| Ocelot 38 | 2000 | 64 | 0.63 s | 0.63 s | 31 % | 19 % | 38 % |
| Goshawk A2 | 3500 | 68 | 0.29 s | 0.29 s | 25 % | 31 % | 55 % |
| Buzzard D8 | 4000 | 72 | 0.32 s | 0.32 s | 28 % | 15 % | 55 % |
| Horizon 50 | 4700 | 115 | sofort | sofort | 31 % | 15 % | 42 % |
| Hamster L5 | 2500 | 29 | 0.24 s | 0.24 s | 25 % | 23 % | 54 % |
| Walrus M6 | 4000 | 35 | 0.18 s | 0.27 s | 22 % | 24 % | 55 % |
| Buffalo X9 | 5200 | 29 | 0.73 s | 0.73 s | 25 % | 26 % | 39 % |
| Messer | 0 | 45 | – | – | 78 % | 32 % | 11 % |
| Machete | 100 | 65 | – | – | 85 % | 39 % | 15 % |
| Brechstange | 200 | 52 | – | – | 76 % | 32 % | 19 % |
| Axt | 300 | 95 | – | – | 84 % | 35 % | 13 % |
| Elektroschocker | 200 | 180 | – | – | 100 % | 29 % | 19 % |
| Armbrust | 1500 | 96 | 3.00 s | 3.00 s | – | – | – |
| Granatwerfer | 3500 | 110 | sofort | sofort | – | – | – |
| Flammenwerfer | 4000 | 3 × 6 | – | – | 72 % | 32 % | 20 % |
