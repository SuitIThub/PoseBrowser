# PoseBrowser Next — Smart Capture (Design, Folgeprojekt 3)

Stand: 2026-12-01 · Status: Entwurf zur Freigabe · Basis: `2026-11-30-posebrowser-next-design.md`,
`2026-12-01-tag-suggestions-design.md` (beide auf `main`)

## 1. Absicht und Warum

Thumbnails zu machen ist heute „ein ziemlicher Aufwand“ (Nutzer): Rahmen ist immer quadratisch und manuell zu
platzieren, die Studio-Kamera muss vor jeder Pose von Hand passend gestellt werden, und die Galerie (die echte
Seitenverhältnisse kann) bekommt nur 256×256-Bilder. Ziel: **vollautomatische Aufnahme**. Für jede Pose wird die
Kamera optimal auf die Figur gestellt — ganzer Körper im Bild, Gesicht zur Kamera (keine Rückenansichten) — und das
Bildformat passend zur Pose zwischen **16:9, 1:1 und 9:16** gewählt. Ohne Klick pro Pose.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Aufnahme-Modus analog zur Prüfansicht der Tag-Vorschläge: ein Knopf „Capture (n)“ in der Filterspalte nimmt alles
  auf, was die Galerie gerade zeigt (Ordner + aktive Filter).
- Einzelposen und Gruppen (Gruppenbild + Mitgliederbilder mit transparent-einfarbigen Partnern wie im Altsystem).
- Knopf ausgegraut, wenn mit den markierten Figuren gar nichts aufnehmbar ist; Hover nennt, was übersprungen wird.
- Rückfrage, ob bereits automatisch aufgenommene Posen erneut aufgenommen werden; Markierung in den Einstellungen
  zurücksetzbar.
- Blickwinkel einstellbar, Voreinstellung ≈30° seitlich, leicht von oben.

**Nicht-Ziele**
- Änderungen an der gemeinsamen `ThumbnailCaptureSession` (Anim Browser bleibt unberührt).
- Die bestehende manuelle Aufnahme (Inspektor/Kontextmenü, „Save new pose“) bleibt wie sie ist. *(Meine Entscheidung;
  Auto-Rahmen für „Save new pose“ ist ein möglicher späterer Schritt.)*
- Pixel-genaue Rahmenkontrolle (Ansatz C, §3) — vorerst nicht, bleibt aber offen.
- KK/KKS: Knopf wird dort nicht angeboten. *(Meine Entscheidung: andere Knochennamen/Proportionen, ungetestet; HS2
  und AI teilen das Skelett.)*

**Anti-Ziele** (Fehlschlag, auch wenn es technisch läuft)
- Die Szene ist nach dem Lauf verändert: Kamera, Sichtbarkeit, Einfarbigkeit, Posen oder Positionen der Figuren
  bleiben nicht wie vorher.
- Abgeschnittene Körperteile (Kopf, Hände, Füße) oder Rückenansichten als Regelfall.
- Ein Fehler bei einer Pose bricht den ganzen Lauf ab oder hinterlässt eine kaputte Datei.
- Spürbare Ruckler im normalen Browser-Betrieb (die Analyse des Knopf-Zustands darf nicht pro Frame rechnen).

## 3. Ansätze (Vermessung der Figur)

| | Ansatz | Abwägung |
|---|---|---|
| **A** | **Gelenkpunkte + Polster:** ~25 Knochen der echten Figur nach dem Anwenden lesen, je mit Radius für das Körpervolumen (Kopf größer wegen Haaren); Rahmen exakt für den Blickwinkel berechnen | < 1 ms, stabil, Rahmen-Mathematik ohne Spiel testbar; lange Haare/Kleider/Waffen können leicht überstehen → einstellbarer Rand |
| B | Renderer-Hüllboxen | fängt Kleider/Haare, aber Boxen oft zu groß/veraltet → Figur zu klein, Accessoires blähen auf |
| C | A + Pixel-Kontrolle über ein kleines Masken-Testbild, nachjustieren | am genauesten; ein Zusatz-Render pro Pose, viel nur im Spiel testbarer Code |

