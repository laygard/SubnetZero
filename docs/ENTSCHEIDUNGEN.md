# Entscheidungen

Kurze Notizen, warum etwas so gebaut ist. Neueste Phase zuerst.

## Phase 26: Version 0.24.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Ruckler im ersten Match | Flaggen, Markierungen, Konfetti und der Punkt im Visier werden schon beim Laden einmal gezeichnet, und was die Grafikkarte daraus macht, bleibt da | Sonst baut sie es mitten im Match, und das Bild steht so lange. |
| Mitspieler mit 0.23.0 | Sie können nicht beitreten und bekommen gesagt, warum | Explosionen bewegen jetzt mehr als vorher. Mit demselben Stand bei allen gibt es keine halben Fehler. |

## Phase 25: Version 0.23.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Neue Spaßwaffen | Peitsche, Laubbläser, Schrumpfstrahler und Bananenschale liegen in der Mod „fun“ und arbeiten über Skripte | Wer keine will, hat sie nicht, und eigene Mods können dasselbe. |
| Waffen ohne Schaden | Laubbläser und Bananenschale gibt es nicht in Gun Game, und Bots nehmen sie nicht | Dort käme man mit ihnen nicht weiter, und ein Bot würde damit nur herumstehen. |
| Mitspieler mit 0.22.0 | Sie können nicht beitreten und bekommen gesagt, warum | Waffen und Skripte können mehr als vorher. Mit demselben Stand bei allen gibt es keine halben Fehler. |

## Phase 24: Version 0.22.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Zielfernrohre | Nur die Linse vergrößert. Das ganze Bild zu vergrößern bleibt als Einstellung | So sieht man beim Zielen noch, was neben einem passiert. Die Welt wird dafür zweimal gezeichnet, das ist nicht jeder Grafikkarte recht. |
| Raytracing beim Wechsel der Map | Es hält an, bis die neue Map ganz da ist, und die alte wird erst ein paar Bilder später weggeräumt | In 0.21.0 blieb dabei einmal die Grafikkarte hängen. Die Ursache ist nicht bewiesen, mit dieser Absicherung trat es nicht mehr auf. |
| U-Boot mit Raytracing | Es bleibt so dunkel, wie es ist | So gefällt es. |

## Phase 23: Version 0.21.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Räume in Spiegelungen | Nur auf Maps, die ganz drinnen liegen. Jeder Raum wird einmal aufgenommen, neu nur nach einer Sprengung, bei Nacht oder Alarm. Eigener Schalter, ab Werk aus | Dort spiegelt die Engine sonst den Himmel, wo das Bild aufhört. Was es an Bildrate kostet, muss erst auf einer echten Grafikkarte gemessen werden. |
| Räume in Spiegelungen | Spieler sind darin nicht zu sehen, und das gleichmäßige Licht bleibt, wie es ist | Niemand soll mehr sehen als ohne den Schalter. |
| Tiefe in verstreuten Oberflächen | Wo zwei Ausschnitte desselben Bildes ineinander übergehen, ist die Fläche flach | Sonst springt die Tiefe an dieser Stelle. |
| Fugen auf Sandstein und Steinplatten | Sie sind tiefer und dunkler, als das Foto sie zeigt | Die echte Tiefe war aus Stehhöhe kaum zu sehen und kostet trotzdem Bildrate. |

## Phase 22: Version 0.20.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Raytracing | Eigener Schalter, ab Werk auf jeder Stufe aus. Es ersetzt indirektes Licht, nahes Licht und Schatten in Ecken, die Spiegelungen lassen sich einzeln abschalten. Drinnen und nachts werfen auch Lampen ihr Licht zurück | Godot bringt nur die Grundlage für Strahlen mit, das Licht rechnen wir selbst. Was es an Bildrate kostet, muss erst auf einer echten Grafikkarte gemessen werden. |
| Raytracing | Auch die dunkelste Ecke behält ein Zehntel des normalen Schattenlichts | Niemand soll sich mit Raytracing schlechter sehen lassen als ohne. |
| Alter, Stoff und Filmfarben | Drei eigene Schalter in der Grafik, ab „Mittel“ an | Geschmack und Bildrate sind verschieden, und die Bilder sollen auch ohne sie stimmen. |
| Laub und Efeu | Stehen in der Map-Datei unter `growth` und wachsen erst beim Laden | Die Modelle der Maps müssen nicht neu gebaut werden, und eigene Maps können es auch. |
| Pumpen, Kräne und Silos | Nur das Bild ist neu, Deckung und Wege bleiben gleich | Wer die Map kennt, findet sich sofort zurecht. |

## Phase 21: Version 0.19.0

### Große Kisten, Fahrzeuge, Sonnenschirme und Bauzäune

| Thema | Entscheidung | Grund |
|---|---|---|
| Wer rechnet | Der Server rechnet Weg und Endlage im Hintergrund und schickt beides einmal. Jeder Rechner spielt denselben Weg ab und landet genau auf der Endlage | Alle sehen dasselbe, auch wer später kommt, und während des Flugs braucht es keinen Netzverkehr. |
| Im Flug | Keine Kollision, erst am Ende ist die Sache wieder fest. Wer dort steht, kommt direkt daneben heraus | Bewegliche Kollision müsste jeder Client im selben Schritt vorhersagen. So klemmt niemand. |
| Wege | Vor jedem Stoß wird geprüft: Alle Plätze bleiben erreichbar, kein Startpunkt wird verdeckt. Sonst wird der Stoß schwächer, und zur Not bleibt die Sache stehen | Bots und Spieler sollen nie eingesperrt sein. |
| Schräge Deckung | Eine gedrehte Kiste besteht für Kugeln und Spieler aus schmalen geraden Quadern | Bewegung, Schüsse und Wegesuche kennen nur gerade Quader und bleiben, wie sie sind. |
| Nur Explosionen | Schüsse und Spieler schieben nichts. Direkt neben einer Granate fliegt alles mit mindestens rund 4 m/s los, Fahrzeuge höchstens mit 5,8 m/s. Steht eine Wand im Weg oder ginge ein Weg zu, probiert der Server andere Richtungen | Deckung soll sich nicht nebenbei auflösen. |
| Deckung vor Explosionen | Steht etwas Festes dazwischen, bewegt sich nichts. Nur die unsichtbare Grenze zählt für Zäune und ihre Füße nicht. In einem Stapel hält die obere Kiste die untere nicht fest, sie fällt hinterher | Die Zäune stehen in der Grenze und wären sonst aus der Map heraus nie zu bewegen. |
| Bild | Kisten und Sonnenschirme werden beim Laden aus dem Modell der Map geschnitten. Die Map-Datei nennt nur Mitte und Größe | Die Modelle müssen nicht neu gebaut werden. |
| Schäden an Fahrzeugen | Dellen entstehen im Shader aus der Liste der Treffer. Nur beschädigte Fahrzeuge bekommen ihn. Um Räder und Kennzeichen herum bleibt das Blech gerade | Alle sehen dieselben Dellen, und heile Fahrzeuge kosten nichts. |
| Prop Hunt | Alles bleibt fest, auch Reifen. Es gilt `stillDecor` | Bewegung würde verraten, wer echt ist. |
| Licht | Diese Sachen halten auf hoher Grafik kein gestreutes Licht mehr ab | Fest eingerechnet, wäre an ihrem alten Platz ein dunkler Fleck. |

## Phase 20: Version 0.18.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Auszeichnungen des Abends, Zählung | Auf dem Server (`Evening`), über alle Matches, Maps und Modi. Beim Host liegt der Stand in `evening.json`, nach 6 Stunden Pause beginnt ein neuer Abend | Ein Wechsel des Modus startet den Server neu, und auch nach einem Neustart des Spiels soll nichts fehlen. |
| Auszeichnungen, wer zählt | Nur Menschen, wiedererkannt an derselben Kennung wie nach einer verlorenen Verbindung | Titel für Bots interessieren niemanden, und ein neuer Name ändert nichts. |
| Auszeichnungen, Vergabe | Ein Titel geht immer an den höchsten Wert. Erst bekommt jeder einen, dann gibt es zweite, höchstens 12. Wer nichts hat, bekommt „Dabei sein ist alles“ | Alle sollen vorkommen, ohne dass ein Titel gelogen ist. |
| Auszeichnungen, Zeitpunkt | Der Host zeigt sie, sofort oder nach dem laufenden Match. Dann wartet das nächste Match `EveningSeconds` (60 s) | Nur der Host weiß, wann der Abend zu Ende ist. |
| Auszeichnungen in geheimen Modi | Das laufende Match zählt erst an seinem Ende mit | Sonst verriete die Tabelle, wer in TTT getötet hat. |
| 1 gegen 1: Ort | Ein Ring von 25 m auf den vorhandenen Maps, für jedes Duell an einer anderen Stelle. Er wird ab 40 % der Zeit kleiner | Zwei Spieler suchen sich auf einer ganzen Map zu lange, und die anderen schauen dabei zu. Bots brauchen darin im Schnitt 5 bis 13 s je Runde. |
| 1 gegen 1: ein Duell nach dem anderen | Nie zwei gleichzeitig | Zuschauen gehört dazu, und zwei Duelle auf einer Map stören sich. |
| 1 gegen 1: Waffen | Beide bekommen dieselbe, jede Runde eine andere, dazu die üblichen Granaten. Eigene Wahl ist einstellbar | Es soll das Können entscheiden, und jede Runde ist anders. |
| 1 gegen 1: Auslosung | Mitspieler treffen zuerst auf Bots. Freilose bekommen zuerst Bots | Alle sollen spielen, und die Duelle unter Freunden kommen am Schluss. |
| 1 gegen 1: nur Bots | Wird ausgelost, solange ein Mensch da ist | Niemand will nach dem Ausscheiden Bots abwarten. |
| 1 gegen 1: Zuschauen | Nur aus den Augen der beiden, keine freie Kamera | Alle sitzen im selben Raum, von oben sieht man zu viel. |
| 1 gegen 1: Kommen und Gehen | Wer geht, verliert das Duell. Wer kommt, übernimmt einen frei gewordenen Platz oder spielt gegen ein Freilos, sonst wartet er auf das nächste Turnier | Der Baum bleibt gültig, und niemand wartet länger als nötig. |

