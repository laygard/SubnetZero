# Spielanleitung

SubnetZero läuft nur im lokalen Netzwerk. Du brauchst kein Konto und zum Spielen kein Internet.

Fertige Pakete gibt es für Windows und Linux. macOS pausiert vorerst.

**Kurz:** Herunterladen, entpacken, starten. `1` sucht Spiele, `2` erstellt eins. Fertig.

## 1. Herunterladen

Auf der Seite [Releases](https://github.com/laygard/SubnetZero/releases) das Paket für dein System nehmen:

| System | Datei |
|---|---|
| Windows, zum Installieren | `SubnetZero-…-windows-setup.exe` |
| Windows, ohne Installation (USB-Stick) | `SubnetZero-…-windows.zip` |
| Linux (x86_64) | `SubnetZero-…-linux.tar.gz` |

**Alle brauchen dieselbe Version.** Auf einer LAN-Party reicht ein Download: Datei auf einen USB-Stick kopieren und herumgeben.

## 2. Starten

Beim Installer für Windows reicht ein Doppelklick, er braucht keine Administratorrechte. Bei den anderen Paketen zuerst alles entpacken, nicht direkt aus der Zip-Datei starten. Unter Windows und Linux muss der Ordner `mods` neben dem Programm bleiben.

Das Spiel ist **nicht signiert**, denn solche Zertifikate kosten jedes Jahr Geld. Windows kann deshalb nicht prüfen, von wem es stammt, und warnt beim ersten Start. Lade es nur von der Seite oben. Der Quelltext ist offen, und mit der [Prüfsumme](#prüfsumme-vergleichen) kannst du nachsehen, ob die Datei unverändert ist.

### Windows

1. `…-setup.exe` starten. Oder die Zip-Datei mit der rechten Maustaste anklicken und „Alle extrahieren“ wählen.
2. SubnetZero über das Startmenü oder `SubnetZero.exe` starten.
3. Bei „Der Computer wurde durch Windows geschützt“: **Weitere Informationen**, dann **Trotzdem ausführen**.
4. Fragt die Firewall, **private Netzwerke** erlauben.

Auf manchen Rechnern mit Windows 11 blockiert stattdessen **Smart App Control**. Dort gibt es keinen solchen Knopf und keine Ausnahme für einzelne Programme. Das Spiel läuft dann nur, wenn dieser Schutz für den ganzen Rechner aus ist. Wir raten davon ab, ihn nur für ein Spiel auszuschalten.

### Linux

```sh
tar -xzf SubnetZero-*-linux.tar.gz
cd SubnetZero-*-linux
./SubnetZero.x86_64
```

## 3. Beitreten

Jedes Menü bedienst du mit der Maus oder mit Pfeiltasten und `Enter`, `Esc` geht zurück. Die Zifferntasten wählen die Einträge von oben nach unten, auch wenn sie nicht davorstehen.

1. **Spiel suchen (LAN)**. Server erscheinen nach höchstens zwei Sekunden.
2. Einen Server mit der Maus oder den Pfeilen auswählen. Rechts steht, was dich dort erwartet: Map, Modus, Bots, Power-ups und die anderen Einstellungen. Was der Host geändert hat, ist farbig. Dasselbe siehst du noch einmal, während die Map lädt.
3. Den Server anklicken oder `Enter` drücken.
4. Fehlende Mods lädt das Spiel automatisch vom Host. Ist alles geladen, bleiben die Infos stehen, bis du **OK** drückst.
5. In Modi mit Teams wählst du danach **Terror**, **Anti-Terror** oder **Automatisch**. Ein Team mit mehr Spielern ist gesperrt, solange die Teams ausgeglichen werden und dort kein Bot Platz machen kann. Bis zur Wahl kann dich niemand treffen, das Spiel der anderen läuft weiter.

Deinen Namen änderst du unter **Optionen**.

## 4. Hosten

1. **Spiel erstellen**.
2. Aussuchen, womit du anfängst: **Zuerst den Modus**, **Zuerst die Map** oder **Wie zuletzt**. Oben siehst du die vier Schritte Modus, Map, Einstellungen und Modifikatoren, fertige kannst du wieder anklicken. Was nicht zusammenpasst, ist grau: Taktik geht nur auf Maps mit den Zielen A und B. Beim ersten Mal ist „Wie zuletzt“ ein Deathmatch, in dem Bots die freien Plätze bis acht Spieler füllen.
   Unter **Einstellungen** steht nur, was zum Modus gehört, dazu Bots, Passwort und was es nur auf dieser Map gibt, zum Beispiel steigendes Wasser im Pegelturm oder den Alarm im U-Boot. **Gleich starten** überspringt den letzten Schritt. Dort, unter **Modifikatoren**, liegt alles für den Spaß: Power-ups, Fallen, endlos Munition, nie nachladen oder nur eine Patrone pro Magazin, verrückte Treffer, Spaßwaffen, der Watcher Modus und andere Schwerkraft. Im **Watcher Modus** ärgert der erste Tote die Lebenden: `K` drücken, Opfer und Effekt auswählen. Alles Übrige liegt unter **Alle Regeln**. Mit der Tastatur wählen die Pfeile, `Enter` geht weiter und `Esc` einen Schritt zurück.
3. **Starten**, bei Bedarf die Firewall für private Netzwerke erlauben.

Links am Bildschirm steht deine Adresse, falls jemand sie braucht. Später zeigt `Tab` sie wieder.

- Im Spiel ändert der Host mit `Esc` Regeln, Bots und Mods. Neue Regeln gelten ab der nächsten Runde.
- **Map mit diesen Regeln neu starten** beendet das Match und beginnt auf derselben Map sofort neu.
- Ganz oben unter **Regeln** steht, ob jeder gegen jeden oder in Teams gespielt wird und ob Eigenbeschuss an ist.
- **Teams ausgleichen** ist normal an: Hat ein Team mindestens zwei mehr, wechselt zuerst ein Bot, sonst wer zuletzt kam. Das passiert nur nach dem Tod oder zwischen zwei Runden, und wer wechselt, sieht es groß auf dem Bildschirm. Ausgeschaltet darf jeder in jedes Team.
- Beendet der Host das Spiel, ist es für alle vorbei.
- Für mehr als 32 Spieler oder einen Rechner, der nur hostet, gibt es den [dedizierten Server](SERVER.md).

## Tasten

So liegen die Tasten nach der Installation:

| Taste | Aktion |
|---|---|
| `W` `A` `S` `D` | Laufen |
| `Leertaste` | Springen, nach dem Tod: freie Kamera |
| `Strg` | Ducken |
| `Umschalt` | Leise gehen |
| Linke Maustaste | Schießen, nach dem Tod: nächster Spieler |
| Rechte Maustaste | Zielen über Kimme und Korn oder durch das Zielfernrohr, mit Granate: kurz werfen, nach dem Tod: voriger Spieler |
| `R` | Nachladen |
| `V` | Feuermodus: Dauerfeuer, Feuerstoß, Einzelfeuer (je nach Waffe) |
| `1` `2` `3` | Hauptwaffe, Pistole, Messer |
| `4` | Zuletzt gewählte Granate in die Hand nehmen, noch einmal drücken wechselt |
| `G` | Zuletzt gewählte Granate sofort werfen, egal was in der Hand ist. Danach kommt die Waffe zurück. Mit rechter Maustaste: kurz werfen |
| `H` | Schild heben oder senken. Mit dem Schild in der Hand (`1`) stößt die linke Maustaste Gegner weg. Er hält von vorne alle Kugeln auf, Beine, Seiten und Rücken bleiben offen. Beim Nachladen hängt er an der Seite und du läufst langsamer, `H` bricht das Nachladen ab und hebt ihn wieder |
| Leertaste während der Kill-Cam | Überspringen und sofort weiterspielen |
| Mausrad, `Q` | Nächste Waffe, vorherige Waffe |
| `E` | Benutzen, Waffe aufheben |
| `J` | Waffe fallen lassen (Taktik und TTT, Hügel und Flagge mit Shop) |
| `B` | Waffen wählen oder kaufen, in TTT der Laden für Verräter und Detektiv |
| `F1`, `F2` | Dasselbe wie zuletzt kaufen, Weste und Helm kaufen (Taktik) |
| `F3` bis `F7` | Eine Ausrüstung kaufen, zusammengestellt unter „Ausrüstungen“ im Hauptmenü |
| `F8` | Nur Host: Spiel verwalten (Map, Modus, Spieler, Bots, Regeln, Nachricht) |
| `F` | Spielerei mit der Waffe, jedes Mal eine andere |
| `M` | Team wechseln |
| `Tab` | Punkte |
| `Alt` | Neben einem offenen Menü: Mauszeiger oder Umsehen |
| `Esc` | Menü (lässt sich nicht ändern) |
| `N` | Abstimmung: nächste Map, Neustart, jemanden ausschließen |
| `X`, `C` | Funk ans Team: Befehle, Meldungen |
| `T` | TTT: Rolle anzeigen, Prop Hunt: Geräusch machen |

**Auszeichnungen des Abends:** Unter „Spiel verwalten“ kann der Host am Ende allen zeigen, wer sich am häufigsten selbst getroffen hat, wer am weitesten gelaufen ist und wer Champion des Abends ist. Gezählt wird über alle Matches, auch nach einem Wechsel von Map oder Modus.

Alles außer `Esc` lässt sich unter **Optionen → Tasten** ändern: Eintrag anklicken, dann eine Taste oder Maustaste drücken oder das Mausrad drehen.

- Ist die Taste schon vergeben, tauschen beide Aktionen. Liegt trotzdem etwas doppelt, ist es farbig markiert.
- Was gehalten wird, zum Beispiel Laufen oder Zielen, geht nicht mit dem Mausrad.
- Die Tasten bleiben auf jeder Tastatur an derselben Stelle. Das Spiel zeigt, was bei dir darauf steht, auch in allen Hinweisen.
- Hattest du vor Version 0.13 schon Tasten geändert, bleiben sie so. Lag etwas auf `G` oder `J`, bekommt die neue Aktion eine freie Taste.
- `N`, `X`, `C`, `T` und die Tasten anderer Mods stehen auf derselben Seite, aber erst im laufenden Spiel.

**Zurücksetzen:** Neben jeder geänderten Einstellung und Taste steht ein runder Pfeil, die Rücktaste macht dasselbe. Am Ende jeder Seite steht **Diese Seite zurücksetzen**, unter **Allgemein** auch **Alle Einstellungen zurücksetzen**. Name, Ausrüstungen, Aussehen, Mods und gespeicherte Regeln bleiben erhalten.

## Anzeige

| Wo | Was |
|---|---|
| Oben links | Kleine Karte mit Kompass. Eigene Leute sind Kreise. Gegner erscheinen als Rauten, solange du sie siehst, und noch kurz danach |
| Oben Mitte | Punkte und Zeit, in Modi mit Runden ein Licht je lebendem Spieler |
| Oben rechts | Wer wen womit ausgeschaltet hat |
| Unten links | Leben, Weste und Helm |
| Unten rechts | Waffen und Granaten mit ihrer Taste (das kleine `G` steht an der Granate, die sofort geworfen wird), Munition, Geld |

- **Du wirst getroffen:** Ein roter Bogen zeigt, woher. Oben heißt von vorn, unten von hinten. Der Rand wird kurz rot.
- **Du triffst:** Vier weiße Striche. Mit Kreis war es der Kopf, mit Raute hat eine Weste etwas abgefangen, große rote Striche sind ein Kill.
- **Nach dem Tod** schaust du anderen zu, solange dein Team noch lebt nur den eigenen Leuten. Die Maustasten wechseln den Spieler. Die freie Kamera gibt es, wenn sie niemandem etwas verrät: in Modi mit schnellem Neustart, oder sobald vom eigenen Team niemand mehr lebt. In TTT gibt es sie nie.

Unter **Optionen → Anzeige und Farben** stellst du Größe, Deckkraft, Akzentfarbe, Kontrast, den roten Rand und das Fadenkreuz ein. Dort gibt es auch Farbschemas für Rot-Grün- und Blau-Gelb-Schwäche. Die Vorschau daneben ändert sich sofort.

## Kaufen und Waffen wählen

`B` öffnet das Menü, noch einmal `B` schließt es. Die Ziffern bleiben immer gleich, mit der Maus geht es genauso. Neben der Liste siehst du die Waffe mit ihren Werten und, falls etwas nicht geht, den Grund.

Laufen kannst du dabei weiter. Ein Klick neben das Menü oder `Alt` gibt dir die Sicht mit der Maus zurück, die Ziffern gelten weiter. In Menüs, die von selbst aufgehen, zeigt `Alt` die Maus.

## Modi

| Modus | Worum es geht |
|---|---|
| **Deathmatch**, **Team-Deathmatch** | Wer zuerst genug Kills hat, gewinnt. Waffen frei wählbar mit `B` |
| **Gun Game**, **Team-Gun-Game** | Jeder Kill gibt die nächste Waffe. Der letzte gelingt nur mit dem Messer |
| **Taktik** | Zwei Teams, viele Runden, Geld für Waffen. Angreifer platzieren die Ladung an A oder B, Verteidiger verhindern oder entschärfen sie. Beides mit `E` halten |
| **King of the Hill** | Zwei Teams, ein markierter Kreis. Wer allein darin steht, sammelt Punkte. Stehen beide darin, bekommt niemand etwas. Der Hügel wandert, wohin zeigt das Spiel vorher an |
| **Capture the Flag** | Zwei Teams, jedes hat eine Flagge. Lauf in die gegnerische Flagge und bring sie zu deiner eigenen. Der Träger ist für alle zu sehen und verliert sie beim Tod. Die eigene Flagge kommt durch Berühren oder nach einer Zeit zurück. Einen Punkt gibt es nur, wenn die eigene zu Hause steht (abschaltbar) |
| **Infektion** | Nach 15 Sekunden werden ein paar Spieler zu Zombies, einer je sechs. Zombies haben nur ihre Klauen, sind aber schneller und halten mehr aus. Wer getroffen wird, steht an derselben Stelle als Zombie wieder auf, wer anders stirbt, auch. Der letzte Überlebende gewinnt die Runde und ist am Ende für alle markiert. Schafft es jemand bis zum Ablauf der Zeit, gewinnen alle Überlebenden. Das Match gewinnt, wer die meisten Runden geholt hat. Mit Bots, auf jeder Map |
| **Gemeinsam gegen Bots** | Alle spielen zusammen und halten einen markierten Kreis. Die Bots kommen in Wellen, und jede bringt mehr, zähere und besser bewaffnete Gegner. In der Pause davor zeigt eine Markierung, woher sie kommen. Alle fünf Wellen führt sie ein Anführer mit viel Leben an. Wer fällt, kommt nach 15 Sekunden zurück, solange noch jemand steht. Im Kreis heilst du langsam, wenn dich niemand trifft. Fallt ihr alle oder stehen die Bots zu lange allein im Kreis, kommt dieselbe Welle noch einmal. Nach drei verlorenen Versuchen ist Schluss, nach zehn geschafften Wellen habt ihr gewonnen. Ab einem Spieler, auf jeder Map |
| **1 gegen 1 (Turnier)** | Alle werden in einen Turnierbaum gelost, dann kämpfen immer zwei in einem Ring, die anderen schauen zu. Beide haben dieselbe Waffe, jede Runde eine andere (abschaltbar). Zwei gewonnene Runden bringen dich weiter, im Finale braucht es drei. Der Ring wird gegen Ende kleiner, draußen verlierst du Leben, und nach 20 Sekunden seht ihr beide, wo der andere ist. Ist die Zeit um, gewinnt, wer mehr Leben hat. Geht die Zahl der Spieler nicht auf, haben einige in der ersten Runde ein Freilos, zuerst Bots. Den Baum zeigt das Spiel zwischen den Duellen und solange du `Tab` hältst. Duelle nur unter Bots werden ausgelost, damit niemand warten muss (abschaltbar) |
| **TTT** | Unter den Unschuldigen sind Verräter. Finde heraus, wer es ist. Leichen untersuchst du mit `E`. Ab 3 Spielern, ohne Bots |
| **Prop Hunt** | Ein Team versteckt sich als Gegenstand (mit `E` ansehen und verwandeln), das andere sucht. Ab 2 Spielern, ohne Bots |

### Granaten

Granaten gibt es überall außer in Prop Hunt und Gun Game.

- **Waffen frei wählbar:** Jedes Leben beginnt mit drei Granaten, normalerweise Splitter, Blend und Rauch. Andere wählst du mit `B` unter „Granaten“. Ein Klick nimmt eine dazu, die älteste Wahl fällt dafür weg.
- **Mit Shop** (Taktik, auf Wunsch auch Hügel und Flagge): Du kaufst sie mit `B`.
- **TTT:** Rauch-, Blend- und Täuschgranaten liegen herum, je Spieler eine. Splittergranaten haben nur Verräter aus ihrem Laden.
- **Schießstand:** Sie kommen von selbst nach.

Der Host stellt die Zahl unter **Regeln → Spieler** ein. Bei 0 gibt es nirgends welche. Gesperrte Granaten bleiben gesperrt.

### Steigendes Wasser

Auf der Map **Pegelturm** läuft der Turm eines Stausees voll. Eine Minute lang ist alles trocken, danach steigt das Wasser Ebene für Ebene. 15 Sekunden vor jedem Anstieg heult die Sirene, und rote Lampen zeigen die Treppen. Am Ende ist nur noch das Dach trocken. Dann läuft das Wasser ab, und alles beginnt von vorn. In Modi ohne Rückkehr in der Runde läuft auch das Dach voll, dann bleibt nur die Plattform mit der Winde.

- Bis zum Knie bist du etwas langsamer, bis zur Brust nur noch halb so schnell. In tiefem Wasser schwimmst du: `Leertaste` bringt dich nach oben, `Strg` nach unten.
- Unter Wasser reicht die Luft für 12 Sekunden, ein Balken zeigt sie an. An der Oberfläche füllt sie sich schnell wieder. Ohne Luft verlierst du Leben und ertrinkst nach wenigen Sekunden.
- Wer kurz nach einem Treffer ertrinkt, zählt als Abschuss des Schützen.
- Kisten, Paletten, Stühle und andere leichte Sachen schwimmen und treiben mit dem Wasser nach oben. Was auf einem Tisch steht, fährt mit. Metall, Ton und Säcke bleiben am Boden. Schwimmringe und Bojen findest du auch im Freibad und im Hafen vom Fischerdorf. In Prop Hunt treibt nichts, sonst wüsste jeder, wer echt ist.
- Kugeln verlieren unter Wasser schnell ihre Kraft, und Feuer geht aus. Wer in den Schacht fällt, landet im Wasser weich.
- Der Host kann das Wasser abschalten, sein Tempo ändern und die Luft kürzer oder länger machen.

### Gebäude, in die man gehen kann

- **Kraftwerk:** Leitstand mit Obergeschoss, Maschinenhalle mit Galerie, Kesselhaus
- **Fischerdorf:** Treppenhaus von der Gasse hinauf zum Kirchplatz, Kirche, dazu Wirtshaus, Bäckerei und Bootsschuppen
- **Karawanserei:** Weberei, Lagerhaus, dazu Stall, Teehaus und Töpferei
- **Wadi:** Färberei zwischen Straße und Gasse, dazu Keller und Lager

Offene Türen zeigen dir, wo es hineingeht. Durch die Scheiben kannst du schießen und springen.

### Wände sprengen und durch Holz schießen

- An vielen Stellen brechen Wände und manche Decken durch Explosionen auf: erst Risse und ein Guckloch, dann ein Durchgang. Blech und Holz halten weniger aus als Beton. In der nächsten Runde ist alles wieder ganz. In Prop Hunt bleiben alle Wände stehen.
- Freistehende Kisten, geparkte Fahrzeuge, Sonnenschirme und Bauzäune kippen durch Explosionen um oder fliegen weg. Deine Deckung kann also verschwinden. Wege bleiben immer frei, und in der nächsten Runde steht alles wieder an seinem Platz.
- Fahrzeuge bekommen Dellen und Ruß, und Schüsse in die Reifen machen sie platt. In Prop Hunt bleibt alles fest.
- Kugeln gehen durch Holzkisten und verlieren dabei Schaden. Schwache Waffen bleiben stecken.
- Der Host schaltet das Sprengen unter **Regeln** mit „Zerstörbare Wände“ ab.

### Stärke der Bots

Alte-Leute-Modus, leicht, mittel, schwer, Hardcore oder gemischt. Im „Alte-Leute-Modus“ reagieren die Bots sehr langsam, schießen selten und treffen fast nie. In „gemischt“ kommen Alte-Leute-Modus und Hardcore nicht vor.

## Wenn etwas nicht klappt

### Ich finde den Server nicht

Der Reihe nach prüfen:

1. **Dasselbe Netz?** Alle müssen am selben Router oder Switch hängen, Kabel und WLAN dürfen gemischt sein. Ein Gäste-WLAN trennt die Geräte oft voneinander.
2. **Firewall des Hosts?** Siehe [Firewall und Ports](#firewall-und-ports).
3. **VPN an?** Zum Testen ausschalten, bei allen Beteiligten.
4. **Mac?** Unter Systemeinstellungen → Datenschutz & Sicherheit → Lokales Netzwerk muss SubnetZero eingeschaltet sein.
5. **Von Hand:** `1` Spiel suchen, `1` **IP eingeben**, dann die Adresse, die der Host links am Bildschirm sieht, zum Beispiel `192.168.1.20`. Zeigt er mehrere, nimm die, die wie deine eigene beginnt.

### Der Server ist da, aber …

| Anzeige | Lösung |
|---|---|
| „andere Version“ | Alle brauchen dieselbe Version. Am einfachsten gibt der Host seine Datei weiter |
| „voll“ | Der Host erhöht vor dem Start die Zahl der Spieler |
| „Der Server antwortet nicht“ | Meistens die Firewall des Hosts, siehe unten |
| „Die Mods dieses Servers konnten nicht geladen werden“ | Den Grund darunter lesen, dann „Erneut versuchen“. Bei wenig Platz oder großen Mods helfen die Grenzen unter Optionen → Mods von Servern |
| „braucht eine Mod mit C#-Code“ | Solche Mods überträgt das Spiel nie. Lass sie dir vom Host geben und installiere sie nur, wenn du ihm vertraust |

### Verbindung abgebrochen

Einfach wieder beitreten. Geld und Punkte bleiben eine Weile erhalten. Ruckelt es im WLAN, hilft ein Kabel, vor allem beim Host.

### Kann ich mit Freunden über das Internet spielen?

Nein. Der Server nimmt nur Verbindungen aus dem eigenen Netz an. Eine Portfreigabe im Router ändert daran nichts, bitte keine einrichten.

### Es ruckelt

1. Unter **Optionen → Grafik** die **Hochskalierung** auf „FSR 2.2“ und die Auflösung für FSR auf „Qualität“ stellen. Das Spiel berechnet das Bild dann kleiner und rechnet es wieder hoch. Das läuft auf Karten von AMD, NVIDIA und Intel. Bei „Hoch“ sind es etwa anderthalbmal so viele Bilder pro Sekunde. „Leistung“ ist noch schneller, hat aber sichtbar gröbere Kanten und ist nur für schwache Karten gedacht.
2. Die **Qualität** eine Stufe niedriger wählen. Sie stellt alles darunter auf einmal ein.
3. Oder nur einzelne Dinge abschalten. Am meisten kosten Schatten, indirektes Licht und Kantenglättung, Gras und Oberflächen dagegen fast nichts. Neben jeder Einstellung steht, was sie tut, und der runde Pfeil nimmt sie zurück.
4. Den Treiber der Grafikkarte aktualisieren.

Links im Bild stehen die Bilder pro Sekunde (fps), daran siehst du sofort, was es bringt.

## Firewall und Ports

Nur der Rechner des Hosts muss erreichbar sein:

| Port | Wofür |
|---|---|
| UDP 47770 | Automatische Suche |
| UDP 47771 | Spiel |
| TCP 47771 | Mods übertragen |

Läuft auf dem Rechner schon ein Server, nimmt der nächste 47772 und so weiter, bis höchstens 47790. In diesem Fall gehört der Port zur Adresse: `192.168.1.20:47772`.

- **Windows:** Einstellungen → Netzwerk und Internet → deine Verbindung → **Privates Netzwerk** wählen. In einem öffentlichen Netzwerk blockiert Windows sonst auch ein erlaubtes Spiel. Hast du die Frage der Firewall verneint: im Startmenü „Eine App durch die Windows-Firewall zulassen“ suchen und bei SubnetZero „Privat“ ankreuzen.
- **Linux mit ufw:** `sudo ufw allow 47770:47771/udp` und `sudo ufw allow 47771/tcp`

Mitspieler geben geladene Mods auch untereinander weiter. Erlaubt ihre Firewall das nicht, kommt alles vom Host. Das dauert höchstens etwas länger.

## Eigene Mods und neue Versionen

Mods schaltest du vor dem Hosten unter **Mods** ein, dort steht auch der Ordner für eigene. Alle Mitspieler bekommen sie automatisch. Wie du selbst welche baust, steht in der [Mod-Anleitung](MODS.md).

Eine neue Version entpackst du einfach in einen neuen Ordner. Einstellungen und eigene Mods bleiben erhalten, weil sie in deinem Benutzerordner liegen.

## Prüfsumme vergleichen

Zu jeder Version gibt es die Datei `SHA256SUMS`. Dieser Befehl muss dieselbe Zeichenfolge ausgeben wie dort (Groß- und Kleinschreibung ist egal):

| System | Befehl |
|---|---|
| Windows (PowerShell) | `Get-FileHash SubnetZero-…-windows.zip` |
| Linux | `sha256sum SubnetZero-…-linux.tar.gz` |