**Gewählt: A** (Nutzer, 2026-12-01). **C bleibt offen** — Architektur so, dass ein Nachjustier-Schritt zwischen
„Rahmen berechnet“ und „Aufnahme“ später eingehängt werden kann.

Weitere Wie-Entscheidungen (meine, vom Nutzer nicht widersprochen):
- **Echte Figur in der Szene vermessen**, nach dem Anwenden der Pose (nicht das Referenzskelett aus Projekt 2):
  Körpergröße, Proportionen, IK stimmen exakt.
- **Studio-Kamera wird kurz versetzt und exakt zurückgestellt** (keine Zusatzkamera), damit Licht und Grafik-Effekte
  der Hauptkamera im Bild sind.
- **Eigener Ablauf im PoseBrowser** (`AutoCaptureRunner`), unabhängig von `ThumbnailCaptureSession`.
- **Direkt im Zielformat rendern** (RenderTexture im Seitenverhältnis), nicht aus dem Bildschirm ausschneiden.

## 4. Verhalten

### 4.1 Knopf und Planung
- „Capture (n)“ neben „Suggestions (n)“ in der Filterspalte; n = Anzahl Bilder, die der Lauf erzeugen würde.
- Grundlage: die Posen, die die Galerie gerade zeigt. Eine Gruppe zählt, wenn mindestens ein Mitglied gezeigt wird;
  dann werden Gruppenbild und **alle** Mitglieder aufgenommen. *(Meine Entscheidung.)*
- Planung (reine Logik, testbar) gegen die **in Studio markierten Figuren**:
  - **Einzelpose:** Zielfigur nach denselben Regeln wie beim normalen Anwenden (`BuildPlannedPoseAssignments`:
    Male/Female-Tags, Chars-Listen, Priorität). Keine passende Figur → übersprungen mit Grund.
  - **Gruppe:** braucht mindestens so viele markierte Figuren wie Mitglieder, und die Zuordnung muss nach den
    Apply-Regeln aufgehen. Anders als heute (`CanCaptureGroup` verlangt *genau* n) dürfen mehr Figuren markiert sein;
    überzählige werden für die Gruppe ausgeblendet. Geht es nicht → ganze Gruppe übersprungen (Mitglieder werden
    nicht als Einzelposen aufgenommen).
- Knopf **ausgegraut**, wenn der Plan leer ist. **Tooltip** listet die übersprungenen Einträge mit Grund (gekürzt,
  „… und 12 weitere“), z. B. „Gruppe *Hug Trio*: braucht 3 Figuren (2 markiert)“, „*Kiss*: keine passende Figur
  (Male)“.
- Der Plan wird nur neu berechnet, wenn sich Galerie-Inhalt, Studio-Auswahl oder Gruppen ändern (Versionszähler /
  Auswahl-Hash), nicht pro Frame.

### 4.2 Start-Dialog
- Zusammenfassung: „120 Bilder (98 Posen, 4 Gruppen mit 22 Mitgliedern) · 7 übersprungen“.
- Drei Häkchen, welche Einträge aufgenommen werden (Nutzerentscheidung, Variante B), jeweils mit Anzahl; nur
  Gruppen mit Einträgen werden gezeigt:
  - [x] Posen ohne Bild (.dat) — werden wie heute zu .png umgewandelt (Tags/Gruppe/Objekte ziehen mit)
  - [x] Posen mit altem oder eigenem Bild (PNG ohne gültige Auto-Markierung)
  - [ ] Schon automatisch aufgenommen (gültige Markierung)
  **[Start] [Abbrechen]**; „Load main item“-Häkchen (nur Einzelposen).
- **Gruppen** fallen als Ganzes in eine der Klassen: „schon automatisch“ nur, wenn Gruppenbild **und** alle
  Mitgliederbilder gültig markiert sind; sonst „altes/eigenes Bild“ (bzw. „ohne Bild“, wenn kein Gruppenbild und
  ein Mitglied .dat ist — Builder darf das vereinfachen). Eine gewählte Gruppe wird **immer komplett** neu
  aufgenommen. *(Meine Entscheidung.)*
