# Erweiterungen (Modding)

Floppy Hub kann durch **Erweiterungen** (Elios-Format 1, siehe `erweiterungen.md` im Elios-Repository) um zusätzliche
**Reiter** (`kind: "tab"`) ergänzt werden. Dieses Dokument ist Floppy Hubs eigener Teil der gemeinsamen Vorgabe: was
eine Erweiterung mitbringen muss, damit Floppy Hub sie anzeigt.

Art `mod` (verändert bestehendes Verhalten/Aussehen) ist **noch nicht umgesetzt** - eine `mod.json` mit `"kind": "mod"`
wird erkannt, aber übersprungen (im Log vermerkt, kein Absturz).

## Wo Erweiterungen liegen

```
%LOCALAPPDATA%\FloppyHub\mods\<id>\
```

**Abweichung von der allgemeinen Elios-Vorgabe:** Dort steht normalerweise `<Spielordner>/mods/<id>/`. Floppy Hubs
Programmordner kann aber schreibgeschützt installiert sein (z. B. unter `C:\Program Files`) und von mehreren
Windows-Konten geteilt werden - deshalb liegen Erweiterungen, wie die Vertrauensliste, der Chat und der
Cover-Zwischenspeicher, immer im **Benutzerordner**, nie im Programmordner. Katalog-Zeile für Elios entsprechend mit
einem eigenen `folder` (siehe unten).

Ausgeschaltete Erweiterungen verschiebt Elios nach `mods.aus\<id>\` daneben - Floppy Hub liest **ausschließlich**
`mods\`.

## mod.json

Siehe die gemeinsame Vorgabe für alle Felder. Floppy-Hub-spezifisch:

| Feld | Bedeutung bei Floppy Hub |
|---|---|
| `game` | muss `"floppy-hub"` sein |
| `gameVersion` | kleinste Floppy-Hub-Version, mit der die Erweiterung läuft (z. B. `"3.3.0"`) |
| `kind` | `"tab"` (unterstützt) oder `"mod"` (erkannt, noch nicht umgesetzt) |
| `entry` | Pfad zu einer `tab.json` (siehe unten), relativ zum Erweiterungsordner |
| `icon` | optional, eine `.png`; fehlt sie oder ist sie ungültig, zeigt Floppy Hub ein Platzhalter-Symbol |

`id` muss `a`-`z`, `0`-`9` und `-` sein und **genau dem Ordnernamen entsprechen**. `format` muss `1` sein. Jeder
Verstoß gegen eine dieser Regeln führt dazu, dass **nur diese eine Erweiterung** übersprungen wird (mit Grund im Log) -
nie zu einem Absturz der App.

`options` und `permissions` werden gelesen und akzeptiert, aber von Floppy Hub (noch) nicht selbst ausgewertet -
Elios darf sie im Modding-Reiter anzeigen.

## tab.json - die Einstiegsdatei

Was in `entry` steht, legt laut der gemeinsamen Vorgabe jedes Spiel selbst fest. Floppy Hubs eigenes Format ist
**bewusst winzig und ohne jeden Programmcode** - passend zur bisherigen Linie des Projekts (`game.txt`, `library.csv`
und Levelpakete sind ebenfalls reine Daten, nie ausführbar). Eine `tab.json`:

```json
{
  "title": "Notizen",
  "elements": [
    { "type": "text", "value": "Kurzer Hinweistext." },
    { "type": "textarea", "id": "notiz", "placeholder": "Schreib was...", "rows": 10 },
    { "type": "checkbox", "id": "beispiel-haken", "label": "Ein Haken" },
    { "type": "button", "id": "speichern", "label": "Speichern", "action": "save" }
  ]
}
```

Die Bausteine kommen in genau dieser Reihenfolge senkrecht untereinander. Bekannte `type`-Werte:

| `type` | Pflichtfelder | Wirkung |
|---|---|---|
| `text` | `value` | reiner Hinweistext |
| `textarea` | `id` | mehrzeiliges Notizfeld, `placeholder` optional, `rows` optional (Standard 6, höchstens 40) |
| `checkbox` | `id`, `label` | ein Haken |
| `button` | `label`, `action` | ein Knopf; `action` muss `"save"` sein |

Ein unbekannter `type` oder ein Baustein ohne seine Pflichtfelder wird einzeln übersprungen - der Rest der Datei lädt
trotzdem. Höchstens 40 Bausteine, höchstens 64 KB Dateigröße.

`id` bei `textarea`/`checkbox` muss denselben Regeln wie eine Erweiterungs-`id` folgen (`a`-`z`, `0`-`9`, `-`) und ist
der Schlüssel, unter dem der Wert gespeichert wird.

### Speichern

Ein Knopf mit `"action": "save"` schreibt den aktuellen Inhalt **aller** `textarea`- und `checkbox`-Felder nach
`<Erweiterungsordner>/zustand.json` (eine flache JSON-Datei, z. B. `{"notiz": "...", "beispiel-haken": true}`) -
die Erweiterung liest und schreibt damit, wie von der gemeinsamen Vorgabe verlangt, nur in ihrem eigenen Ordner.
Fehlt `zustand.json` oder ist sie beschädigt, gilt der Reiter einfach als leer; sie wird **nie** automatisch
mitgeschrieben, ein Tabwechsel verwirft also nie unbemerkt etwas Ungespeichertes.

Es gibt für Version 1 absichtlich **keine weiteren Aktionen** - kein Netzwerk, kein Dateizugriff außerhalb des
eigenen Ordners, kein Ausführen von irgendetwas. Mehr Bausteine/Aktionen sind denkbar, sobald ein echter
Anwendungsfall das braucht.

## Beispiel

Der Ordner [`beispiel-mod/`](../beispiel-mod) im Repository ist eine vollständige, lauffähige Erweiterung (genau das
Notizen-Beispiel oben). Gezippt (`mod.json` und `tab.json` auf oberster Ebene im Zip, kein weiterer Unterordner)
lässt er sich in Elios installieren.

## Zum Testen ohne Elios

1. Den Ordner `beispiel-mod` nach `%LOCALAPPDATA%\FloppyHub\mods\notizen\` kopieren (Ordnername muss der `id`
   entsprechen).
2. Floppy Hub starten - der Reiter "Notizen" erscheint in der Werkzeugleiste.
3. Ungültige Testfälle: `mod.json` löschen, `id` im Ordnernamen ändern, `format` auf `2` setzen, `kind` auf `"mod"`
   setzen - die App startet in jedem Fall normal weiter, und *Log* zeigt eine Warnung mit dem Grund.

## Katalog-Zeile für Elios

```json
"modding": { "folder": "%LOCALAPPDATA%\\FloppyHub\\mods", "docs": "https://github.com/MaelVW/Floppy/blob/main/docs/modding.md", "kinds": ["tab"] }
```

`folder` ist hier **kein** Pfad relativ zum Installationsordner, sondern ein fester, vom Windows-Benutzerkonto
abhängiger Ordner (siehe "Wo Erweiterungen liegen" oben) - das weicht von der allgemeinen Vorgabe ab und sollte mit
der Elios-Seite abgestimmt werden, bevor diese Zeile im echten Katalog landet.