## Phase 19: Version 0.17.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Gemeinsam gegen Bots: Zahl der Bots | Bestimmt der Modus („Höchstens gleichzeitig“ und „Bots auf eurer Seite“), nicht das Bot-Menü. Der Host wählt nur, wie gut sie spielen | Die Größe der Welle folgt aus der Zahl der Spieler. Zwei Stellen für dieselbe Zahl würden sich widersprechen. |
| Gemeinsam gegen Bots: Härte | Je Welle 20 % mehr Gegner, dazu mehr Leben, mehr Schaden, bessere Waffen und besseres Können. In den ersten Wellen eine Stufe unter der Wahl des Hosts, am Ende bei einigen eine darüber | Ausprobiert mit Bots auf beiden Seiten auf allen Maps: Mittlere Bots schaffen von selbst zwei bis drei Wellen. |
| Gemeinsam gegen Bots: Helfer | Zählen bei der Größe der Welle halb. Reichen die Plätze des Servers nicht, sind immer mehr Bots Gegner als Verteidiger da sind | Mit 13 Helfern auf 16 Plätzen kamen auf dem Laptop schon in Welle 1 etwa 36 Gegner, aber nur zwei gleichzeitig. |
| Gemeinsam gegen Bots: Tod | Nach 15 s zurück, solange jemand steht. Verlorene Wellen kommen noch einmal, dreimal insgesamt | Zu zweit soll niemand lange zuschauen, und ein Fehler beendet nicht den Abend. |
| Bilder in der CI | Fehlt ein Bild, wird der Lauf rot. Mittlere und hohe Grafik zeigen je Map zwei Orte ohne laufendes Spiel, ganze Spiele laufen nur mit einfacher Grafik | Ohne Grafikkarte braucht ein Bild viele Sekunden. Mit laufendem Spiel kam auf mittel und hoch nie eines zustande, und der Lauf galt trotzdem als grün. |

## Phase 18: Version 0.16.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Schwimmen: Berechnung | Eigene Formel statt Godot-Physik. Der Platz folgt nur aus Wasserstand und Uhr, nie aus dem Platz davor | Der Server läuft ohne Godot. So sehen alle dasselbe, auch wer später kommt, und über das Netz geht nichts. |
| Schwimmen: Treffer | Der Server bewegt die Sachen mit | Sonst träfe man sie dort, wo sie früher standen. |
| Schwimmen: Wände | Jede Sache sucht sich beim Start einen freien Platz in der Nähe und treibt nur dort. An Hindernissen steigt sie gerade nach oben, unter Decken bleibt sie hängen | Echte Zusammenstöße wären nicht mehr aus der Uhr zu berechnen. |
| Schwimmen: Ladung | Auf Tischen und Paletten fährt alles mit, auch was sonst untergeht. Ist die Ladung zu groß, bleibt beides am Boden | Leichter zu lesen als ein Tisch, der unter seinen Tassen wegtreibt. |
| Schwimmen: Prop Hunt | Alles bleibt stehen (`stillDecor`) | Eine treibende Kiste wäre sicher echt. |
| Schwimmen: Schatten | Treibende Sachen werfen im Licht von Lampen keinen Schatten, in der Sonne schon | Sonst müsste die Grafikkarte die Schatten jeder Lampe in jedem Bild neu zeichnen. |
| Fanfare | Nur das Team, das die Flagge erobert, hört sie, und jeder wählt seine unter Optionen, Allgemein. Die Gegner hören weiter den fallenden Ton. „Aus“ ist der kurze Ton von früher | Wunsch des Besitzers. Ein Punkt muss auch ohne Fanfare zu hören sein, und wer ihn gemacht hat, soll am Klang zu erkennen sein. |
| Nachladezeit | Regel in Prozent, 50 bis 200, normal 90. Die Werte der Waffen bleiben, wie sie sind. Hände, Klang und Anzeige richten sich danach | Wunsch des Besitzers: etwas kürzer und einstellbar. Als Regel des Hosts gilt sie für alle gleich, und das Verhältnis der Waffen zueinander bleibt. |
| Explosionsradius | Regel in Prozent, 50 bis 500, normal 150. Mehr als 150 reißt auch größere Löcher in Wände. Gilt für Splitter- und Haftgranate und für Geschosse mit `radius`, nicht für Gasflaschen, die Ladung und Skripte. Der Schaden in der Mitte bleibt | Wunsch des Besitzers. Das Bild der Explosion wächst mit, weil beide denselben Radius bekommen. Bots halten mehr Abstand, wenn er größer ist. |

## Phase 17: Version 0.15.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Kopfschüsse der Bots | Wer auf die Brust zielt, lässt die Waffe nicht mehr zum Kopf hochwandern, und absichtlich auf den Kopf zielen Bots viel seltener | Bei mittleren Bots war fast jeder zweite Kill ein Kopfschuss, meist aus Versehen. Jetzt sind es bei leichten etwa 15 %, mittleren 20 %, schweren 22 % und Hardcore 40 bis 45 %. Messen: `--danger 6` in den Tests. |
| Granaten der Bots | Seltener, neben das Ziel und mit Pause im Team, je Stufe verschieden | Ein leichter Bot warf 1,7 Granaten je Minute, die Hälfte davon keine fünf Sekunden nach einem Mitspieler. Jetzt sind es 0,3 und nie zwei kurz hintereinander. Nur Hardcore darf das noch. |
| Leichte und mittlere Bots | Reagieren später und zielen ungenauer, drehen sich aber so schnell wie vorher | Vom ersten Treffer bis zum Tod bleiben bei mittleren etwa 2 statt 1,4 Sekunden. Langsameres Drehen gilt auch beim Laufen, dann bleiben sie auf Wadi hängen. |
| Absturz in Godot | Die Pakete bekommen Godots GodotSharp.dll mit einer eigenen Korrektur, beim Bau eingesetzt und geprüft (`tools/godot-fix`) | Godot gibt der Engine Adressen, die .NET währenddessen verschieben kann. Das trifft selten, aber jedes Spiel mit C#, und bei Godot ist keine Behebung in Sicht. |
| Schaden nach Entfernung | Eine Kurve je Waffe (`damageFalloff`) statt eines festen Anteils je 25 m: bis zu einer Entfernung voller Schaden, danach fällt er | Vorher ging schon ab dem ersten Meter ein wenig verloren und nirgends deutlich. Man merkte den Unterschied nicht. |
| Schrotflinten | Nah 144 bis 264 statt 117 bis 192 Schaden, wenn alles trifft, auf 14 m höchstens die Hälfte, ab 22 m ein Fünftel. Bots gehen damit näher heran und nehmen von weitem die Pistole | Sie sollen ihre Entfernung haben und dort gefährlich sein, auch gegen Westen. |
| Andere Schusswaffen | Pistolen und Maschinenpistolen voll bis 10 m, Gewehre und Maschinengewehre bis 20 m, Präzisionsgewehre immer. Auf 50 m bleiben Gewehre fast wie vorher | Im Duell der Bots verschiebt sich dadurch kaum etwas, auch nicht zwischen den Waffen beider Seiten. |
| Nahkampf | Messer, Machete und Brechstange schneller und stärker, ein Schlag mit der Axt reicht auch durch die Weste | Wer so nah herankommt, soll etwas davon haben. |
| Grafikmenü | „Qualität“ bleibt und stellt alles ein. Darunter lässt sich jeder Teil einzeln ändern, gespeichert wird nur die Abweichung | Wer nichts Einzelnes will, merkt nichts davon, und alte Einstellungen gelten weiter. |
| Neue Qualität gewählt | Einzelne Änderungen fallen weg, Hochskalierung und ihre Auflösung bleiben | „Hoch“ soll wirklich Hoch sein. FSR hängt am Geschmack und an der Grafikkarte. |
| Hochskalierung | FSR 1 und FSR 2.2, wie sie in Godot eingebaut sind | Läuft auf allen Karten, unter Windows und Linux, ohne Erweiterung. FSR 4 geht nur auf neuen Karten von AMD unter Windows. |
| FSR ab Werk | „Hoch“ und „Ultra“ mit FSR 2.2 in voller Auflösung, „Mittel“ und „Niedrig“ ohne. Wer selbst gewählt hat, behält seine Wahl | Auf einer RTX 3080 im Match gleich schnell wie ohne (66 fps), aber mit dem besseren Bild. 67 % bringt 92 fps bei leichten Treppen an Kanten, deshalb nicht ab Werk. |
| Feine Drähte | Eigene Einstellung (MSAA unter FSR 2.2), nur bei „Ultra“ von selbst an (2x), nur in voller Auflösung | Ferne Zäune werden damit vollständiger, das kostet auf einer RTX 3080 gut 1 ms je Bild. Bei 67 % hilft es nicht, das wurde an einem Zaun ausprobiert. |
| FSR 2.2 und Kantenglättung | Mit FSR 2.2 sind SMAA und das normale MSAA aus | FSR 2.2 glättet selbst, doppelt kostet nur und macht das Bild weich. |
| Keine Schatten | Gibt es nicht, nur „Niedrig“ und „Nah“ | Niemand soll durch eine Einstellung jemanden sehen, den andere nicht sehen. |
| Kontaktschatten | Die von Godot 4.8 für die Sonne, kurz, dünn (0,004) und ohne Unschärfe, vorerst auf jeder Stufe aus und nur von Hand an | Sie füllen die Lücke zwischen Gegenstand und Schatten. Mit Godots Standard (0,01) verschmieren sie aber Blattschatten zu Streifen, noch dünner (0,002) bleiben nur Umrisse, und die Unschärfe macht die Kanten körnig. Pflanzen lassen sich nicht ausnehmen. Angesehen ist das bisher nur an einer Stelle der Arena. |
| Kleinere Texturen | Die großen Stufen werden gar nicht erst geladen, bei Oberflächen und Modellen. Gilt ab dem nächsten Beitreten | Spart wirklich Speicher der Grafikkarte: in der Arena 603 statt 2232 MB auf der kleinsten Stufe. |

