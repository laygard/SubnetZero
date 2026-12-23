# Waffen im Vergleich

Erzeugt mit `dotnet run -c Release --project tests/SubnetZero.Tests -- --balance 4 tabelle.md`. Die Werte helfen, Ausreißer zu finden. Echte Runden ersetzen sie nicht.

- **Bis zum Kill:** gerechnet, lauter Treffer auf die Brust ohne Weste. „sofort“ heißt, ein Treffer reicht.
- **Treffer, Kopf, Anteil:** gemessen. Je Waffe kämpfen acht mittelstarke Bots vier Spielminuten in der Arena. Die eine Hälfte hat die Waffe, die andere den Allrounder Falke R5. 50 % heißt gleich stark.
- Bots halten Abstand. Schrotflinten, Nahkampf und Flammenwerfer schneiden deshalb schlechter ab als bei Menschen, die sich anschleichen.
- Armbrust und Granatwerfer benutzen Bots nicht.
- Vier Minuten sind wenig. Unterschiede von einigen Prozentpunkten sind Zufall.

| Waffe | Preis | Schaden | Bis zum Kill auf 10 m | auf 30 m | Treffer der Bots | davon Kopf | Anteil der Kills gegen den Allrounder |
|---|---:|---:|---:|---:|---:|---:|---:|
| Spatz 9 | 200 | 26 | 0.60 s | 0.60 s | 21 % | 32 % | 47 % |
| Käuzchen 9 | 300 | 25 | 0.63 s | 0.79 s | 19 % | 35 % | 36 % |
| Specht 9 | 400 | 23 | 0.62 s | 0.77 s | 18 % | 30 % | 39 % |
| Duett 9 | 500 | 27 | 0.50 s | 0.62 s | 20 % | 29 % | 47 % |
| Hornisse 9 | 700 | 22 | 0.35 s | 0.42 s | 22 % | 30 % | 35 % |
| Bulle 44 | 800 | 54 | 0.40 s | 0.80 s | 18 % | 30 % | 30 % |
| Frettchen 12 | 1000 | 12 × 16 | 3.10 s | – | 66 % | 23 % | 11 % |
| Dachs 12 | 1200 | 9 × 17 | 0.88 s | > 10 s | 67 % | 39 % | 23 % |
| Marder 12 | 1700 | 9 × 14 | 0.60 s | > 10 s | 53 % | 39 % | 27 % |
| Vielfraß 12 | 2000 | 9 × 11 | 0.86 s | > 10 s | 49 % | 28 % | 17 % |
| Mücke 45 | 1000 | 26 | 0.41 s | 0.52 s | 25 % | 25 % | 39 % |
| Wespe 9 | 1200 | 23 | 0.30 s | 0.45 s | 26 % | 26 % | 42 % |
| Motte 9 | 1500 | 23 | 0.34 s | 0.51 s | 22 % | 29 % | 38 % |
| Libelle 10 | 1700 | 20 | 0.29 s | 0.40 s | 27 % | 24 % | 41 % |
| Heuschrecke 9 | 2000 | 22 | 0.40 s | 0.48 s | 21 % | 29 % | 38 % |
| Skorpion 5 | 2300 | 24 | 0.28 s | 0.35 s | 24 % | 25 % | 47 % |
| Kauz A1 | 1800 | 29 | 0.29 s | 0.29 s | 23 % | 25 % | 48 % |
| Dohle B2 | 2000 | 27 | 0.25 s | 0.33 s | 19 % | 26 % | 50 % |
| Falke R5 | 2700 | 31 | 0.27 s | 0.27 s | 22 % | 22 % | – |
| Keiler K7 | 2900 | 36 | 0.20 s | 0.20 s | 20 % | 27 % | 54 % |
| Uhu S4 | 3000 | 30 | 0.29 s | 0.29 s | 23 % | 21 % | 49 % |
| Kranich B3 | 2300 | 31 | 0.44 s | 0.44 s | 19 % | 21 % | 50 % |
| Sperber V8 | 3300 | 32 | 0.30 s | 0.30 s | 21 % | 26 % | 49 % |
| Reiher 30 | 1700 | 76 | 1.15 s | 1.15 s | 27 % | 39 % | 33 % |
| Luchs 38 | 2000 | 64 | 0.63 s | 0.63 s | 22 % | 40 % | 37 % |
| Habicht A2 | 3500 | 68 | 0.29 s | 0.29 s | 14 % | 47 % | 42 % |
| Milan D8 | 4000 | 72 | 0.32 s | 0.32 s | 16 % | 44 % | 44 % |
| Horizont 50 | 4700 | 115 | sofort | sofort | 26 % | 37 % | 37 % |
| Hamster L5 | 2500 | 29 | 0.24 s | 0.24 s | 18 % | 25 % | 47 % |
| Walross M6 | 4000 | 35 | 0.18 s | 0.27 s | 15 % | 34 % | 48 % |
| Bison M9 | 5200 | 29 | 0.73 s | 0.73 s | 23 % | 27 % | 41 % |
| Messer | 0 | 45 | – | – | 75 % | 34 % | 18 % |
| Machete | 100 | 65 | – | – | 85 % | 33 % | 18 % |
| Brechstange | 200 | 52 | – | – | 74 % | 37 % | 16 % |
| Axt | 300 | 95 | – | – | 83 % | 38 % | 15 % |
| Elektroschocker | 200 | 180 | – | – | 97 % | 20 % | 24 % |
| Armbrust | 1500 | 96 | 3.00 s | 3.00 s | – | – | – |
| Granatwerfer | 3500 | 110 | sofort | sofort | – | – | – |
| Flammenwerfer | 4000 | 3 × 6 | – | – | 73 % | 26 % | 22 % |
