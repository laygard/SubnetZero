# Testanleitung Version 0.21.0 und 0.21.1

Woher du das Spiel bekommst, steht in der [Anleitung zu Phase 1](TEST-PHASE-1.md).

## Grafik

Alles steht unter **Optionen → Grafik**.

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Im Freibad auf die Steinplatten und in Wadi auf Sandstein und Fels aus der Nähe schauen | Fugen und Steine haben Tiefe, die Fugen sieht man auch im Stehen, nichts springt oder schwimmt beim Gehen |
| 2 | Auf dem Pegelturm oder im U-Boot „Räume spiegeln“ einschalten und an glatten Böden, Rohren und lackierten Maschinen entlanggehen | Darin spiegelt sich der Raum statt des Himmels, auch was hinter einem liegt |
| 3 | Dabei eine Wand sprengen | Nach zwei Sekunden zeigt die Spiegelung das Loch, und es ruckelt nicht spürbar |
| 4 | Mit „Raytracing“ auf Borgo mehrere Wände sprengen | Das Bild stockt dabei nicht |

## Maps

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 5 | Fischerdorf, Karawanserei, Wadi, Güterhof, Freibad, Arena, Kraftwerk und Skigebiet am Tag ansehen | Die Sonne steht tief, an vielen Wänden wächst Efeu und am Boden liegt Laub. Gegner im Schatten sieht man noch gut |
| 6 | In einem Match auf Wadi die Kisten mit blauer Plane neben dem runden Turm ansehen | Keine spitzen Flächen ragen heraus, auch nicht nach einer Explosion |
| 7 | In Borgo die Krüge, Töpfe und Körbe aus der Nähe ansehen | Sie sind rund, man sieht keine Ecken |
| 8 | Beim Erstellen eines Spiels die Bilder der Maps ansehen | Auf jedem erkennt man die Map auch klein |

## Figuren und Waffen

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 9 | Zu zweit spielen und die andere Figur beim Zielen von der Seite ansehen | Hals und Kopf sitzen richtig, der Kopf hängt nicht nach vorn |
| 10 | Mit mehreren Waffen laufen, zielen und nachladen | Die Ärmel sind schmal, und beim Nachladen hängt kein Teil des Magazins in der Luft |
| 11 | Mit beiden Scharfschützengewehren schießen und durchladen | Die Hand hält die Kugel am Riegel und bewegt sich mit ihr |
| 12 | Sich mit eingeschalteter Kill-Cam treffen lassen | Name, Waffe und Entfernung stehen sauber untereinander |
| 13 | Mit vollem und mit leerem Magazin nachladen | Im vollen Magazin liegen Patronen, im leeren keine |

## Raytracing bei Nacht und in Räumen

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 14 | „Raytracing“ einschalten und auf Borgo bei Nacht an Laternen vorbeigehen | Wände und Boden um die Lampen nehmen ihr Licht an, nichts flackert |
| 15 | Mit „Raytracing“ im U-Boot den Alarm auslösen und wieder abstellen | Der ganze Raum wird rot und danach wieder normal |