## Phase 17: Mündungsfeuer und Explosionen

| Thema | Entscheidung | Grund |
|---|---|---|
| Flammen und Rauch | Bewegte Bilder echter Simulationen (Unity Labs, CC0) statt runder Lichtflecken, Mündungsflammen nach Bildern von Kenney (CC0) | Eine Simulation im Spiel wäre zu teuer, die Bilder kosten fast nichts. |
| Grafikstufen | Feuer, Rauch und Flimmern sind auf jeder Stufe gleich | Sonst sähe jemand mit niedriger Stufe durch eine Explosion hindurch. |
| Eigenes Mündungsfeuer | Die Bildmitte bleibt frei, beim Zielen mehr als aus der Hüfte | Der Gegner, auf den man zielt, darf nie dahinter verschwinden. |
| Schalldämpfer | Schwaches Glimmen, keine Flamme und keine Funken. Den Rauch sieht nur der Schütze selbst | Er soll verborgen bleiben. |
| Dauer | Nach 0,6 Sekunden ist der Rauch einer Explosion grau und durchsichtig, nach 1,7 Sekunden weg | Er ersetzt keine Rauchgranate. |
| Hitzeflimmern und Druckwelle | Verzerren das fertige Bild um wenige Pixel | Ein Verzerren in der Szene würde Glas und Rauchwolken dahinter verschwinden lassen. |
| Boden | Sand und Gras werfen Erde hoch, alles Gebaute grauen Staub und Brocken. Im Wasser steigt eine weiße Fontäne auf statt Rauch, ab 35 cm Tiefe ohne Feuer | So passt die Explosion zum Ort. |
| Liegenbleibendes | Ruß, Löcher und Brocken folgen weiter den Schaltern dafür. Feuer, Rauch und Funken bleiben nie liegen | Es gibt nichts Neues auszuschalten. |

## Phase 17: Spiel erstellen

| Thema | Entscheidung | Grund |
|---|---|---|
| Ablauf | Vier Schritte: Modus, Map, Einstellungen, Modifikatoren. Modus und Map in beliebiger Reihenfolge | Manche wollen einen Modus spielen, andere eine Map. Eine Frage je Seite ist auch für Neue klar. Der Spaß-Teil hat seine eigene Seite, wer ihn nicht will, startet gleich aus den Einstellungen. |
| Einstellungen je Map | Nur was auf der Map etwas bewirkt: Wasser, Alarm, Tageszeit, Wetter, Tiere und sprengbare Wände fehlen, wo es sie nicht gibt | Ein Schalter ohne Wirkung verwirrt. Bei mehreren Maps nacheinander reicht es, wenn eine davon passt. |
| Ziffern | In Menüs mit Maus nicht mehr zu sehen, die Tasten gehen weiter. Kaufmenü und kleine Liste zeigen sie | Sie lenken von den Bildern ab, und die meisten klicken. |
| Wie zuletzt | Eigene Karte, die gleich zu den Einstellungen führt | Wer jeden Abend dasselbe spielt, soll nicht jedes Mal alles durchklicken. |
| Passt nicht zusammen | Grau mit Grund, am Ende der Liste | Verschwundene Maps sucht man. Taktik ohne Ziele hat noch nie funktioniert. |
| Einstellungen | Drei bis vier wichtige je Modus (`"main"` in seiner Datei), der Rest unter „Alle Regeln“ | Taktik hat zwanzig Zahlen, die meisten ändert niemand. |

## Phase 17: Infos beim Beitreten

| Thema | Entscheidung | Grund |
|---|---|---|
| Wo | In der Serverliste neben dem gewählten Spiel und noch einmal auf dem Ladebildschirm | Vor dem Beitreten hilft es bei der Wahl, beim Laden hat man Zeit zum Lesen. |
| Was | Nur, was im Modus auf dieser Map zählt. Power-ups und Fallen stehen immer da, auch wenn sie aus sind, alles Übrige nur, wenn der Host es geändert hat | Alle Regeln wären über vierzig Zeilen. |
| Im Netz | Nur die Abweichungen vom Standard, am Ende der vorhandenen Pakete. Die Protokollversion bleibt | Wer den Teil nicht kennt, hört vorher auf zu lesen. Wer ihn vermisst, zeigt nur Map und Modus. |
| OK und Teamwahl | Nach dem Laden bleibt der Bildschirm bis OK stehen, dann folgt in Modi mit Teams die Wahl. Beim Mapwechsel und nach einem Wechsel der Mods nicht | Man soll in Ruhe lesen können. Im laufenden Match würden sonst alle auf einen warten. |
| Während jemand liest | Der Server lässt ihn erst nach der Wahl hinein, sein Platz ist aber belegt | Niemand steht ungeschützt herum, und das Spiel der anderen läuft weiter. |
| Volles Team | Wählbar, wenn dort ein Bot ist: der wechselt mit seinem nächsten Leben. Sonst nur bei gleich vielen oder weniger Spielern | Mit Bots hätte sonst fast jeder nur ein Team zur Wahl. |

## Phase 17: Teams ausgleichen

| Thema | Entscheidung | Grund |
|---|---|---|
| Ab wann | Erst bei zwei Unterschied | Bei ungerader Zahl ist einer mehr nicht zu vermeiden. |
| Wer wechselt | Zuerst ein Bot, sonst wer zuletzt kam. Stirbt der 20 Sekunden lang nicht, der Nächste, der stirbt | Wer schon lange im Team spielt, soll bleiben. Aber niemand soll den Ausgleich aufhalten, nur weil er gut ist. |
| Wann | Nach dem Tod, in Modi mit Runden dazwischen. Spieler frühestens nach drei Sekunden | Niemand wird aus einem Kampf gerissen, und in der Zeit kann ein Bot die Lücke füllen. |
| Ein Team ist ganz weg | In Taktik und Prop Hunt wird sofort ausgeglichen | Sonst begänne nie wieder eine Runde. |
| Host verschiebt jemanden | Der bleibt dort bis zum Ende des Matches | Der Host weiß, warum. |
| Regel aus | Jeder darf in jedes Team | Dann können Freunde zusammen gegen Bots spielen. |

## Phase 17: Waffen je Seite

| Thema | Entscheidung | Grund |
|---|---|---|
| Eigene Waffen je Seite | Im Taktikmodus hat jede Seite Pistole, Maschinenpistole, Schrotflinte, Gewehre, Scharfschützengewehr und Maschinengewehr für sich. Alles andere teilen sich beide. Der Host kann es mit `side_weapons` abschalten, in anderen Modi gilt es nicht | Man erkennt am Umriss und am Klang, wer vor einem steht. Freie Modi sollen frei bleiben. |
| Preise der Sturmgewehre | Boar R7 2700, Kestrel R5 2900 (vorher umgekehrt) | Die Angreifer haben mehr Schaden und mehr Rückstoß, die Verteidiger das ruhigere Gewehr. Kills gegen Kills lagen beide im Bot-Test gleichauf. |
| Startpistolen je Seite | Angreifer beginnen mit der Finch 9, Verteidiger mit der Owlet 9. Beide kosten 200 | Die Owlet ist leiser und dafür schwächer, keine Seite hat in der ersten Runde einen klaren Vorteil. |
| Ausrüstungen (F3 bis F7) | Jede Waffe einer Seite nennt ihr Gegenstück (`counterpart`), Anzeige, Preis und Kauf nehmen immer das der eigenen Seite. Gespeichert bleibt, was man gewählt hat | Nach dem Seitenwechsel passt dieselbe Taste ohne Umstellen. |
| Startwaffen im Modus | `startWeapons` darf Waffen beider Seiten nennen, jeder bekommt die seiner Seite | Ein Modus braucht dafür keine eigene Einstellung. |
| Brandflasche | Angreifer werfen die Brandflasche (400), Verteidiger die Brandgranate | Man sieht am Wurf, woher das Feuer kommt. |
| Bots und Feuer | Bots wählen zufällig unter ihren Granaten, Feuer öfter an Engstellen und an der bewachten Ladung, nie nahe an Mitspielern. Beim Kauf ersetzt es die Splittergranate | Vorher nahmen sie immer das erste Fach und warfen nie Feuer. Mehr Granaten als vorher sollen es nicht werden. |
| Visiere | Hinten ein dünner Ring mit 14 mm Loch statt einer Platte, das Auge 13 cm dahinter. Mit Rotpunkt sind die Klappvisiere umgelegt | Korn und Ziel bleiben beim Zielen frei. |
| Schrotflinten | Bleiben, wie sie sind | Abgesägt gegen halbautomatisch, die Seiten unterscheiden sich schon. |
| Gewehre im Stil bekannter Vorbilder | Bauart ja, Namen, Hersteller und Zeichen nein | Man versteht die Waffe sofort, und nichts Geschütztes liegt im Repo. |

