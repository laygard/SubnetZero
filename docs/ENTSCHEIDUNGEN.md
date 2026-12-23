# Entscheidungen

Kurze Notizen, warum etwas so gebaut ist. Neueste Phase zuerst.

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