- Grobe Dauer-Schätzung (Anzahl × Wartezeit).

### 4.3 Ablauf pro Eintrag
Vor dem Lauf wird ein **Szenen-Schnappschuss** genommen (Kamera-Daten, Sichtbarkeit aller Figuren, Pose +
Weltposition/-rotation jeder beteiligten Figur). Danach:

1. **Einzelpose:** Pose auf Zielfigur anwenden; **alle anderen Figuren der Szene ausblenden**. Optional Hauptobjekt
   laden (bestehende Option „Load main item“, im Start-Dialog als Häkchen); ein geladenes Hauptobjekt wird mit
   vermessen (z. B. über die Renderer-Bounds des Objekts) und nach dem Bild wieder gelöscht. Bei Gruppen kein
   Hauptobjekt (wie im Altsystem). *(Meine Entscheidung.)*
   Andere Szenen-Objekte (Map, Möbel, Requisiten) bleiben unverändert sichtbar und werden nicht vermessen — der
   Nutzer baut die Aufnahme-Szene selbst. *(Meine Entscheidung.)*
2. **Gruppe:** Gruppe anwenden (`ApplyGroup`, inkl. relativer Positionen), nicht beteiligte Figuren ausblenden →
   **Gruppenbild** (alle Gruppenfiguren im Rahmen) → pro Mitglied: andere Gruppenfiguren einfarbig
   (`PoseBrowserCharacterSimpleColor`), Rahmen auf alle Gruppenfiguren, Blickrichtung nach der Fokusfigur → Bild.
3. Warten, bis sich Haare/Kleidung beruhigt haben: bestehende Einstellung `AutoCaptureDelaySeconds`.
4. Vermessen → Blickrichtung → Format → Kamera stellen (§5) → rendern → speichern (§6).
5. Pose lässt sich nicht anwenden / Fehler → Eintrag überspringen, protokollieren, weiter.

Nach dem Lauf (auch bei Abbruch oder Fehler): Schnappschuss vollständig wiederherstellen, geladene Hilfsobjekte
löschen, Einfarbigkeit zurück.

### 4.4 Während des Laufs
- Kleines Fortschrittsfeld: „Pose 14/120 · Gruppe 2/4 · *Name*“, Vorschau des letzten Bilds, **[Pause] [Abbrechen]**,
  Esc = Abbrechen. Das Browser-Fenster stört nicht (die Kamera rendert in eine RenderTexture, IMGUI ist dort nicht
  enthalten); das Hauptfenster wird während des Laufs trotzdem eingeklappt, damit man die Szene sieht. *(Meine
  Entscheidung.)*
- Am Ende: „118 aufgenommen · 2 Fehler · 7 übersprungen“ mit Liste.

## 5. Rahmen-Berechnung (engine-frei, `Model/Capture/`)

**Messpunkte:** je Figur ~25 Knochen (Kopf, Hals, Brust, Becken, Schultern, Ellbogen, Hände, Fingerspitzen der
Mittelfinger, Hüften, Knie, Knöchel, Zehen), Weltposition + Radius. Radien relativ zur Figurengröße (Abstand
Kopf–Becken), Kopf mit Haar-Zuschlag. Knochennamen-Tabelle HS2/AI (`cf_J_*`). Exakte Radien = Sache des Builders,
im Spiel zu kalibrieren.

**Blickrichtung:**
- Pro Figur Gesichtsrichtung = Vorwärtsvektor des Kopfknochens, auf die Waagerechte projiziert.
- Zeigt das Gesicht steil nach unten oder oben (waagrechter Anteil zu klein, z. B. Bauchlage, Rückenlage), dient die
  Richtung Becken→Kopf als Ersatz, und die Kamera geht steiler von oben (Bauchlage: schräg vorne-oben). Die Kamera
  geht **nie unter den Boden** (Mindest-Höhe über dem tiefsten Messpunkt).