## Phase 16: Version 0.14.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Steigendes Wasser: Höhe | Eine Fläche über die ganze Map, die Höhe folgt allein aus der Uhr der Runde | Der Server muss nur die Uhr schicken, und alle sehen dasselbe. |
| Steigendes Wasser: Stufen | Es steigt um ein Stockwerk und bleibt dann stehen, 15 Sekunden vorher heult die Sirene, und rote Lampen zeigen die Treppen | Niemand ertrinkt überrascht, und jedes Stockwerk wird eine Weile bespielt. |
| Ertrinken | 12 Sekunden Luft, danach verliert man schrittweise Leben. Der Abschuss zählt für den, der kurz vorher getroffen hat | Zeit genug für den Weg nach oben, und wer jemanden ins Wasser treibt, geht nicht leer aus. |
| Modi ohne neues Leben | Auch das Dach läuft voll, nur das Windenhaus bleibt trocken | Sonst könnten sich zwei Teams dort ohne Ende belauern. |
| Modi mit neuem Leben | Nach der höchsten Stufe läuft das Wasser ab und steigt neu | Die unteren Stockwerke kommen so wieder dran. |
| Kugeln im Wasser | Verlieren schnell an Kraft, Feuer geht aus | Wasser ist eine Deckung mit Preis: die Luft. |
| Radar in hohen Maps | Zeigt das Stockwerk, auf dem man steht (`floors`) | Mit dem tiefsten Boden für alle wäre das Bild in den oberen Stockwerken falsch. |
| Licht in Gebäude-Maps | Die Map sagt `indoors`, dann rechnet auch hohe Grafik kein zurückgeworfenes Sonnenlicht | Die Kranhalle war sonst nur bei hoher Grafik fast schwarz. Niemand soll wegen seiner Einstellung weniger sehen. |
| Pegelturm: Schutzwände unten | Zwei Trennwände und kurze Wände zwischen den Startplätzen | Bots trafen sich schon nach 2 Sekunden am Start. |
| Wege der Bots zwischen Stockwerken | Kein Weg führt durch eine Decke, und neben tiefen Schächten wird keine Ecke abgekürzt | Sie liefen sonst unter ihrem Ziel im Kreis oder stürzten ab. |
| Zerstörbare Wände: Stellen | Feste Stellen je Map statt überall | Jeder neue Weg ist geprüft: Boden auf beiden Seiten, Platz zum Durchgehen und kein Blick unter die Map. |
| Zerstörbare Wände: Netz | Der Server schickt nur die Stufe jeder Stelle. Die Form folgt aus Ort und Variante | Alle sehen dasselbe Loch, und es kostet fast keine Daten. |
| Zerstörbare Wände: Zwei Stufen | Erst Risse und Guckloch, dann der Durchgang | Wer dahinter steht, ist gewarnt. |
| Zerstörbare Wände: Kollision | Das Loch zum Durchgehen ist nie größer als das sichtbare | Niemand läuft durch etwas, das wie Wand aussieht. |
| Zerstörbare Wände: Schutt | Nur zum Ansehen, höchstens knöchelhoch im Durchgang | Niemand bleibt hängen, und Bots brauchen keinen Umweg. |
| Zerstörbare Wände: Aussehen | Bruchkanten, Steine und Schutt werden für jedes Loch berechnet, die Oberflächen darauf sind Scans. Keine fertigen Modelle kaputter Wände | Ein Loch passt so in jede Wand, auch in Maps aus Mods, und im Netz steht weiter nur eine Zahl je Wand. |
| Begehbare Gebäude: Bau | Das Haus wird wie bisher geschlossen gebaut, danach schneiden `tools/assets/rooms.py` und `*_rooms.py` Türen und Raum heraus | Außen bleibt alles, wie es war, und ein neuer Raum braucht nur eine kurze Beschreibung. |
| Begehbare Gebäude: Eingänge | Jeder Raum hat zwei Türen, meist auch ein Fenster | Niemand sitzt fest, und kein Raum ist eine sichere Festung. |
| Begehbare Gebäude: Licht | Lampen stehen in der Map und leuchten am Tag auf jeder Grafikstufe gleich | Niemand soll wegen seiner Einstellung drinnen weniger sehen. |
| Begehbare Gebäude: Schatten der Lampen | Nur die 3 nächsten Lampen werfen Schatten (Ultra 5), draußen nur direkt vor der Tür, und kleine Dinge wie Tassen keinen. Einmal gewählt, behält eine Lampe ihn mindestens 2,5 Sekunden. Wände gibt es dafür als kleine Netze ohne Blätter ein zweites Mal | Godot zeichnet sonst für jede Lampe im Blick die halbe Map noch einmal, und mit wehenden Blättern darin sogar in jedem Bild. |
| Liegenbleibende Effekte | Hülsen, Trümmer, Scherben, Einschusslöcher und Blutflecken lassen sich einzeln abschalten, dann sind sie nur einige Sekunden zu sehen. Löcher in Wänden und Risse im Glas bleiben | Jeder stellt es für seinen Bildschirm ein. Was das Spiel verändert, muss für alle gleich sein. |
| Durch Holz schießen | Kisten sind hohl, die Kugel verliert Schaden an zwei Brettern | Eine Kiste ist Sichtschutz, aber keine sichere Deckung. |
| Schritte | Aufnahmen echter Stiefel, je Boden eigene, unabhängig von den Einschüssen (`steps` neben `surface`) | Pflaster, Asphalt und Kies brechen gleich, klingen aber verschieden. |
| Kill-Cam: Schusswinkel | Eine farbige Linie zeigt den Weg der tödlichen Kugel, daneben steht aus Sicht des Opfers von oben, woher sie kam. Nur bei Kugeln, Bolzen und Wurfmessern, nicht bei Nahkampf, Explosionen und Feuer | Durch die Augen des Schützen allein sieht man den Winkel nicht. Alles wird aus dem Ausschnitt berechnet, der Server schickt nichts Neues. |
| Kill-Cam: Entfernung und Restleben | Beides steht im Ausschnitt vom Server und gilt für den Moment des Schusses | Man sieht, wie knapp es war, und erfährt nichts über das Leben danach. |
| Flagge: langer Gleichstand | Fällt 150 Sekunden kein Punkt, verteidigt kein Bot mehr, bis der nächste fällt | Seltener Unentschieden: in je 44 Bot-Spielen 5 statt 13. Mehr Punkte je Spiel fallen dadurch nicht. |
| Schild: Klang | Vier Aufnahmen von schwerem Metall, tiefer gespielt als Blech | Man hört, dass der Schild gehalten hat, und verwechselt es nicht mit einem Treffer. |

## Phase 15: Version 0.13.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Capture the Flag: Stellen | Zonen `flag_1` und `flag_2`, sonst die Seiten der Teams, sonst die beiden Enden der Map | Läuft auf jeder Map, auch auf denen aus Mods. |
| Capture the Flag: Träger | Alle sehen, wo er ist | Sonst versteckt er sich, und die anderen suchen nur noch. |
| Capture the Flag: Neustart | 7 Sekunden als Standard dieses Modus | Sofort neue Verteidiger lassen niemanden durch. Mit 5 Sekunden endete jedes dritte Spiel von Bots 0:0, mit 7 eins von zwanzig. Der Host kann es ändern. |
| Capture the Flag: Bots | Sie sammeln sich und greifen als Gruppe an, zwei holen die Flagge | Einzeln kamen sie nacheinander an und starben nacheinander. |
| Effekte auf Spieler | Die Werte gehören zum Zustand, den der Server in jedem Bild schickt | Der Client rechnet Tempo, vertauschte Tasten und Streuung genauso voraus, auch bei schlechter Verbindung. |
| Größe von Spielern | Ändert Figur, Trefferfläche und Augenhöhe, nicht den Platz an Wänden. Augen gehen nie durch eine Decke | Riesen passen durch jede Tür, und niemand steckt nach dem Ende fest. |
| Schwindel | Das Bild dreht sich nur um das Fadenkreuz | Der Schuss geht immer dorthin, wohin man zielt. |
| Zufällige Power-ups | Etwa die Hälfte zeigt ein Fragezeichen, der Server lost erst beim Einsammeln. Gut und schlecht sind gleich wahrscheinlich, lustige Flüche gibt es nur dort | Einen sichtbaren Fluch nimmt niemand freiwillig. |
| Orte der Power-ups | Wer nicht eingesammelt wird, zieht nach 20 bis 45 Sekunden um, außer jemand steht näher als 8 m. Neue kommen zufällig, aber eher dorthin, wo gerade und kurz vorher keins war | Vorher blieben die in ruhigen Ecken das ganze Match liegen, nach 8 Minuten mit Bots je nach Map ein Viertel bis drei Viertel seit über 2 Minuten. |
| Power-ups | Gute und schlechte haben verschiedene Käfige, nicht nur Farben | Auch bei Farbschwäche zu unterscheiden. |
| Verrückte Treffer | Allgemeine Regel mit Voreinstellung statt eigenem Modus | Geht so in jedem Modus, auch mit Flaggen und Runden. |
| Kill-Cam: Wer schneidet | Der Server nimmt auf, schneidet und schickt sie nur dem, der sie sehen darf. Darin steht nur, wen der Schütze ohne Wand dazwischen sehen konnte | Ein veränderter Client kann nichts herausholen, was nicht verschickt wurde. |
| Kill-Cam: Taktik-Modus | Nach dem eigenen Tod aus, am Ende der Runde der letzte Abschuss für alle. Der Host kann sie einschalten | Wer tot ist, sitzt neben Lebenden und könnte die Stellung des Schützen verraten. |
| Kill-Cam: TTT und Prop Hunt | Nur am Ende der Runde, in TTT auch auf Wunsch des Hosts nicht früher | Sie würde Mörder und Verstecke zeigen. |
| Kill-Cam: Zeit | Volle Länge verschiebt den eigenen Neustart, die Überspringen-Taste holt ihn sofort zurück. „Kurz“ passt in die normale Wartezeit | 1,5 s reichen kaum für ein Bild, aber niemand soll warten müssen. |
| Letzter Abschuss | Bis er vorbei ist, kann niemand verletzt werden | Niemand soll sterben, während alle zuschauen. |
| Schild: Platz | Er liegt auf dem Platz der Hauptwaffe | So passt von selbst keine große Waffe dazu, und Kaufen, Fallenlassen und Ausrüstungen gehen wie bei jeder Waffe. |
| Schild: Treffer | Der Server prüft die gedrehte Fläche. Figur, eigene Sicht und Treffer benutzen dieselbe Rechnung | Eine Kugel bleibt genau dort stecken, wo man den Schild sieht. |
| Schild: Nachladen | Der Schild geht zur Seite und schützt nicht, dazu läuft man mit 55 % Tempo. `H` bricht ab und hebt ihn sofort wieder. Bots suchen dafür Deckung | Wunsch des Besitzers: Sonst lädt man hinter dem Schild ohne jedes Risiko nach. |
| Schild: Fenster | Bekommt Risse, bricht aber nie heraus | Schlechtere Sicht ist Nachteil genug, und niemand stirbt durch ein Loch, das er nicht sieht. |
| Schild: Menü | Bei den Maschinengewehren | Die Seite für Nahkampf hat schon alle neun Ziffern. |
| Laden: Aufteilung | Dateien werden im Hintergrund gelesen, der Rest läuft in kleinen Schritten von höchstens etwa 7 ms je Bild | Vorher entstand alles in einem Bild, und der Bildschirm stand dabei mehrere Sekunden still. |
| Laden: Prozent | Zählt nur fertige Dateien, Kästen und Gegenstände. Beim Verbinden läuft statt Prozent ein Licht | Niemand weiß, wann ein Server antwortet. |
| Laden: Bereit | Der Server erfährt erst nach dem Aufbau der Map, dass jemand bereit ist | Niemand steht herum und wird abgeschossen, während er noch lädt. |
| Laden: Map-Modelle | Bleiben nach einem Mapwechsel nicht im Speicher | Jedes braucht samt Bildern viel Grafikspeicher. Beim nächsten Mal liest das Spiel sie im Hintergrund neu. |
| Laden: Esc | Bricht beim Beitreten ab. Beim Mapwechsel öffnet es das Menü | Der Host würde sonst mit einer Taste das Spiel aller beenden. |
| Granaten überall | Freie Waffenwahl: drei je Leben, einstellbar. Shop: kaufen. TTT: Rauch, Blend und Täuschung liegen herum. Nicht in Prop Hunt und Gun Game | Wunsch des Besitzers. Im TTT bleibt die tödliche Granate der Vorteil der Verräter. |
| Granate mit einer Taste | `G`, Fallenlassen liegt auf `J` | `J` ist frei und liegt auf jeder Tastatur gleich. Weit genug weg, um die Waffe nicht aus Versehen zu verlieren. |
| Schwächste Bots | „Alte-Leute-Modus“ hat intern die 5 | 0 bis 4 stehen schon in Einstellungen und Serverdateien und behalten ihre Bedeutung. |
| PR 14 | Aus der älteren Fassung kommen Tempo mit Flagge, versteckte Flagge und Zurückholen nur durch Warten, alles einstellbar. Der zerbrechende Schild nicht | Der Schild hat mit seiner Größe und dem Tempo schon genug Nachteile. |

