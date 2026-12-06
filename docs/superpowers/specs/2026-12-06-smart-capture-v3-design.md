# Smart Capture — Runde 3: mehr Einstellungen und manuelle Aufnahme

Stand: 2026-12-06 · Basis: `2026-12-01-smart-capture-design.md`, `2026-12-01-smart-capture-v2-design.md`

## Warum
Der Nutzer will die Aufnahmen von Smart Capture stärker selbst bestimmen: andere Blickwinkel (auch von hinten/unten),
die Kamera nach einem anderen Körperteil als dem Gesicht ausrichten, ein festes Format statt des automatisch gewählten,
näher heranzoomen (z. B. 9:16 enger als der Ganzkörper-Rahmen), einzelne Posen mit eigenen Einstellungen aufnehmen
und Bilder ganz von Hand mit der Spielkamera machen.

## Ziele
1. Winkel-Regler mit vollem Bereich.
2. Anker wählbar: Kopf (wie bisher), Brust, Hüfte.
3. Format wählbar: Auto (wie bisher), 16:9, 1:1, 9:16.
4. Zoom als Gegenstück zum Rand.
5. Im Modal „Nur diese aufnehmen“: nimmt nur den Shot der Vorschau auf.
6. Manuelle Aufnahme: eigene Aufnahme-Oberfläche über der Spielkamera, Pose für Pose.

## Nicht-Ziele
- Vollautomatischer Lauf aus der manuellen Oberfläche heraus. Der bleibt allein „Start“ im Modal.
- Einstellungen pro Pose speichern. Die Einstellungen sind global, „Nur diese“ und die manuelle Aufnahme sind der Weg,
  einzelne Posen anders aufzunehmen.
- Der alte quadratische Aufnahme-Rahmen (`ThumbnailCaptureSession`) wird nicht umgebaut.

## Anti-Ziele
- Bei Zoom 0 darf sich am heutigen Ergebnis nichts ändern: ganzer Körper im Bild, zentriert, ohne Lücke in eine
  Richtung — egal welcher Anker gewählt ist.
- Manuelle Bilder dürfen nicht unscharf werden (DoF/TAA/Motion-Blur-Probleme aus 6.0.4 nicht wieder einführen).
- Ein späterer Auto-Lauf darf von Hand gemachte Bilder nicht still überschreiben.

## Ansätze (manuelle Aufnahme)
- **A — Ausschnitt neu rendern (gewählt).** Die Kamera bleibt, wo der Nutzer sie hat; der Rahmen wird über eine
  Off-Center-Projektion so gerendert, dass er das ganze Bild füllt. Gleicher Render-Weg wie `CameraShot.Render`
  (bildschirmgroßes Ziel, DoF aus, TAA-History-Reset), volle Ausgabegröße. Nachteil: Tiefenschärfe aus dem Spiel ist im
  Bild nicht zu sehen.
- **B — Bildschirm abfotografieren.** WYSIWYG inkl. DoF, aber kleine Rahmen werden hochskaliert/unscharf, TAA/Motion
  Blur können schmieren. Verworfen.
- Neue Oberfläche statt Erweiterung des alten Rahmens: der alte kann nur quadratisch und hat keine Ecken-Griffe.

## Entscheidungen des Nutzers

### Modal
- **Seitenwinkel** und **Neigung** mit vollem Bereich (siehe Builder-Entscheidungen unten für die genauen Grenzen).
- **Anker:** Kopf | Brust | Hüfte. Der Anker bestimmt (a) die Richtung, aus der die Kamera kommt (statt der
  Kopf-Blickrichtung die Vorwärtsrichtung des Anker-Knochens) und (b) den Fixpunkt beim Zoomen.