- Mehrere Figuren: Richtung wählen, aus der möglichst viele Gesichter sichtbar sind; die Fokusfigur (Mitgliederbild)
  bzw. die erste Figur (Gruppenbild) zählt am stärksten und muss sichtbar sein. Schauen sich zwei Figuren an,
  ergibt das typischerweise eine Seitenansicht.
- Darauf kommt der eingestellte Winkel: seitlicher Versatz (Voreinstellung 30°) und Neigung von oben
  (Voreinstellung 15°).

**Format:** Messpunkte in den Kamera-Raum projizieren; das Format aus {16:9, 1:1, 9:16} wählen, bei dem die Figur
den größten Bildanteil füllt.

**Abstand/Position:** Kamera so platzieren, dass alle Kugeln (Punkt + Radius) im Sichtkegel der aktuellen
Kamera-Brennweite (FOV unverändert) liegen, mit einstellbarem Rand (Voreinstellung 5 %), Figur mittig.

## 6. Speichern und Markierung

- Bild: Hauptkamera kurz auf Zielposition/-format, Render in RenderTexture (höhere Auflösung + AA, dann
  herunterrechnen); **lange Seite 256 px** wie heute (16:9 → 456×256). Speichern über den bestehenden Weg
  (`CommitThumbnail`: Sicherung, PNG + Posendaten, .dat → .png-Umwandlung). Gruppenbild nach
  `pose_group_thumbs/<id>.png` wie heute.
- **Markierung:** PNG-`tEXt`-Chunk (z. B. Schlüssel `PBNextAutoCapture`, Wert mit Format-Version und
  **Generation**). Bleibt bei Umbenennen/Verschieben erhalten. Der Index liest ihn beim Scan mit (Chunk-Längen
  überspringen, kein Bilddekodieren) → Index-Cache-Version erhöhen.
- **Gruppenbilder** tragen dieselbe Markierung. Sie liegen nicht im `LibraryIndex`; ihre Markierung wird bei der
  Planung gelesen und nach Pfad + Änderungszeit im Speicher gemerkt (wenige Dateien). *(Meine Entscheidung.)*
- **Zurücksetzen:** Einstellung „Reset auto-capture marks“ erhöht die gültige Generation in der Konfiguration; alle
  älteren Markierungen (Posen und Gruppenbilder) gelten als „nicht aufgenommen“. Keine Datei wird angefasst.

## 7. Einstellungen (Abschnitt „SMART CAPTURE“)
- Seitlicher Winkel (0–90°, Standard 30), Neigung von oben (0–45°, Standard 15), Rand (0–20 %, Standard 5).
- Hauptobjekt laden (Standard an).
- „Reset auto-capture marks“ (Knopf).
- Wartezeit: bestehende `AutoCaptureDelaySeconds`.

## 8. Tests
- Engine-frei (xUnit, net472): Rahmen-Mathematik (alle Kugeln im Kegel, Mittigkeit, Rand), Format-Wahl
  (Stehen → 9:16, Liegen → 16:9, Hocken → 1:1), Blickrichtung (Gesicht vorn, Bauchlage-Ersatz, zwei Figuren
  gegenüber, nie unter Boden), Planung (Einzel/Gruppe, mehr Figuren als Mitglieder, Gründe), PNG-Chunk
  schreiben/lesen inkl. Generation, Index-Cache-Roundtrip.
- Im Spiel (eine gebündelte Testrunde, Datensicherung vorher): Ordner mit stehenden/sitzenden/liegenden Posen,
  Bauchlage, eine Gruppe mit 2 und eine mit 3 Figuren, Abbruch mitten im Lauf → Szene unverändert.

## 9. Dem Builder überlassen
- Exakte Knochenliste und Radien (im Spiel kalibrieren), Gewichtung der Blickrichtungs-Wahl.
- Zugriff auf die Studio-Kamera (`Studio.Instance.cameraCtrl`, Export/Import der Kameradaten) und das temporäre
  Setzen des Seitenverhältnisses.
- Wie die Figuren-Pose für die Wiederherstellung gesichert wird.
- Layout von Start-Dialog und Fortschrittsfeld im bestehenden Stil.