## Phase 13: Version 0.12.0

| Thema | Entscheidung | Grund |
|---|---|---|
| Stärke der Bots | Wirkt sofort und nicht erst in der nächsten Runde | Vorher behielten Bots im laufenden Spiel ihre alte Stärke. |
| Hardcore-Bots | Eigene Stufe, nicht Teil von „gemischt“ | Sie zielen oft auf den Kopf. Das soll niemand zufällig bekommen. |
| Nur Kopftreffer | Gilt nur für Kugeln | Messer, Granaten und Geschosse bleiben sinnvoll. |
| Taktisches Nachladen | Regel, normal aus. Patronen im weggeworfenen Magazin sind weg, leer dauert das Laden 12 % länger | Gilt nur für Magazine und Gurte. Ein letztes Magazin mit weniger Patronen als in der Waffe bleibt in der Tasche. |
| Granatwerfer | Verschießt auch Blend-, Rauch- und Brandgranaten, Wechsel mit der Feuermodus-Taste | Braucht keine neue Taste und keine eigenen Waffen. |
| Waffenwerte | Öffentliche Tabellen eines bekannten Shooters dienen nur als Orientierung für Verhältnisse | Alle Zahlen sind eigene und werden mit Bots gemessen. |
| Hülsen | Bleiben 60 Sekunden liegen, höchstens 400 | Jeder stellt es für seinen Bildschirm ein. |

## Phase 12

| Thema | Entscheidung | Grund |
|---|---|---|
| King of the Hill: Stellen | Zonen `hill` der Map, sonst sucht das Spiel offene Stellen mit ähnlich langem Weg für beide Seiten. Jede kommt einmal, bevor sich eine wiederholt | Läuft auf jeder Map, auch auf denen aus Mods. |
| King of the Hill: Neustart | Die allgemeine Regel „Zeit bis zum Neustart“ gilt, keine eigene Einstellung | Zwei Regler für dasselbe würden sich widersprechen. |
| Laden oder freie Waffen | Einstellung `shop` eines Modus, der Server sagt den Spielern, was gilt | Ein Modus statt zwei fast gleicher im Menü. |
| Fallen und Geschenke | Als Skript im Grundspiel, Regel von 0 bis 40, Standard aus | Dient zugleich als Beispiel für Mods und stört niemanden, der ernst spielen will. |
| Wechselnde Schwerkraft | Der Server wechselt sie und sagt sie allen an | Alle fallen gleich, und keiner wird überrascht. |
| Niemand verlässt die Map | Der Rand der Map hält die Figur auf, auch hoch in der Luft | Bei wenig Schwerkraft springt man sonst über jede Mauer. |
| Nacht | Der Server entscheidet und sagt es allen. Mond, Helligkeit im Schatten und Lampen sind auf jeder Grafikstufe gleich, das indirekte Licht der hohen Stufe ist nachts aus | Es würde Räume nur bei hoher Grafik schwarz machen. Niemand soll im Dunkeln mehr sehen als andere. |
| Lampen bei Nacht | Aus dem Modell und der Dekoration berechnet, nicht je Map von Hand | Geht mit jeder Map aus Mods, und alle sehen dieselben, ohne dass etwas übertragen wird. |
| Schäden an Wänden | Bleiben 15 Minuten, sind aber nur Bilder und liegende Stücke. Man kann keine Wände durchbrechen | Deckung bleibt für alle gleich, und ein Server mit 32 Spielern muss nichts davon übertragen. |
| Wasser | Ringe und Spritzer berechnet jeder Rechner selbst | Sie haben keinen Einfluss auf das Spiel. |
| Oberflächen | Eigener Shader für Wände und Böden: feine Körnung aus der Nähe, Fugen mit Tiefe (hohe Grafik), Pfützen. Alte Grafikkarten behalten das einfache Material | Die Texturen bleiben klein, und trotzdem wird es aus der Nähe nicht unscharf. |
| Oberflächen aus Fotos | Fotos von Poly Haven (CC0) in 2048 Pixeln als KTX2, auf die Durchschnittsfarbe der berechneten gebracht. Eine Map wählt sie mit `looks`, zuerst die Arena | Wunsch des Besitzers: realistischer. Die Map-Modelle bleiben unverändert und klein, und niemand sieht durch andere Farben mehr oder weniger. Komprimiert brauchen sie im Grafikspeicher nicht mehr als die halb so großen JPG. |
| Fahrzeuge hinter der Grenze | Liste `scenery` in der Map-Datei mit den Modellen aus `vehicles.py`, ohne Kollision | Dieselben Modelle wie auf dem Spielfeld statt einfacher Kästen, und die Map-Dateien bleiben unter 18 MB. Die Scheiben dort bleiben ganz |
| Licht | Kräftigere Sonne, ruhiger Schatten, geglättete Kanten, etwas Schärfe | Wunsch des Besitzers: näher an großen Produktionen. Die Helligkeit in der Bildmitte bleibt, niemand sieht durch die Grafikstufe mehr oder weniger. |
| Hühner | Laufen im Fischerdorf herum und flüchten bei Schüssen im Umkreis von 8 m. Sie halten keine Kugeln auf und sterben nicht. Der Host kann sie abschalten | Sie sollen lebendig wirken, aber keinen Kampf entscheiden. |
| Menüs | Reiter und Regler, die Erklärung steht immer an derselben Stelle. Ziffern gehen weiter | Lesbar für Neue, schnell für Geübte. |
| Erklärungen | Ein Test verlangt sie für jede Regel und jede Einstellung eines Modus | Sonst fehlen sie bei der nächsten neuen Regel. |

## Phase 11: Anzeige und Menüs

| Thema | Entscheidung | Grund |
|---|---|---|
| Gegner auf der kleinen Karte | Nur, wen man selbst gerade im Bild hat, danach 1,5 s an der alten Stelle. Nicht durch Wände, Rauch oder geblendet, keine Verkleideten. Sichtungen anderer werden nicht geteilt | Der Client kennt alle Positionen. Die Karte darf nichts zeigen, was der Spieler nicht weiß. |
| Bild der Map | Aus den Kollisionsquadern berechnet, ohne Dächer | Funktioniert mit jeder Map aus Mods und braucht keine Dateien. |
| Umrisse der Waffen | Fertige Bilder neben den Modellen. Fehlt eins, fotografiert das Spiel das Modell | Alle Bilder sind sofort da, und neue Waffen aus Mods bekommen auch eins. |
| Trefferrichtung | Der Server schickt nur dem Opfer eine Richtung, nicht den Ort. In TTT auch, aber nicht den Namen | Den Schuss selbst sieht und hört ohnehin jeder. |
| Lebende Spieler | Nur in Modi mit Runden, nie in TTT | Die Zahl allein würde dort einen Mord verraten. |
| Freie Kamera | Bei schnellem Neustart immer, in Runden erst, wenn vom eigenen Team niemand mehr lebt, in TTT nie | Alle sitzen im selben Raum. |
| Kaufmenü | Maus sofort sichtbar, Ziffern wie vorher. Klick daneben oder `Alt` gibt die Maus zurück | Wer Ziffern gewohnt ist, verliert nur einen Klick. |
| Menüs von Skripten | Öffnen ohne Maus, `Alt` zeigt sie | Eine Abstimmung mitten im Kampf darf die Sicht nicht wegnehmen. |
| Roter Rand | Schmal, nur einen Moment lang stark | Gegner am Bildrand müssen sichtbar bleiben. |
| Farbschwäche | Eigene Farbpaare, zusätzlich verschiedene Formen für Treffer und Punkte auf der Karte | Farbe allein reicht nicht. |

## Phase 11: Waffen

| Thema | Entscheidung | Grund |
|---|---|---|
| Scharfe Bilder | Doppelte Auflösung nur für die Waffe in der eigenen Hand, im Hintergrund geladen, ab mittlerer Grafik | Für alle 39 Waffen zugleich wären das über 2 GB Grafikspeicher. |
| Beschriftung | Eigenes Zeichen, erfundener Name, Kaliber und Nummer | Keine echten Hersteller. |
| Namen | Ein englischer Name für alle Sprachen | Wunsch des Besitzers. |
| Spielereien mit der Waffe | Nur auf dem eigenen Bildschirm, jeder Schuss bricht sie ab | Sie dürfen nie einen Nachteil bringen. |

