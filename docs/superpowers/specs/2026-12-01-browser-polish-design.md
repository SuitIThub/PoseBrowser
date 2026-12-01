# PoseBrowser Next — Feinschliff (Projekt A, kurzes Design)

Stand: 2026-12-01 · Basis: Smart Capture (main) · danach Projekt B: natives Nachschlagewerk

## Warum
Nach den Promo-Aufnahmen will der Nutzer den Browser im Alltag kompakter bedienen (minimiert, per Radialmenü und
Tastenkürzeln), ein Icon, das „Pose“ sagt, und nur noch einen Capture-Weg (Smart Capture).

## Entscheidungen (Nutzer)
1. **Icon:** Mannequin (Gliederpuppe), Kontrapost, ein Arm erhoben. Toolbar-Kachel 32 px in der Studio-Kachel-Optik
   (kräftig, ohne Gelenk-Lücken). Schwebendes Logo: Mannequin mit sichtbaren Kugelgelenken, exakt mittig auf einem
   Kreis in der Akzentfarbe.
2. **Minimieren:** Knopf in der Kopfzeile. Minimiert ist nur das Logo zu sehen (halbtransparent, ~85 %). Klick →
   wiederherstellen. Das Logo ist **verschiebbar** (Ziehen ab ~4 px Weg ist Verschieben, sonst Klick). Zustand und
   Position bleiben gespeichert.
3. **Radialmenü:** beim Hovern über das Logo klappen acht runde Knöpfe kreisförmig auf: vorige / nächste Pose,
   Rückgängig / Wiederherstellen, Favorit umschalten, zufällige Pose (aktueller Ordner), Smart Capture der aktuellen
   Pose, Fenster wiederherstellen. Bleibt offen, solange die Maus über Logo oder Kranz ist (kurze Nachlaufzeit).
4. **Vor/Zurück-Knöpfe** in der Galerie-Kopfleiste: nächste/vorige Pose im aktuellen Ordner (wie das vorhandene
   Kürzel: auswählen und anwenden).
5. **Tastenkürzel** (Configuration Manager, **alle ohne Standardbelegung**): vorhandene (nächste/vorige Pose,
   nächste/vorige ansehen, Fenster ein/aus, Rückgängig/Wiederherstellen, Stash) + Minimieren/Wiederherstellen
   (vorhanden, jetzt verdrahtet), zufällige Pose, Favorit umschalten, Smart Capture der aktuellen Pose,
   Smart-Capture-Dialog öffnen, Suche fokussieren, Tag-Prüfansicht ein/aus, ausgewählte Pose(n) anwenden. Kürzel
   wirken auch im minimierten Zustand.
6. **Inspektor-Vorschau:** Gruppenbild im echten Format (heute fest 3:2).
7. **Capture-Dialog:** Regler für die Wartezeit, Empfehlung 1,5 s (Standard 1,5 s).
8. **Altes Capture außer Betrieb:** „Image“, „Images“, „Card image“, „Pose images“, „Update pose and capture a new
   image“ und „Save new pose“ nutzen Smart Capture. **Umfang:** sind Posen (oder Gruppen) in der aktuellen Ansicht
   ausgewählt, nur diese; sonst die ganze Ansicht. „Save new pose“ speichert und nimmt das neue Bild ohne Dialog auf.

## Meine Entscheidungen
- „Aktuelle Pose“ (Favorit, Capture im Radialmenü) = die zuletzt angewendete bzw. ausgewählte Pose (Anker).
- Knöpfe, die vorher direkt aufnahmen („Image“ eines Eintrags), öffnen den Start-Dialog mit Vorschau, schon auf
  diese Auswahl begrenzt; „Save new pose“ und das Radialmenü starten direkt (alle Klassen).
- Zufällige Pose wählt aus der aktuellen Ansicht, nie zweimal hintereinander dieselbe.
- Radialmenü-Geometrie und Umfangs-Logik engine-frei mit Tests.

## Nicht in diesem Projekt
- Nachschlagewerk (Projekt B). Anim Browser bleibt beim alten Capture.