- **Format:** Auto | 16:9 | 1:1 | 9:16. Auto = heutige Wahl durch `FrameSolver`.
- **Zoom:** eigener Regler neben „Rand“.
  - Zoom 0 = heutiger Rahmen (ganzer Körper, zentriert, mit Rand).
  - Beim Hineinzoomen wird der Ausschnitt um den **Bildpunkt des Ankers** herum skaliert (der Anker ist Fixpunkt der
    Skalierung, nicht das neue Zentrum). Folge: Kopf-Anker liegt oben im Bild → der Körper wächst nach unten aus dem
    Bild, der Kopf bleibt ganz drin. Brust-Anker liegt mittig → wächst nach oben und unten. Hüfte entsprechend.
  - Der Anker-Körperteil bleibt immer vollständig im Bild: der Zoom wird begrenzt, sobald er anstoßen würde.
- **Nur diese aufnehmen:** nimmt genau den Shot der Vorschau mit den aktuellen Einstellungen auf, Modal bleibt offen.
- **Manuell aufnehmen:** öffnet die manuelle Oberfläche.
- **Start** bleibt der vollautomatische Lauf.

### Manuelle Oberfläche
- Pose Browser und Modal verschwinden; es bleibt die Spielkamera, die der Nutzer ganz normal steuert, plus ein
  Aufnahmerahmen.
- Format-Wahl im Overlay: 16:9 | 1:1 | 9:16 | Auto. Auto passt die Ratio laufend an den Charakter an, wie er gerade
  auf dem Bildschirm liegt.
- Rahmen über Ziehen an den Ecken vergrößern/verkleinern, Ratio bleibt erhalten.
- **Auto-Scaling** (Schalter): Rahmen wird laufend auf den Bereich des Charakters gelegt.
- **Aufnehmen** speichert das Bild und geht direkt zum nächsten Shot.
- **Abbrechen** führt zurück ins Modal.

## Builder-Entscheidungen (von Claude vorgeschlagen, vom Nutzer zu prüfen)

### Winkel
- Seitenwinkel −180…180°, 0 = von vorn (aus Sicht der Anker-Richtung). Das Vorzeichen wählt die Seite; das bisherige
  automatische Spiegeln („die Seite, die das Gesicht zur Kamera dreht“) entfällt bei vollem Bereich, sonst wäre das
  Vorzeichen bedeutungslos. Konvention: positiv = linke Seite des Charakters. Der bisherige Default 30° bleibt.
  Die Wahl der Grundrichtung (`ViewDirection.Choose`, mehrere Figuren, möglichst viele Gesichter sichtbar) bleibt.
- Neigung −90…90°, negativ = von unten. Die Boden-Regel bleibt als Sicherung: liegt die Kamera unter dem Boden, wird die
  Neigung wie heute angehoben, bis sie darüber liegt. Von unten geht also so weit, wie der Boden es zulässt.
- Lieg-Fallback (steiles Gesicht → Körperachse, +25° Neigung) gilt sinngemäß für den Anker-Knochen.

### Anker
- Knochen: Kopf `cf_J_Head`, Brust `cf_J_Spine03`, Hüfte `cf_J_Kosi01`; Fixpunkt beim Zoom = Mittelpunkt der
  zugehörigen Mess-Kugel. Welche Achse des Brust-/Hüftknochens „vorn“ ist, prüft der Builder im Spiel.
- Mehrere Figuren: Richtung wie heute über `ViewDirection.Choose`, nur mit den Anker-Vorwärtsachsen. Zoom-Fixpunkt:
  Mitgliedsbild = Anker der Fokus-Figur; Gruppenbild = Mitte der Anker aller Figuren, und alle Anker-Kugeln müssen im
  Bild bleiben.

### Zoom
- Regler 1,0×…4,0× (Anzeige „Zoom: 1.0×“), Default 1,0×. Bei festem Format und Zoom gilt die Ratio des festen Formats.
- Rand wirkt weiter auf den Zoom-0-Rahmen; Zoom kommt darauf.

### Nur diese aufnehmen
- Speichert wie ein Auto-Shot (mit Marker der aktuellen Generation → „automatisch aufgenommen“), springt die Vorschau
  zum nächsten Shot. Nutzt den Szenen-Schnappschuss der Vorschau, kein Restore danach.

### Manuelle Oberfläche
- Läuft dieselbe Shot-Liste wie die Vorschau ab (inkl. Gruppenbild + Mitglieder, Einfarbig-Partner, Hauptitem),
  beginnend beim Shot, der gerade in der Vorschau ist. Nach dem letzten Shot zurück ins Modal.