## Phase 11: Körper, Klang und Umgebung

| Thema | Entscheidung | Grund |
|---|---|---|
| Leichen | Nur Dekoration auf jedem Rechner. Der Server kennt sie nicht | Kein Verkehr im Netz, niemand bleibt an ihnen hängen. |
| Fallen | Wird aus Ort, Spieler und Schussrichtung berechnet, nicht zufällig | So liegt jede Leiche bei allen fast gleich, ohne dass etwas übertragen wird. |
| Leichen in TTT | Schaltet der Modus mit `"corpses": false` ab, die Figur fällt genau in die Leiche des Skripts | Sonst lägen zwei da, und der Verräter könnte eine nicht wegräumen. |
| Eigener Körper | Eine zweite Figur, die nur Schatten wirft, und eine nur aus Beinen | Kopf und Arme wären vor der Kamera im Weg. |
| Licht auf Händen und Waffe | Eigene Sonne ohne Schatten. Ein Strahl prüft, ob der Spieler im Schatten steht | Sonst fiele der Schatten des eigenen Körpers auf die eigenen Hände. |
| Boden und Wände | Das Material kommt aus dem sichtbaren Modell der Map | Ein Quader der Kollision trägt oft mehrere Beläge. |
| Schüsse | Aus Aufnahmen echter Waffen unter CC0, für jede Waffe des Spiels verändert und gemischt | Berechnete Schüsse klangen im Spieltest seltsam. |
| Nachhall der Schüsse | Der aufgenommene Nachhall beginnt früher als in der Aufnahme | Auf freiem Feld antwortet der Waldrand erst nach 0,14 s. Das klang wie zwei Schüsse. |
| Waffenklänge | Jede Waffe hat eigene Lieblingsfrequenzen, Nachklänge und Echos. `sound_compare.py` misst Unterschiede und Lautstärke | Kaliber und Lauf allein ergaben fast gleiche Töne. |
| Lautstärke | Fremde Schüsse nie lauter als die Datei, dazu ein Begrenzer am Ausgang | Vorher waren nahe Schüsse bis 3 dB zu laut und wurden abgeschnitten. Dann klingt alles gleich. |
| Schreie | Sechs eigene, berechnete Scherze | Bekannte Filmschreie gehören anderen. |
| Detailstufen | Aus dem Modell berechnet, die Engine wechselt erst, wenn der Unterschied kleiner als ein Bildpunkt ist. Nicht für Maps | Kein sichtbarer Wechsel. Verkleidete benutzen dieselben Modelle wie echte Dinge und fallen nicht auf. |

## Phase 10

| Thema | Entscheidung | Grund |
|---|---|---|
| Einstellungen des Servers | Eine einfache `server.json` mit den Namen aus den Spieleinstellungen | Grenzen kommen aus den Prüfungen des Spiels und stehen nur an einer Stelle. |
| Befehle in der Konsole | Laufen im Thread des Servers, zwischen zwei Ticks | Dadurch braucht der Server keine Sperren. |
| `reload config` | Regeln ab der nächsten Runde, Mods und Modus ab dem nächsten Match, Port und Protokoll erst nach einem Neustart | Niemand fliegt mitten im Match heraus. |
| Downloads | Der Release-Ablauf verpackt genau das, was die Tests auf beiden Systemen bestanden hat | Kein zweiter Bauweg, der sich anders verhalten könnte. |
| Release | Der Besitzer veröffentlicht selbst auf der Webseite, der Ablauf hängt die Pakete an. Ein hochgeladenes Tag ergibt nur einen Entwurf | Nichts geht ungeprüft raus. |
| macOS | Pausiert, ohne Tests und ohne Paket | Wunsch des Besitzers. Der Code bleibt dafür geeignet. |
| Rückstoß | Steckt ganz in den Regeln (`Recoil.cs`), die Kamera zeigt nur den Zustand | Fadenkreuz, Server und Client stimmen immer überein. Die Waffe selbst darf dazu frei wackeln. |
| Zufall im Rückstoß | Klein und aus der Nummer der Eingabe berechnet | Das Muster bleibt lernbar, wirkt aber nicht mehr mechanisch. |
| Bewegungen der eigenen Waffe | Berechnet statt als Clips, bewegliche Teile sind benannte Knoten | Jede Waffe aus einer Mod funktioniert ohne Zusatzarbeit. |
| Hülsen und Magazine | Nur auf dem eigenen Rechner, höchstens 60 und 6 | Kein Netzverkehr, keine Wirkung auf das Spiel. |
| Schalldämpfer | Jetzt mit schwachem Glimmen an der Mündung | Ganz ohne wirkte der Schuss wie ein Fehler. |
| Zielen ohne Zielfernrohr | Alle Schusswaffen außer Doppelpistolen und Buffalo X9 | Die beiden hält niemand vor das Auge. |
| Feuermodus | Gehört zur Waffe und bleibt beim Fallenlassen erhalten, Taste `V` | `X` gehört schon dem Funk. |
| Tasten | Gespeichert werden nur geänderte, doppelte tauschen den Platz, `Esc` bleibt immer das Menü | Nichts geht verloren, und neue Voreinstellungen erreichen alle anderen. |
| Zurücksetzen | Geht über dieselben Einträge, die auf den Seiten stehen | Was keinen Eintrag mit Voreinstellung hat, etwa Name, Ausrüstungen oder erlaubte Mods, kann nie verloren gehen. |
| Installer | Nur für Windows und nur für den angemeldeten Benutzer | Kommt ohne Administratorrechte aus. |
| Server-Paket | Eine einzelne Datei ohne .NET-Installation, `mods` liegt daneben | Kopieren und starten. |
| Linux | `.tar.gz` statt Zip | Zip verliert oft das Recht zum Ausführen. |
| Signatur | Keine, dafür Prüfsummen und ehrliche Hinweise | Signaturen kosten jedes Jahr Geld. |
| Mod-Anleitung | Ein Test vergleicht sie mit dem Code | Neue Funktionen und Ereignisse können nicht vergessen werden. |

## Phase 9

| Thema | Entscheidung | Grund |
|---|---|---|
| Besondere Waffen | Sechs neue Felder in den Waffendaten (Geschoss, Brennen, Anlaufzeit, Aussehen, Spaßwaffe, haftende Granate) statt Sonderfällen im Code | Jede Mod kann damit eigene bauen. |
| Neue Klasse `special` | Teilt sich die Ziffer 7 mit dem Nahkampf | Die Ziffern der anderen Klassen bleiben, wie sie sind. |
| Elektroschocker | Belegt den Platz der Pistole | Einen eigenen Platz bräuchte sonst keine andere Waffe. |
| Schalldämpfer | Kein Mündungsfeuer, keine Schussspur, kaum zu hören | So bleibt der Schütze wirklich verborgen. |
| Gesperrt im Taktik-Modus | Armbrust, Granatwerfer und Flammenwerfer, vom Host freischaltbar | Steht so im Bauauftrag. |
| Spaßwaffen | Eigene Mod `mods/fun`, ab Werk aus. Der Host schaltet sie unter „Mods“ ein. In Gun Game kommen sie kurz vor dem Ende | Wer eine ernste Runde will, sieht sie nie. Im Taktik-Modus sind sie fest gesperrt. |
| Gun Game | Bleibt bei 20 Waffen, alle 39 als Einstellung | Mit 39 dauert ein Match doppelt so lange. |
| Geschosse | Fliegen nur auf dem Server, ohne Zurückrechnen der Zeit | Bei sichtbarer Flugzeit zielt man ohnehin vor. |
| Bots | Benutzen keine Armbrust und keinen Granatwerfer | Sie zielen nicht vor. |
| Zerstörbare Deko | Hält weder Spieler noch Kugeln auf | Wäre nur die echte Deko fest, würde Dagegenlaufen die Versteckten in Prop Hunt verraten. Und der Client muss beim Vorausberechnen nicht wissen, was schon kaputt ist. |
| Deko in der Ferne | Keine eigenen einfacheren Modelle | Sie würden Echte von Verkleideten unterscheiden. Seit Phase 11 gibt es berechnete Stufen, für beide dieselben. |
| Deko im Netz | Übertragen werden nur Nummern | Die Liste steht schon in der Map. |
| Waffenklänge | Berechnet statt aufgenommen, drei Fassungen je Schuss, eigene für die Ferne. Seit Phase 11 aus Aufnahmen | Echte Aufnahmen kann eine Mod ohne Code ersetzen. |
| Himmel | Eigener Shader mit Wolken, die stillstehen | Bewegte Wolken würden die Spiegelungen in jedem Bild neu berechnen. |
| Grafik der Map | Farbe, Schmutz und Schatten stecken in den Ecken des Modells | So reichen wenige Materialien. Ein Test vergleicht Modell und Kollision. |
| Neue Maps | Freibad, Karawanserei und Fischerdorf haben eigene Grundrisse und eigene Namen | Maps anderer Spiele gehören deren Herstellern, auch als Nachbau. Nur die Stimmung darf an bekannte LAN-Maps erinnern. |
| Licht | Steht als `light` in der Map-Datei, mit Grenzen für Helligkeit und Dunst | Jede Map bekommt ihre Tageszeit, und keine kann so dunkel oder neblig sein, dass man niemanden sieht. |
| Wasser | Nur Aussehen, ohne Kollision und ohne Schwimmen | Client und Server müssen dafür nichts Neues berechnen. |
| Figuren | Der Server legt die Figur nach der Seite fest: Angreifer sind Terroristen, Verteidiger die Anti-Terror-Einheit | Beim Seitenwechsel wechselt die Kleidung mit. Teams erkennt man an Tuch und Armbinde. |
| Figuren in TTT und Prop Hunt | Alle sehen gleich aus | Kleidung würde die Rolle verraten. |
| Infektion: Rollen | Zwei Teams im Kern, aber das Skript verteilt sie. Keine Teamwahl, kein Ausgleich | Sonst würde der Ausgleich Zombies zu Überlebenden machen. |
| Infektion: erste Zombies | Einer je sechs Spieler, mit 250 statt 150 Leben. Gegen höchstens zwei Überlebende 150. Wer noch nicht dran war, wird zuerst gelost | Ausprobiert mit 2 bis 32 Bots auf allen Maps: So dauern Runden meist eine halbe bis gut zwei Minuten. |
| Infektion: Verwandlung | Der Getroffene steht nach 3 s dort auf, wo er fiel | Die Gefahr kommt aus der eigenen Gruppe. |
| Infektion: Beitritt in der Runde | Als Zombie | Niemand muss warten, und keiner überlebt nur, weil er spät kam. |
| Infektion: Granaten | Überlebende wie sonst drei, Zombies keine | Wunsch „Granaten überall“, aber Zombies sollen nahe heran müssen. |
| Statistik | Zählt der Server, sichtbar für den Host unter `Esc` → „Waffenstatistik“. Werte aus Bot-Duellen stehen in [WAFFEN.md](WAFFEN.md) | Grundlage, um Preise und Schaden nach echten Runden anzupassen. |

