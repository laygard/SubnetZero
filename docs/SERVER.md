# Dedizierter Server

Ein Programm ohne Grafik für einen eigenen Rechner, mit denselben Regeln und Mods wie im Spiel. Es lohnt sich ab etwa 32 Spielern, oder wenn der Server weiterlaufen soll, während alle spielen. Wie im Spiel gilt: **nur LAN**. Verbindungen von außerhalb der eigenen Netze werden verworfen.

- [Starten](#starten)
- [Firewall](#firewall)
- [Einstellungen](#einstellungen)
- [Befehle](#befehle)
- [Mods](#mods)
- [Als Dienst](#als-dienst)
- [Aktualisieren](#aktualisieren)
- [Wenn etwas nicht klappt](#wenn-etwas-nicht-klappt)

## Starten

Der Ordner enthält das Programm und daneben den Ordner `mods` mit dem Grundspiel. Beide gehören zusammen. Server und Spieler brauchen dieselbe Version.

**Windows:** `start-server.cmd` doppelt anklicken. Beim ersten Mal entsteht `server.json` mit allen Einstellungen. Zum Ändern das Fenster schließen, die Datei mit dem Editor öffnen und danach neu starten.

**Linux:**

```sh
./subnetzero-server --init      # schreibt server.json mit Erklärungen
nano server.json
./subnetzero-server             # nimmt server.json aus dem aktuellen Ordner
```

**Aus dem Quelltext** (mit dem [.NET 10 SDK](https://dotnet.microsoft.com/download)):

```sh
dotnet run -c Release --project src/DedicatedServer -- --name "Mein Server"
packaging/server/pack.sh linux-x64 builds/server      # fertiger Ordner, auch win-x64 oder linux-arm64
```

Der Server zeigt seine Adresse an und erscheint bei allen im Netz von selbst in der Serverliste. `stop` oder `Strg+C` beendet ihn, die Spieler bekommen Bescheid.

## Firewall

| Port | Art | Wofür |
|---|---|---|
| 47770 | UDP | Serversuche. Ohne ihn müssen Spieler die Adresse eintippen |
| 47771 | UDP | Spiel |
| 47771 | TCP | Mods an Spieler senden |

47771 lässt sich mit `port` ändern. Ist er belegt, nimmt der Server den nächsten freien und sagt das beim Start. Nur im eigenen Netz freigeben, im Router nichts weiterleiten.

**Windows** fragt beim ersten Start: „Private Netzwerke“ erlauben. Oder in einer PowerShell als Administrator:

```powershell
New-NetFirewallRule -DisplayName "SubnetZero UDP" -Direction Inbound -Protocol UDP -LocalPort 47770,47771 -RemoteAddress LocalSubnet -Action Allow
New-NetFirewallRule -DisplayName "SubnetZero TCP" -Direction Inbound -Protocol TCP -LocalPort 47771 -RemoteAddress LocalSubnet -Action Allow
```

**Linux mit ufw** (Netz anpassen):

```sh
sudo ufw allow from 192.168.0.0/16 to any port 47770:47771 proto udp
sudo ufw allow from 192.168.0.0/16 to any port 47771 proto tcp
```

**Linux mit firewalld:**

```sh
sudo firewall-cmd --permanent --add-port=47770-47771/udp --add-port=47771/tcp
sudo firewall-cmd --reload
```

## Einstellungen

`--init` schreibt eine Datei, in der jede Einstellung mit Standard und Grenzen erklärt ist, dazu alle Regeln der Modi, Maps und Waffen. Es reicht, nur das hineinzuschreiben, was anders sein soll:

```json
{
  "serverName": "Keller",
  "maxPlayers": 40,
  "modeId": "base:tactical",
  "mapId": "base:power_plant",
  "mapRotation": ["base:power_plant", "base:arena"],
  "bots": 10,
  "bannedWeapons": ["base:sniper_heavy"],
  "rules": { "win_rounds": 5, "friendly_fire": true },
  "logFile": "server.log"
}
```

- Kommentare mit `//` sind erlaubt.
- Pfade beginnen beim Ordner der Datei. Auch unter Windows `/` oder `\\` schreiben, nicht `\`.
- Bei falschen Werten startet der Server nicht und nennt Datei, Zeile, Einstellung und Grund, alle Fehler auf einmal.
- Steht dieselbe Regel zweimal da, zum Beispiel als `maxHealth` und in `rules` als `max_health`, gilt die in `rules`.

**Die Befehlszeile gewinnt über die Datei.** `--help` zeigt alles. Die wichtigsten Optionen:

| Option | Bedeutung |
|---|---|
| `--config <Datei>` | andere Datei als `server.json` |
| `--name`, `--password`, `--players`, `--bots`, `--port`, `--mode`, `--map`, `--mods a,b` | häufige Einstellungen |
| `--set name=wert` | jede Einstellung der Datei |
| `--rule name=wert` | jede Regel |
| `--log <Datei>` | Protokoll |

**Passwort:** besser in die Datei als auf die Befehlszeile, denn die sehen auch andere Benutzer des Rechners. Es steht nie im Protokoll.

**Protokoll:** Mit `logFile` schreibt der Server Start, Spieler, Befehle, Mapwechsel und Fehler mit. Ab `logMegabytes` (10) beginnt eine neue Datei: `server.log`, `server.1.log`, `server.2.log`. `logFiles` (5) davon bleiben erhalten.

## Befehle

Einfach in das Fenster tippen. Bei Maps, Modi und Waffen genügt der Teil hinter dem Doppelpunkt, also `arena` statt `base:arena`.

| Befehl | Wirkung |
|---|---|
| `help` | alle Befehle |
| `status` | Tickzeit, Spieler, Datenmenge |
| `players` | wer da ist, mit Nummer, Ping und Adresse |
| `kick <Name oder Nummer>` | entfernt einen Spieler. Der Anfang des Namens genügt, `#5` ist immer die Nummer |
| `say <Text>` | Zeile an alle, höchstens 80 Zeichen |
| `map` | alle Maps |
| `map <Id>` | neues Match auf dieser Map, sofort |
| `map <Id> after` | erst nach diesem Match |
| `next map` | beendet das Match, weiter mit der nächsten Map |
| `mode <Id>`, `mode <Id> after` | anderer Modus, sofort oder nach dem Match |
| `evening` | Tabelle und Auszeichnungen aller Matches seit dem Start |
| `evening show`, `evening after` | zeigt sie allen, sofort oder nach dem Match |
| `evening new` | beginnt einen neuen Abend, alles Gezählte ist weg |
| `rules` | alle Regeln mit Wert, Standard und Grenzen |
| `rule <Name> <Wert>` | ändert eine Regel ab der nächsten Runde. `default` setzt zurück, `on` und `off` gehen auch |
| `weapons`, `weapons ban <Id>`, `weapons allow <Id>` | Waffen sperren und erlauben |
| `mods`, `mods on <Id>`, `mods off <Id>` | Mods ansehen und auswählen |
| `mods apply now`, `mods apply after` | Auswahl verwenden, sofort oder nach dem Match |
| `reload config` | liest die Datei neu |
| `stop` | beendet den Server |

`rule` kennt auch Einstellungen wie `bots`, `maxPlayers` oder `killLimit`.

**Was bleibt?** Befehle ändern die Datei nicht. Nach einem Neustart oder `reload config` gilt wieder, was dort steht. `reload config` wirkt ab der nächsten Runde, andere Mods oder ein anderer Modus ab dem nächsten Match. Port, Protokoll und Tickrate brauchen einen Neustart, der Server weist darauf hin.

**Kick ist keine Sperre.** Wer entfernt wurde, kann wieder beitreten. Dauerhaft hilft ein neues Passwort: in die Datei schreiben, dann `reload config`.

## Mods

Mods kommen als Ordner nach `mods` neben dem Programm oder in einen Ordner aus `modsFolders`. Einschalten mit `"mods": ["example_grapple"]` oder im laufenden Betrieb:

```
mods on example_grapple
mods apply after
```

Die Spieler bekommen alles automatisch und treten beim Wechsel von selbst wieder bei. Wer eigene Mods entwickelt: `reload config` lädt auch geänderte Skripte.

**C#-Mods** haben vollen Zugriff auf den Rechner. Deshalb liegen sie getrennt im Ordner `csharp_mods` neben `mods`, werden nie verteilt und laufen nur, wenn ihre Prüfsumme (SHA-256) ausdrücklich erlaubt ist. Fehlt sie, startet der Server nicht und nennt sie. Erlauben:

- dauerhaft mit `"trustedMods": ["2B41…"]` in der Datei
- einmalig mit `--trust 2B41…` oder dem Befehl `mods trust 2B41…`

Ändert sich die Datei, gilt die Erlaubnis nicht mehr. Näheres in der [Mod-Anleitung](https://github.com/laygard/subnetzero/blob/main/docs/MODS.md).

## Als Dienst

### Linux mit systemd

Im Ordner des Servers:

```sh
sudo useradd --system --home-dir /var/lib/subnetzero --shell /usr/sbin/nologin subnetzero
sudo mkdir -p /opt/subnetzero /etc/subnetzero
sudo cp -r . /opt/subnetzero/
sudo /opt/subnetzero/subnetzero-server --init /etc/subnetzero/server.json
sudo chown root:subnetzero /etc/subnetzero/server.json
sudo chmod 640 /etc/subnetzero/server.json
sudo cp subnetzero-server.service subnetzero-server.socket /etc/systemd/system/
sudo systemctl daemon-reload
sudo systemctl enable --now subnetzero-server
```

| Aufgabe | Befehl |
|---|---|
| Zustand | `systemctl status subnetzero-server` |
| Ausgabe mitlesen | `journalctl -fu subnetzero-server` |
| Datei neu lesen | `sudo systemctl reload subnetzero-server` |
| Befehl schicken | `echo "say Pizza ist da" \| sudo tee /run/subnetzero-server` |

Antworten auf Befehle stehen im Journal. Ein eigenes `logFile` ist nicht nötig. Wer es trotzdem möchte, nimmt einen Pfad unter `/var/lib/subnetzero`, nur dort darf der Dienst schreiben.

### Windows

Der Server ist kein Windows-Dienst, die Aufgabenplanung startet ihn aber genauso ohne Anmeldung. In einer Eingabeaufforderung als Administrator, hier mit dem Ordner `C:\SubnetZero`:

```bat
schtasks /Create /TN "SubnetZero Server" /SC ONSTART /RU "NT AUTHORITY\LOCAL SERVICE" /TR "C:\SubnetZero\subnetzero-server.exe --config C:\SubnetZero\server.json"
schtasks /Run /TN "SubnetZero Server"
schtasks /End /TN "SubnetZero Server"
```

- Ohne Fenster gibt es keine Befehle. `logFile` einschalten und dem Benutzer „Lokaler Dienst“ Schreibrechte für den Ordner geben.
- Die Aufgabenplanung beendet Aufgaben nach drei Tagen. In den Eigenschaften der Aufgabe unter „Einstellungen“ abschalten.
- Beim ersten Start fragt hier niemand nach der Firewall, also die [Regeln](#firewall) vorher anlegen.
- `/End` beendet hart, die Spieler merken es erst nach einigen Sekunden.

## Aktualisieren

1. Server beenden.
2. Neue Version in einen **neuen** Ordner entpacken, damit keine alten Dateien liegen bleiben.
3. `server.json`, eigene Mods aus `mods` und `csharp_mods` hinüberkopieren, aber nicht `mods/base`.
4. Starten. Gibt es eine Einstellung nicht mehr, nennt der Server sie. Neue zeigt ein frisches `--init neu.json`.

Alle Spieler brauchen dieselbe Version. In der Serverliste steht sonst „andere Version“ und der Beitritt ist gesperrt.

## Wenn etwas nicht klappt

| Problem | Lösung |
|---|---|
| Server fehlt in der Liste | Firewall prüfen, vor allem UDP 47770. Gäste-WLANs trennen oft die Geräte voneinander |
| Beitritt per Adresse klappt nicht | UDP 47771 freigeben, Server und Spieler müssen im selben Netz sein |
| Mods laden nicht | TCP 47771 freigeben |
| „Search port 47770 is in use“ | Ein anderes Programm belegt die Suche. Spieler geben die Adresse ein |
| „The computer is too slow“ | Weniger Bots oder Spieler, anderes auf dem Rechner beenden. Was ein Rechner schafft, zeigt der [Lasttest](https://github.com/laygard/subnetzero/blob/main/docs/LASTTEST.md) |
| Virtuelle Maschine oder Container | Die Netzwerkkarte muss im LAN hängen (Brücke, nicht NAT), sonst gelten die Spieler als fremd |
| Ende mit Code 2 | Einstellungen sind falsch, die Meldung nennt sie |
