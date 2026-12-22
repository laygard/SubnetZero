# Testanleitung Phase 5

Dauer: etwa 20 Minuten. Das meiste geht allein. Woher du das Spiel bekommst, steht in der [Anleitung zu Phase 1](TEST-PHASE-1.md).

| Nr. | Schritt | Erwartet |
|:---:|---|---|
| 1 | Spiel erstellen, Modus „Taktik“, Bots „auffüllen bis 10“ | Ein Match 5 gegen 5 mit Bots |
| 2 | Eine Runde zusehen (nach dem Tod) | Bots kaufen, greifen an, platzieren und entschärfen |
| 3 | Stärke „leicht“ und „schwer“ vergleichen | Deutlicher Unterschied |
| 4 | Jemand tritt bei | Ein Bot geht |
| 5 | Regeln → Voreinstellungen → „Nur Pistolen“ | Andere Waffen sind im Kaufmenü grau |
| 6 | Regeln ändern und als eigene Voreinstellung speichern | Sie steht danach in der Liste, auch nach einem Neustart |
| 7 | Regeln → Mehrere Maps: zwei auswählen | Nach dem Match kommt die nächste |
| 8 | Als Host im Spiel: Esc → Regeln | Änderungen gelten ab der nächsten Runde |
| 9 | `N`: Abstimmung | Läuft mit mindestens zwei Spielern |

## Rückmeldung

Fühlen sich die Bots wie Gegner an? Welche Stärke passt für euch? Bleiben sie irgendwo hängen? Dann hilft ein Bild von der Stelle.

## Dedizierter Server mit Datei

```json
{
  "serverName": "Mein Server",
  "modeId": "base:tactical",
  "mapId": "base:power_plant",
  "bots": 10,
  "botSkill": 1,
  "rules": { "win_rounds": 5, "half_rounds": 4, "max_health": 100 },
  "bannedWeapons": ["base:sniper_heavy"],
  "mapRotation": ["base:power_plant", "base:arena"]
}
```

```sh
dotnet run -c Release --project src/DedicatedServer -- --config server.json
```