## Phase 8

| Thema | Entscheidung | Grund |
|---|---|---|
| Verteilung zwischen Clients | Eigene Umsetzung statt einer fertigen Bibliothek wie MonoTorrent | BitTorrent kennt keine Anmeldung: Jeder im Netz könnte mitladen. Dazu kämen Torrent-Dateien, Tracker und ein zweiter Port. Gebraucht werden nur Blöcke, Prüfsummen und ein Verteiler, der ohnehin schon alle Spieler kennt. Außerdem waren beim Bauen keine fremden Pakete erreichbar. |
| Wer lädt wo? | Der Host entscheidet für jeden Block | Er weiß, wer was schon hat. So geht jeder Block nur einmal vom Host aus, ohne dass Clients miteinander verhandeln müssen. |
| Ausfälle | Nach 2 s ohne Fortschritt springt der Host selbst ein, unzuverlässige Quellen werden gemieden | Beitreten klappt auch, wenn eine Firewall alle Clients voneinander trennt. |
| Prüfung | Jeder Block einzeln mit SHA-256, danach die ganze Datei | Ein kaputter Block fällt sofort auf und wird neu geholt, nicht erst nach 200 MB. |
| Weitergeben im Spiel | Höchstens 1 MB/s, abschaltbar | Der Ping soll nicht leiden. |
| Wechsel der Mods | Der Server startet auf demselben Port neu, alle treten von selbst wieder bei | Ein halb gewechselter Zustand ist damit unmöglich. Der Punktestand beginnt ohnehin mit jedem Match neu. |
| Warten nach dem Wechsel | Höchstens 60 s, einstellbar | Ein langsamer Rechner soll nicht alle aufhalten. Wer später fertig wird, steigt ein. |
| Erlaubnis für C# | Gilt für die Prüfsumme der Datei, nicht für den Namen | Eine ausgetauschte DLL läuft nie ungefragt. Geprüft werden genau die Bytes, die danach laufen. |
| Eigener Ordner für C# | `csharp_mods`, im normalen Ordner ein Fehler | Niemand schaltet Programmcode versehentlich ein. |
| Kein Schutzkäfig für C# | Klare Warnung statt Versprechen | .NET kann Code nicht sicher einsperren. |
| Prüfsummen zwischen Host und Clients | Kommen vom Host und sind nicht signiert | Sie schützen vor Übertragungsfehlern und vor falschen Blöcken anderer Spieler, nicht vor einem bösartigen Host. Dessen Mods können aber nur Daten und Lua auf seinem eigenen Server sein. |

### Bewusst noch nicht enthalten

- Ein C#-Beispiel für die Client-Seite: Die Schnittstelle ist da, aber was unter `Scene` liegt, ändert sich noch.

## Phase 7

| Thema | Entscheidung | Grund |
|---|---|---|
| TTT und Prop Hunt | Zwei Lua-Skripte. Der Server hat nur allgemeine neue Bausteine bekommen | Jede Mod kann Rollen, Leichen, Läden und Verkleidungen genauso bauen. |
| Rollen | Bleiben im Skript auf dem Server. Jeder bekommt nur die eigene, Verräter dazu die Namen der anderen Verräter | Was nicht verschickt wird, kann niemand auslesen. Tests prüfen das. |
| Kills in TTT | `"secret": true`: Treffer sieht nur, wer schießt, das Opfer erfährt nicht, von wem. Punkte erst am Ende | Sonst verrät die Meldung den Verräter. |
| Rolle anzeigen | Nur solange `T` gedrückt ist, als einfacher Text ohne Farbe | Alle sitzen im selben Raum. |
| Läden | Je drei bis vier Dinge als Textmenü | Reicht für den Anfang, leicht zu erweitern. |
| Waffen und Gegenstände | Werden zufällig auf erreichbare Stellen verteilt | Funktioniert auf jeder Map, auch auf denen aus Mods. |
| Gegenstände in Prop Hunt | Zwölf eigene Modelle. Man kann durch sie hindurchlaufen, durch Versteckte auch | Wären nur die echten fest, würde Dagegenlaufen jeden verraten. |
| Größe der Versteckten | Treffer zählen nach der Größe des Gegenstands, die Bewegung bleibt wie bei einer Person | Sonst könnten Versteckte in Lücken verschwinden, in die niemand folgen kann. |
| Verkleidung im Netzwerk | Alle Clients wissen, wer welcher Gegenstand ist, weil sie ihn zeichnen müssen | Ein manipulierter Client könnte das anzeigen. Im LAN unter Freunden vertretbar. |
| Bots | In beiden Modi nicht möglich | Steht so im Bauauftrag. |
| Zuverlässige Nachrichten | Bis zu sechs Pakete je Tick statt eines je Antwort | 90 Gegenstände zu Rundenbeginn brauchten vorher fast eine Sekunde. |
| Zeitlimit für Skripte | Arbeit des Spiels zählt nicht mit | Auf langsamen Rechnern brach sonst der Rundenstart ab. |

### Bewusst noch nicht enthalten

- Karma und weitere Gegenstände für TTT, Suchhilfen für Sucher: nach Rückmeldung aus echten Runden.
- Drehung eines Versteckten festhalten: ebenfalls nach Rückmeldung.

## Phase 6

| Thema | Entscheidung | Grund |
|---|---|---|
| Gun Game | Ein Lua-Skript, kein Code im Server | Genau das verlangt die Abnahme. Andere Modi lassen sich davon ableiten. |
| Fortschritt | Die Zahl der Kills ist der Fortschritt | Punktestand, Ziel und Wiederbeitritt funktionieren ohne eigene Verwaltung. |
| Reihenfolge | Pistolen, Maschinenpistolen, Schrotflinten, Gewehre, Maschinengewehre, Präzisionsgewehre, Machete, Messer | Erst leicht, dann schwer. Rückwärts und zufällig als Einstellung, das Messer bleibt immer am Ende. |
| Messer | Der Kill bringt den Angreifer weiter und wirft das Opfer eine Waffe zurück | Wie im Bauauftrag. Abschaltbar. Die Machete stuft niemanden zurück. |
| Gesperrte Waffen | Werden übersprungen | Sonst käme niemand an ihnen vorbei. |
| Später dazukommen | Start beim Stand des Letzten | Sonst wäre ein Match für Nachzügler schon verloren. |
| Team | Jeder hat seine eigene Reihe, das Team steht so gut wie sein bester Spieler | Einfach zu verstehen, niemand bremst die anderen. |
| Feuerstoß | Zwei neue Felder in den Waffendaten | Jede Waffe aus einer Mod kann das nutzen. |
| Machete | Ersetzt das Messer, sperrbar | Das Messer selbst hat jeder und bleibt erlaubt. |
| Haltung der Arme | Berechnung startet aus gebeugten Armen, eigene Haltung für kurze Waffen | Vorher lagen die Hände bis zu 20 cm neben dem Griff. |
| Doppelpistolen | Ein Modell mit beiden Pistolen, eigene Armhaltung, das Mündungsfeuer wechselt | Für die Regeln ist es eine normale Waffe. |

### Bewusst noch nicht enthalten

- Die übrigen 19 der 39 Waffen und die Spaßwaffen: Phase 9.
- Eigene Töne je Waffe: Weiter berechnete Platzhalter, siehe `ASSETLISTE.md`.

## Phase 5

| Thema | Entscheidung | Grund |
|---|---|---|
| Bots | Laufen auf dem Server und geben dieselben Eingaben wie Spieler | Gleiche Regeln für alle. Sie sehen nur, was im Blickfeld liegt, nicht durch Wände und nicht durch Rauch. |
| Wege | Raster von 50 cm, beim Laden aus den Kollisionsquadern berechnet, Suche mit A* | Funktioniert mit jeder Map aus Mods ohne Vorarbeit. Dauert auf der großen Map unter 0,1 s. |
| Verhalten im Modus | Der Modus gibt Bots Ziele (`player:go_to`), der Kern kennt keine Ladung | Eigene Modi können Bots genauso steuern. |
| Regeln | Allgemeine Regeln in `CommonRules`, Regeln eines Modus in seiner JSON-Datei, beide im selben Format | Menü, Dateien und Prüfung entstehen aus einer einzigen Liste. |
| Änderungen im Spiel | Gelten ab der nächsten Runde, im Deathmatch ab dem nächsten Match | Mitten in der Runde wäre es unfair. |
| Mapwechsel | Ohne neues Verbinden, alle Maps der aktiven Mods sind schon bei allen | Kein Warten zwischen zwei Matches. |
| Abstimmungen | Als Lua-Skript im Grundspiel, mehr als die Hälfte muss zustimmen | Bots zählen nicht mit. |

### Bewusst noch nicht enthalten

- Preise einzelner Waffen im Menü: geht über eine kleine Mod mit `"change"`.
- Feste Teamverteilung für Bots: Sie gleichen die Teams aus.