- Beim Wechsel zum nächsten Shot wird die Pose angewendet und die Studio-Kamera auf den Rahmen gesetzt, den Smart
  Capture mit den Modal-Einstellungen berechnen würde; danach übernimmt der Nutzer. Wartezeit (Haare/Kleidung) wie im
  Lauf; „Aufnehmen“ ist erst danach aktiv.
- Start-Zustand des Rahmens: Format = Modal-Format (Auto → Auto), Auto-Scaling an.
- Ecken-Ziehen: gegenüberliegende Ecke bleibt fest; Ziehen schaltet Auto-Scaling aus. Verschieben durch Ziehen am
  Rahmenrand (innen bleibt frei für die Kamerasteuerung).
- Charakterbereich auf dem Bildschirm = Projektion der Mess-Kugeln aller sichtbaren Shot-Figuren (+ Hauptitem) mit dem
  Rand aus dem Modal; Auto-Ratio wählt daraus das Format wie `FrameSolver` (kleinste Fläche).
- Außerhalb des Rahmens abgedunkelt. Leiste mit Name des Shots, „n/m“, Format, Auto-Scaling, Überspringen, Aufnehmen,
  Abbrechen. Esc = Abbrechen.
- Augen zur Kamera (falls im Modal an): Blickziel folgt laufend der Spielkamera.
- Manuelle Bilder bekommen **keinen** Marker → Klasse „altes oder eigenes Bild“; ein Auto-Lauf nimmt sie nur, wenn der
  Nutzer diese Klasse anhakt.
- Beim Verlassen (Abbrechen/fertig) wird die Studio-Kamera auf den Stand vor der manuellen Aufnahme zurückgesetzt; die
  Szene bleibt im Vorschau-Zustand, „Abbrechen“ im Modal stellt sie wie bisher wieder her.
- Bereits aufgenommene Bilder bleiben bei Abbrechen gespeichert. Bibliotheks-Benachrichtigungen gesammelt wie im Lauf.

### Konfiguration
- Neue Config-Einträge in `PoseBrowserNextConfig` (Abschnitt Smart Capture): Anker, Format, Zoom. Bestehende Winkel-
  Einträge bekommen den neuen Bereich (Werte bleiben gültig).

## Dem Builder überlassen
- Studio-Kamera setzen/lesen (vermutlich `Studio.Instance.cameraCtrl`, Import/Export der Kameradaten).
- Off-Center-Projektion für den Rahmen-Render (z. B. `cam.projectionMatrix` aus dem Teilfrustum) in `CameraShot`.
- Aufteilung der reinen Rechnungen (Zoom um Fixpunkt, Auto-Ratio, Seitenwinkel mit Vorzeichen) in `Model/Capture` mit
  Unit-Tests; UI und Unity-Teile unter `Ui/` bzw. `Integration/Capture`.
- Handbuch-Abschnitt zu Smart Capture aktualisieren.

## Nachtrag aus der Umsetzung (2026-12-06)
- **Seitenwinkel-Vorzeichen:** positiv = die Seite, die das Fokus-Gesicht zur Kamera dreht (wie bisher automatisch
  gewählt), negativ = die andere Seite, ±180 = von hinten. Statt „positiv = linke Seite des Charakters“, damit der
  Standard (30°) bei Paaren unverändert bleibt.
- **Ausschnitt-Render:** Zoom und manueller Rahmen werden als gezielte Kamera gerendert (gleiche Position, Blick auf die
  Ausschnittsmitte, engeres FOV), nicht über eine Off-Center-Projektionsmatrix: PPv2 setzt die Projektionsmatrix in
  `OnPreCull` zurück. Folge: minimale perspektivische Abweichung zum exakten Ausschnitt am Bildrand.
- **Manuelle Runde:** läuft ab dem Vorschau-Shot einmal durch alle Shots (auch die davor) und endet wieder am Start.
- **Offen:** Vorwärtsachse von `cf_J_Spine03`/`cf_J_Kosi01` im Spiel prüfen.
