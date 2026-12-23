# Spielanleitung

SubnetZero läuft nur im lokalen Netzwerk. Du brauchst kein Konto und zum Spielen kein Internet.

**Kurz:** Herunterladen, entpacken, starten. `1` sucht Spiele, `2` erstellt eins. Fertig.

## 1. Herunterladen

Auf der Seite [Releases](https://github.com/laygard/SubnetZero/releases) das Paket für dein System nehmen:

| System | Datei |
|---|---|
| Windows | `SubnetZero-…-windows.zip` |
| Linux (x86_64) | `SubnetZero-…-linux.tar.gz` |
| macOS (Apple und Intel) | `SubnetZero-…-macos.zip` |

**Alle brauchen dieselbe Version.** Auf einer LAN-Party reicht ein Download: Datei auf einen USB-Stick kopieren und herumgeben.

## 2. Starten

Zuerst das ganze Paket entpacken, nicht direkt aus der Zip-Datei starten. Unter Windows und Linux muss der Ordner `mods` neben dem Programm bleiben.

Das Spiel ist **nicht signiert**, denn solche Zertifikate kosten jedes Jahr Geld. Windows und macOS können deshalb nicht prüfen, von wem es stammt, und warnen beim ersten Start. Lade es nur von der Seite oben. Der Quelltext ist offen, und mit der [Prüfsumme](#prüfsumme-vergleichen) kannst du nachsehen, ob die Datei unverändert ist.

### Windows

1. Zip-Datei mit der rechten Maustaste anklicken, „Alle extrahieren“.
2. `SubnetZero.exe` starten.
3. Bei „Der Computer wurde durch Windows geschützt“: **Weitere Informationen**, dann **Trotzdem ausführen**.
4. Fragt die Firewall, **private Netzwerke** erlauben.

Auf manchen Rechnern mit Windows 11 blockiert stattdessen **Smart App Control**. Dort gibt es keinen solchen Knopf und keine Ausnahme für einzelne Programme. Das Spiel läuft dann nur, wenn dieser Schutz für den ganzen Rechner aus ist. Wir raten davon ab, ihn nur für ein Spiel auszuschalten.

### macOS

1. Zip-Datei doppelt anklicken und `SubnetZero.app` öffnen. macOS blockiert sie, die Meldung schließen.
2. **Systemeinstellungen → Datenschutz & Sicherheit** öffnen, nach unten scrollen und bei SubnetZero **Dennoch öffnen** wählen.
3. Noch einmal bestätigen. Das ist nur beim ersten Mal nötig.
4. Fragt macOS nach dem **lokalen Netzwerk**, erlauben. Sonst findet das Spiel keine Server.

### Linux

```sh
tar -xzf SubnetZero-*-linux.tar.gz
cd SubnetZero-*-linux
./SubnetZero.x86_64
```

## 3. Beitreten

Jedes Menü bedienst du mit den Zifferntasten oder der Maus, `0` geht zurück.

1. `1` **Spiel suchen (LAN)**. Server erscheinen nach höchstens zwei Sekunden.
2. Die Ziffer vor dem Server drücken, beim ersten ist das `2`.
3. Fehlende Mods lädt das Spiel automatisch vom Host. Danach bist du drin.

Deinen Namen änderst du unter **Optionen**.

## 4. Hosten

1. `2` **Spiel erstellen**.
2. Wenn du willst, Modus, Map, Bots, Regeln oder Passwort ändern. Ohne Änderung startet ein Deathmatch, in dem Bots die freien Plätze bis acht Spieler füllen.
3. `1` **Starten**, bei Bedarf die Firewall für private Netzwerke erlauben.

Links am Bildschirm steht deine Adresse, falls jemand sie braucht. Später zeigt `Tab` sie wieder.

- Im Spiel ändert der Host mit `Esc` Regeln, Bots und Mods. Neue Regeln gelten ab der nächsten Runde.
- Beendet der Host das Spiel, ist es für alle vorbei.
- Für mehr als 32 Spieler oder einen Rechner, der nur hostet, gibt es den [dedizierten Server](SERVER.md).

## Tasten

| Taste | Aktion |
|---|---|
| `W` `A` `S` `D` | Laufen |
| `Leertaste` | Springen |
| `Strg` | Ducken |
| `Umschalt` | Leise gehen |
| Linke Maustaste | Schießen, nach dem Tod: nächster Spieler |
| Rechte Maustaste | Zielfernrohr, mit Granate: kurz werfen |
| `R` | Nachladen |
| `1` `2` `3` | Hauptwaffe, Pistole, Messer |
| `4` | Granaten, noch einmal drücken wechselt |
| Mausrad, `Q` | Nächste Waffe, vorherige Waffe |
| `E` | Benutzen, Waffe aufheben |
| `G` | Waffe fallen lassen (Taktik und TTT) |
| `B` | Waffen wählen oder kaufen, in TTT der Laden für Verräter und Detektiv |
| `F1`, `F2` | Dasselbe wie zuletzt kaufen, Weste und Helm kaufen (Taktik) |
| `M` | Team wechseln |
| `Tab` | Punkte |
| `Esc` | Menü |
| `N` | Abstimmung: nächste Map, Neustart, jemanden ausschließen |
| `X`, `C` | Funk ans Team: Befehle, Meldungen |
| `T` | TTT: Rolle anzeigen, Prop Hunt: Geräusch machen |

`N`, `X`, `C`, `T` und alle Tasten von Mods lassen sich im Spiel unter **Esc → Optionen → Tasten der Mods** ändern.

## Modi

| Modus | Worum es geht |
|---|---|
| **Deathmatch**, **Team-Deathmatch** | Wer zuerst genug Kills hat, gewinnt. Waffen frei wählbar mit `B` |
| **Gun Game**, **Team-Gun-Game** | Jeder Kill gibt die nächste Waffe. Der letzte gelingt nur mit dem Messer |
| **Taktik** | Zwei Teams, viele Runden, Geld für Waffen. Angreifer platzieren die Ladung an A oder B, Verteidiger verhindern oder entschärfen sie. Beides mit `E` halten |
| **TTT** | Unter den Unschuldigen sind Verräter. Finde heraus, wer es ist. Leichen untersuchst du mit `E`. Ab 3 Spielern, ohne Bots |
| **Prop Hunt** | Ein Team versteckt sich als Gegenstand (mit `E` ansehen und verwandeln), das andere sucht. Ab 2 Spielern, ohne Bots |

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

Unter Optionen → Grafik „Niedrig“ wählen und den Treiber der Grafikkarte aktualisieren.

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
- **macOS:** Systemeinstellungen → Netzwerk → Firewall. Ist sie an, dort eingehende Verbindungen für SubnetZero erlauben.

Mitspieler geben geladene Mods auch untereinander weiter. Erlaubt ihre Firewall das nicht, kommt alles vom Host. Das dauert höchstens etwas länger.

## Eigene Mods und neue Versionen

Mods schaltest du vor dem Hosten unter **Mods** ein, dort steht auch der Ordner für eigene. Alle Mitspieler bekommen sie automatisch. Wie du selbst welche baust, steht in der [Mod-Anleitung](MODS.md).

Eine neue Version entpackst du einfach in einen neuen Ordner. Einstellungen und eigene Mods bleiben erhalten, weil sie in deinem Benutzerordner liegen.

## Prüfsumme vergleichen

Zu jeder Version gibt es die Datei `SHA256SUMS`. Dieser Befehl muss dieselbe Zeichenfolge ausgeben wie dort (Groß- und Kleinschreibung ist egal):

| System | Befehl |
|---|---|
| Windows (PowerShell) | `Get-FileHash SubnetZero-…-windows.zip` |
| macOS | `shasum -a 256 SubnetZero-…-macos.zip` |
| Linux | `sha256sum SubnetZero-…-linux.tar.gz` |