## Phase 4

| Thema | Entscheidung | Grund |
|---|---|---|
| Taktik-Modus | Komplett in `tactical.lua`, der Kern kennt nur Phasen, Geld, Laden, Zonen, Gegenstände und Objekte | Vorgabe des Bauauftrags. Andere Modi können dieselben Bausteine nutzen. |
| Einstellungen | Ein Modus nennt seine Zahlen mit Standard, Minimum und Maximum einmal in JSON | Menü, dedizierter Server und Skript nutzen dieselbe Definition. Phase 5 baut darauf auf. |
| Granaten | Waffen in Platz 4 bis 7, der Server berechnet den Flug | Werfen, Tragen und Kaufen laufen über denselben Weg wie bei Waffen. |
| Rauch | Viele weiche Bilder statt echtem Nebel | Auf jeder Grafikstufe gleich dicht, niemand kann durch niedrige Einstellungen hindurchsehen. |
| Blenden | Der Server berechnet Stärke aus Entfernung, Sicht und Blickrichtung | Ein Client kann das nicht umgehen, höchstens die Anzeige abschalten. |
| Munition | Wird zu Beginn jeder Runde aufgefüllt | Weniger Menüarbeit, Munition kostet nichts. |
| Kaufen für andere | Waffe kaufen und mit `G` fallen lassen | Kein eigenes Menü nötig. |
| Waffe der Toten | Nur die beste Waffe fällt | Sonst liegt schnell alles voll. |
| Wiederbeitritt | Zufallszahl je Installation, der Server merkt sich 10 Minuten Geld und Punkte | Kein Konto nötig. |
| Gleichstand 8:8 | Die nächste Runde entscheidet | Es gewinnt, wer zuerst 9 hat. |

### Bewusst noch nicht enthalten

- Ladung absichtlich fallen lassen: Bisher fällt sie nur beim Tod oder Verlassen.
- Bewegliche Teile und eigene Geräusche in Maps: bei Bedarf mit späteren Maps.

## Phase 3

| Thema | Entscheidung | Grund |
|---|---|---|
| Lua | Eigener kleiner Interpreter statt MoonSharp (**Abweichung vom Bauauftrag**) | MoonSharp kann Endlosschleifen in Rückrufen, riesige Texte und tiefe Verschachtelung nicht sicher begrenzen. Der eigene zählt jeden Schritt und jedes Byte. Er liefert dieselben Ausgaben wie das originale Lua 5.2 (Vergleichstest in `LuaTests`). |
| Skripte | Laufen nur auf dem Server, `.lua` wird nicht verteilt | So führt kein Mitspieler je fremden Code aus. Anzeige, Töne, Menüs und Objekte steuert der Server über Nachrichten. |
| Bewegung durch Mods | Als Werte im Spielerzustand (Tempo, Schwerkraft, Sprung, Luftsprünge) | Der Client kann sie vorhersagen, deshalb fühlt sich ein Doppelsprung sofort an. |
| Kollision | Weiterhin Quader, das Modell der Map wird nur gezeichnet | Server und Client rechnen exakt gleich, auch ohne Godot. Schrägen und Rundungen fehlen dadurch noch. |
| Verteilung | TCP auf demselben Port wie das Spiel, Dateien nach SHA-256 | Das Betriebssystem übernimmt Reihenfolge und Wiederholung. Nur Spieler mit gültiger Sitzung bekommen Dateien, nur die der aktiven Mods. |
| Zuverlässige Nachrichten | Kleiner eigener Strom über UDP | Für seltene Ereignisse wie Menüs und Objekte. Ein zweiter Kanal wäre dafür zu viel. |
| Prüfung empfangener Dateien | Endungen, Pfade, Größen, Prüfsummen, dazu ein Blick in Modelle und Bilder | Modelle dürfen nicht auf andere Dateien verweisen, Bilder nicht den Speicher füllen. |
| Texturen | Bis 1024 Pixel als JPG, größer als KTX2 | Ein exportiertes Godot-Spiel kann nicht selbst komprimieren (`etcpak`, `betsy` und `cvtt` gibt es nur im Editor), aber KTX2 mit Basis Universal lesen. Bilder ohne Verkleinerungsstufen bekommen sie beim Laden. |
| Licht in Maps | Live berechnet: Sonne, Himmel, Umgebungsschatten, auf „Hoch“ zusätzlich SDFGI | Maps aus Mods sehen ohne Vorberechnen im Editor richtig aus. |
| Eigene Modelle | Mit Blender-Skripten erzeugt (`tools/assets`) | Nachvollziehbar, CC0, jederzeit änderbar. |
| macOS | Die Mods liegen in der App, danach wird sie neu signiert | Neben der App würden sie nicht gefunden, wenn macOS sie an einen anderen Ort verschiebt. |

### Bewusst noch nicht enthalten

- Verteilung zwischen Clients, begrenzte Bandbreite, Aufräumen des Caches, Wechsel der Mods zwischen zwei Matches: Phase 8. Fertige Dateien bleiben nach einem Abbruch schon jetzt erhalten.
- Fremde Skins ausblenden und Skins als Host abschalten: Phase 5 mit den Servereinstellungen.
- Bewegliche Teile in Maps, eigene Geräusche und Lichter je Map: Phase 4 mit der Taktik-Map.
- Inventar und Geld in Lua: Phase 4.
- Detailstufen für entfernte Modelle: Phase 9 mit der endgültigen Grafik.

## Phase 2

| Thema | Entscheidung | Grund |
|---|---|---|
| Waffen | Reine Daten in `src/Core/Data/weapons.json` | Neue Waffen brauchen keinen Code. In Phase 3 wandert die Datei in die Grundspiel-Mod. |
| Waffennamen | Erfundene Namen (Kestrel R5, Beaver 12 usw.) | Keine echten Hersteller. Leicht änderbar über die Loca-Dateien. |
| Rückstoß | Festes Muster, die Ansicht steigt mit | Das Fadenkreuz zeigt immer, wohin der nächste Schuss geht. |
| Streuung | Zufall aus der Eingabenummer, auf Server und Client gleich | Die eigene Schussspur stimmt sofort. Ein manipulierter Client könnte die Streuung vorhersagen, im LAN ist das vertretbar. |
| Durchschlag | Kugeln gehen durch dünne Deckung und verlieren dabei Schaden | Teil der Waffenwerte im Bauauftrag. |
| Waffenwahl | Menü mit `B`, dieselben Ziffern wie später im Kaufmenü | Spieler können die Ziffern schon jetzt lernen. Leere Plätze sind grau. |
| Teamwechsel | Nur in das kleinere Team | Hält die Teams ausgeglichen. |
| Gegnernamen | Werden nicht angezeigt, nur die der eigenen Leute | Namen würden Verstecke verraten. |
| Ton | Beim Start berechnete Platzhalter | Echte Aufnahmen fehlen noch, siehe `ASSETLISTE.md`. |
| Screenshots | CI legt sie im Zweig `ci-screenshots` ab, immer nur den neuesten Stand | Ansehen ohne Download. |

### Bewusst noch nicht enthalten

- Rüstung und Helm: Phase 4, zusammen mit dem Kaufen.
- Zuschauen nach dem Tod: Im Deathmatch geht es nach 1,5 s weiter. Kommt mit dem Taktik-Modus.
- Mapwechsel und Abstimmung: Phase 5 mit den Servereinstellungen.
- Funksprüche: Phase 4.

## Phase 1

| Thema | Entscheidung | Grund |
|---|---|---|
| Netzcode | Eigene Umsetzung in C#, nicht netfox | netfox ist in GDScript geschrieben und an Godot gebunden, die C#-Anbindung ist experimentell. Der Server soll ohne Godot laufen. |
| Transport | Einfaches UDP statt ENet (**Abweichung vom Bauauftrag**) | Das ENet von Godot gibt es nur zusammen mit der Engine. Bisher wird nur wenig gebraucht: Anmelden mit Wiederholung, Eingaben und Snapshots. Der Transport steckt hinter `IDatagramSocket` und ist austauschbar. Für große zuverlässige Übertragungen (Mods) wird in Phase 3 neu entschieden. |
| Server | Eigener Thread im Spiel des Hosts, gleicher Code im dedizierten Server | Ein Ruckler beim Host bremst die anderen nicht. |
| Bewegung | Eigene Kollision mit Quadern statt Godot-Physik | Server und Client müssen dasselbe rechnen, auch ohne Godot. Wird für glTF-Maps in Phase 3 erweitert. |
| Treffer | Der Server setzt die anderen höchstens 250 ms zurück | Getroffen wird, was der Schütze sieht. Das Limit verhindert Treffer weit in der Vergangenheit. |
| Passwort | Wird nie übertragen, nur ein Nachweis mit Zufallswert (HMAC-SHA256) | Im LAN kann jeder mitlesen. |
| LAN-Schutz | Loopback und Subnetze der eigenen Netzwerkkarten, nur IPv4 | Netze größer als /8 gelten als Fehlkonfiguration und werden ignoriert. |
| VPN | Ein VPN mit eigener Netzwerkkarte zählt als lokales Netz | Lässt sich technisch nicht sicher vom LAN unterscheiden und ist oft gewünscht. |
| Tests | Eigener kleiner Testläufer | Keine externen Pakete nötig. |
| Ping-Anzeige | Enthält Wartezeiten bis zum nächsten Bild und Server-Tick | Sie liegt dadurch einige Millisekunden über dem reinen Netzwerk-Ping. |
| .NET | .NET 10 | Vorgabe von Godot 4.8. |

### Bewusst noch nicht enthalten

- Wiederbeitritt mit gleichem Punktestand: kommt mit Geld und Runden in Phase 4.
- Modus, Maps, Bots, Startgeld und Mods auf der Hosten-Seite: kommen mit den jeweiligen Phasen.
- „Nur Änderungen senden“: Bei 32 Spielern fallen rund 1 MB/s an, das ist im LAN unkritisch. Wird vor dem Test mit 64 Spielern nachgeholt.
- Ton.
