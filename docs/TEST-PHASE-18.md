# Testanleitung Version 0.16.0

Woher du das Spiel bekommst, steht in der [Anleitung zu Phase 1](TEST-PHASE-1.md). Zum Ausprobieren reicht ein Rechner mit Bots.

## Wind, Wasser, Explosionen

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Im Freibad Sonnenschirme und Bäume ansehen, im Wadi die Markisen und Planen, in Borgo die Wäsche | Stoff und Blätter bewegen sich leicht im Wind |
| 2 | Eine Granate neben einer hängenden Lampe, einem Bauzaun und einem Bild werfen | Lampe und Zaun schwingen kurz und beruhigen sich, das Bild hängt bis zur nächsten Runde schief |
| 3 | Im Pegelturm warten, bis das Wasser steigt, und auf schwimmende Kisten schießen | Kisten und Möbel steigen mit, Sachen auf Tischen fahren mit, Metall und Säcke bleiben unten. Treffer sitzen dort, wo die Kiste zu sehen ist |
| 4 | Mit einem zweiten Rechner später dazukommen | Beide sehen die schwimmenden Sachen an denselben Stellen |
| 5 | Schwimmringe im Freibad und Bojen im Hafen vom Fischerdorf ansehen | Sie treiben auf dem Wasser und stoßen nicht durch den Rand |
| 6 | Prop Hunt auf dem Freibad und im Fischerdorf starten | Schwimmringe und Bojen liegen still auf dem Wasser, niemand verrät sich durch Bewegung |
| 7 | Je eine Granate ins Wasser und auf festen Boden werfen | Im Wasser steigt eine Fontäne aus Tropfen, an Land ist der Rauch nach weniger als einer Sekunde dünn |
| 8 | Granatwerfer und Trommelschrotflinte halb leer schießen und nachladen | Die offene Trommel zeigt, was noch drin ist, im Magazin liegen Patronen |
| 9 | Ein Spiel hosten und das Fenster schließen, während die Map lädt, mehrmals und sehr früh | Das Spiel endet ohne Absturzmeldung |

## Infektion

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Infektion mit elf Bots auf der Arena starten | 15 Sekunden lang kann niemand verletzt werden, dann bricht die Infektion aus. Zwei Zombies jagen die anderen |
| 2 | Am Leben bleiben | Zombies kommen auf dich zu und stöhnen. Alle 60 Sekunden ist deine Munition wieder voll |
| 3 | Dich treffen lassen | Du fällst und stehst nach 3 Sekunden an derselben Stelle als Zombie auf, mit bloßen Händen und ohne Waffen. Oben zählt „Zombies“ hoch |
| 4 | Als Zombie zuschlagen | Die Arme schlagen abwechselnd. Ein Treffer reicht, dann steht dort „Du hast … infiziert“ |
| 5 | Warten, bis nur noch einer übrig ist | Sein Name steht groß auf dem Bildschirm, und er ist für alle markiert. Fällt er, hat er die Runde gewonnen |
| 6 | Einem laufenden Spiel an einem zweiten Rechner beitreten | Nach „OK“ fragt das Spiel nicht nach einem Team. Du steigst als Zombie ein |
| 7 | Zu zweit ohne Bots spielen | Es geht: einer jagt, der andere überlebt. In der nächsten Runde ist der andere der Zombie |
| 8 | Mit möglichst vielen Leuten und Bots spielen | Sind die Runden zu kurz oder zu lang? „Spieler je erstem Zombie“, „Rundenzeit“ und „Treffer bis zur Infektion“ stehen gleich vor dem Start |

## Klang, Kill-Cam, Regeln

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Unter Optionen, Allgemein den „Kopftreffer-Klang“ durchgehen | Jeder Klang ist sofort zu hören. Im Spiel kommt er nur beim eigenen Kopftreffer |
| 2 | Sich von einem Bot erschießen lassen und die Kill-Cam ansehen | Eine farbige Linie zeigt den Weg der Kugel, neben der Namenstafel steht der Schusswinkel. Bei Messer, Klauen und Granaten gibt es keine Linie |
| 3 | In „Alle Regeln“ die Nachladezeit auf 50 und auf 200 Prozent stellen | Hände, Klang und Anzeige passen zur neuen Dauer |
| 4 | Ein Spiel mit Power-ups auf zwei Maps ansehen | Sie erscheinen verteilt an wechselnden Stellen, die zu Fuß zu erreichen sind |
| 5 | In „Alle Regeln“ den Explosionsradius auf 50 und auf 200 Prozent stellen und Splittergranaten werfen | Explosion und Schaden reichen halb oder doppelt so weit. Das Waffenmenü nennt den neuen Radius, die Spielinfos beim Beitreten auch |
| 6 | Unter Optionen, Allgemein die „Fanfare“ durchgehen, dann in „Capture the Flag“ eine Flagge erobern | Jede ist sofort zu hören, die nächste löst die vorige ab. Im Spiel hört nur das eigene Team die gewählte, die Gegner einen fallenden Ton. Bei „Zufall“ kommt jedes Mal eine andere |
