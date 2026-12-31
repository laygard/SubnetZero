# Testanleitung Version 0.17.0

Woher du das Spiel bekommst, steht in der [Anleitung zu Phase 1](TEST-PHASE-1.md). Zum Ausprobieren reicht ein Rechner.

## Gemeinsam gegen Bots

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | „Gemeinsam gegen Bots“ auf der Arena allein starten | Ein blauer Kreis ist die Stellung, eine rote Markierung zeigt, woher die Bots kommen. Nach 20 Sekunden beginnt Welle 1 mit vier schwachen Bots |
| 2 | Eine Welle besiegen | „Welle 1 geschafft!“, Leben und Munition sind wieder voll. Die nächste Welle ist größer. Die letzten drei Gegner einer Welle sind markiert |
| 3 | Getroffen im Kreis stehen bleiben, ohne dass jemand schießt | Nach vier Sekunden steigt dein Leben langsam |
| 4 | Den Kreis verlassen und Bots hineinlassen | Es piept, und der Kreis verliert Prozente. Bei 0 ist die Welle verloren und kommt noch einmal, links steht ein Versuch weniger |
| 5 | Bis Welle 5 spielen | Ein Anführer kommt: größer, langsamer, mit Gatling und viel Leben, auch durch Wände markiert |
| 6 | Mit einem zweiten Rechner beitreten, auch mitten in einer Welle | Ihr seid beide im Team „Ihr“, ohne Teamwahl. Es kommen mehr Bots als allein |
| 7 | Einer von beiden fällt | Er schaut zu und kommt nach 15 Sekunden zurück. Fallen beide, ist die Welle verloren, und groß steht dort „Alle Verteidiger ausgeschaltet!“ |
| 8 | Zu zweit mehrere Wellen spielen | Ist es zu leicht oder zu schwer? „Wellen“, „Gegner je Spieler“, „Versuche“ und „Bots auf eurer Seite“ stehen gleich vor dem Start, wie gut die Bots spielen auch |

## Regen und Gewitter

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 9 | Eine Map draußen mit der Regel „Wetter“ auf Regen starten | Tropfen fallen, Boden und Wände sind nass, in Pfützen und Becken sieht man Ringe. Unter Dächern und in Räumen regnet es nicht |
| 10 | Dieselbe Map mit Gewitter | Blitze erhellen die Map kurz, der Donner folgt etwas später |
| 11 | Im Regen auf Mitspieler oder Bots achten | Auf jeder Grafikstufe sind sie gleich gut zu sehen |
| 12 | Regen auf deiner üblichen Grafikstufe | Das Spiel läuft weiter flüssig |

## Maps

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 13 | Durch Arena, Kraftwerk, Borgo und Wadi laufen | Keine dünnen dunklen Streifen in der Luft, lose Ziegel und kleine Teile haben alle Seiten |
| 14 | In Borgo in den Raum mit dem Tisch gehen | Das Fenster neben dem Tisch ist weg |

## Kaputtgehen, Umfallen, Wegfliegen

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 15 | Auf Stühle, Kisten, Flaschen und Fässer schießen | Holz bekommt Löcher und Risse, Metall Dellen, Glas und Keramik zerspringen. Leichtes fällt um |
| 16 | Eine Granate zwischen lose Sachen werfen | Sie fliegen weg, rollen und bleiben liegen, Leichtes weiter als Schweres. Nichts bleibt in der Luft stehen oder steckt in einer Wand |
| 17 | Einen Tisch umwerfen, auf dem etwas steht | Was darauf stand, fällt mit herunter |
| 18 | Mit einem zweiten Rechner dieselben Sachen ansehen, auch nach spätem Beitreten | Beide sehen dieselben Sachen an denselben Stellen liegen |
| 19 | Die nächste Runde beginnen | Alles steht wieder heil an seinem Platz |
| 20 | Prop Hunt spielen und auf Gegenstände schießen | Nichts fällt um, und Schäden sind nicht zu sehen |

## Einschusslöcher

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 21 | Auf Putz, Beton, Holz und Blech schießen, in der Sonne und im Schatten | Die Löcher passen in Farbe und Helligkeit zur Fläche |
| 22 | Lange auf dieselbe Stelle schießen | Der Putz platzt in der Farbe der Wand ab, die Löcher stapeln sich nicht |

## Rauch

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 23 | Eine Rauchgranate in die Sonne werfen und einmal um die Wolke gehen | Sie quillt auf, ist auf der Sonnenseite hell und dahinter grau, und auf dem Boden liegt ihr Schatten |
| 24 | Eine Rauchgranate an die Schattenkante eines Hauses werfen | Der Schatten des Hauses liegt weich auf der Wolke, ohne harte Kante |
| 25 | Bei Nacht eine Rauchgranate neben eine Lampe werfen | Die Wolke nimmt die Farbe der Lampe an und leuchtet nicht von selbst |
| 26 | In die Wolke hineingehen und wieder heraus | Drinnen ist nichts zu sehen, am Rand wird es allmählich klar |
| 27 | Zu zweit: einer steht hinter der Wolke, der andere schaut hin, erst auf „Niedrig“, dann auf „Ultra“ | Auf beiden Stufen verdeckt die Wolke gleich viel |
| 28 | Mit „Alles auf Maximum“ und FSR direkt vor der Wolke stehen und auf die Bildrate achten | Sie sinkt nur wenig |
| 29 | Eine Splittergranate in die Sonne und eine in den Schatten werfen | Der Rauch der Explosion ist dunkelgrau und nicht schwarz, im Schatten dunkler als in der Sonne |

## Erster Start

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 30 | Das Spiel nach der Installation zum allerersten Mal starten und ein Spiel erstellen | Der Ladebildschirm sagt, dass die Grafikkarte vorbereitet wird, und bewegt sich weiter. Er steht nie lange still (gemessen auf einem Laptop mit RTX 3080, Borgo: höchstens 2,1 s am Stück, 54 s insgesamt) |
| 31 | Während dieses ersten Ladens abbrechen oder das Fenster schließen | Das Spiel reagiert sofort |
| 32 | Danach noch einmal starten | Das Laden geht so schnell wie gewohnt, ohne den Hinweis |
