# PoseBrowser Next — Tag-Vorschläge (Design, Folgeprojekt 2)

Stand: 2026-12-01 · Status: Entwurf zur Freigabe · Basis: `2026-11-30-posebrowser-next-design.md` (Branch `posebrowser-next`)

## 1. Absicht und Warum

Das Filtern im PoseBrowser lebt von Tags; Posen-Namen sind dafür unbrauchbar. Tags von Hand zu pflegen ist mühsam,
ein früherer KI-Versuch hat Posen zu unzuverlässig eingeordnet. Ziel: ein Vorschlagssystem, das aus Mustern in den
eigenen Daten (Posendaten, Pfad/Name, bereits getaggte Posen) Tags vorschlägt — mit Begründung, übernommen **nur per
Klick**.

Der Nutzer selbst hat ~3.520 von ~10k Posen schon getaggt; das Plugin soll aber veröffentlicht werden, und **andere
Nutzer starten ohne einen einzigen Tag**. Das System muss deshalb ohne vorhandene Tags nützlich sein und den Tag-Satz
selbst mit aufbauen können (Kaltstart), und mit wachsenden Tags besser werden.

Viele Posen-Packs sind japanisch oder chinesisch benannt. Namen sollen in der Anzeige übersetzt und auch für die
Tag-Ableitung verstanden werden.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Vorschläge aus drei Stufen (§4): feste Erkenner → Pfad/Name-Wörter → Ähnlichkeit zu getaggten Posen.
- Kaltstart: Standard-Tags (Englisch) werden vorgeschlagen, auch wenn sie noch nicht existieren; Übernehmen legt sie an.
- Neue Tags aus Ordner-/Dateinamen-Wörtern vorschlagen („Tag ‚Yoga‘ anlegen und 34 Posen zuweisen?“).
- Tag-für-Tag-Prüfansicht (Thumbnail-Raster) für schnelles Massen-Taggen mit Überblick; dazu Vorschlags-Chips im
  Inspektor für die Einzel-Pose.
- CJK-Namen: Anzeige-Übersetzung + Übersetzung für die Tag-Ableitung.
- Praktisch kein Performance-Einfluss (Vorgabe aus Projekt 1, §8 dort): Analyse im Hintergrund-Thread, Ergebnisse im
  Index-Cache.

**Nicht-Ziele**
- Automatisches Taggen ohne Bestätigung.
- Erkennung von Möbeln/Orten aus der Geometrie (Sofa vs. Stuhl ist aus Posendaten nicht ableitbar — nur über
  Pfad/Name und Ähnlichkeit).
- Smart Capture (Projekt 3).
- Eigene Übersetzungs-Dienste/Web-Zugriff außer über XUnity AutoTranslator.

**Anti-Ziele** (wäre ein Fehlschlag, auch wenn es technisch funktioniert)
- Spürbare Ruckler/Ladezeit durch die Analyse.
- Vorschlagsflut mit vielen falschen Treffern, die das Prüfen langsamer macht als Taggen von Hand.
- Abgelehnte Vorschläge kommen immer wieder.
- Bestehende Tags werden verändert oder entfernt (das System fügt nur hinzu, und nur auf Klick).

## 3. Ansätze (Haltungserkennung)

| | Ansatz | Abwägung |
|---|---|---|
| A | Regeln direkt auf Gelenkwinkeln + Basis-Animation | billig; ohne Körperhöhe kaum zu trennen: Sitzen/Hocken, Liegen/Stehen (gleiche Winkel, gekippt) |
| B | Pose im Spiel an unsichtbares Ersatzskelett anlegen und messen | am genauesten; nur Hauptthread, Frames pro Pose → Minuten + Ruckler bei 10k Posen. Verletzt Performance-Vorgabe |
| **C** | **Mathematisches Referenzskelett: Knochenlängen/Ruhelage einer Standard-Figur als Tabelle, Vorwärtskinematik im Hintergrund** | fast so aussagekräftig wie B, Mikrosekunden pro Pose, ohne Spiel testbar; ignoriert Körperslider (für Haltungsklassen egal) |

**Gewählt: C** (Nutzerentscheidung 2026-12-01).

## 4. Vorschlagsquellen

### 4.1 Stufe 1 — feste Erkenner (Kaltstart-fähig)
Jeder Erkenner ist an einen Standard-Tag gebunden (Englisch, Kategorie aus der Seed-Liste in `TagCategories.Seed`):

- **Gender** — Geschlecht steht im Pose-Dateikopf (zweites Int32 nach `【pose】`: Version, *Sex*). `PoseFileHeader`
  liest es heute und verwirft es → speichern. Vorschlag `Male`/`Female`. Der Kopf sagt nur, als welches Geschlecht
  gespeichert wurde. Deshalb zuerst Übereinstimmung mit den ~481 vorhandenen Gender-Tags des Nutzers messen
  (Nutzerentscheidung): hoch → normaler, vorausgewählter Vorschlag; schlecht → Vorschlag erscheint, aber nicht
  vorausgewählt.
- **Posture** — `Standing`, `Sitting`, `Lying`, `Kneeling` (ggf. `Leaning`, `Hanging` nur wenn verlässlich; sonst
  weglassen — Builder-Entscheidung anhand der Messdaten, §7) aus Merkmalen der Skelettrechnung:
  Hüfthöhe relativ zu Füßen/Boden, Rumpfneigung zur Senkrechten, Knie-Bodennähe, Knie-/Hüftbeugung.
- **Basis-Animation** (group/category/no) als Zusatzsignal: Name der Animation wird zur Laufzeit einmal aus den
  Spiel-Listendaten aufgelöst und über das Wörterbuch (§5) auf Haltungs-Tags abgebildet.

Datenquelle: `PauseCtrl.FileInfo` (siehe §6.1). Wenn `enableIK` und IK-Ziele vorhanden: IK-Zielpositionen (Hüfte,
Füße, Hände; Charakter-lokal) liefern Hüfthöhe direkt. Sonst FK-Rotationen durch das Referenzskelett rechnen. Ist
beides unbrauchbar: nur Basis-Animation.

### 4.2 Stufe 2 — Pfad- und Namenswörter
- Ordnerpfad + Dateiname + Posenname zerlegen (Trennzeichen, CamelCase, Ziffern; CJK über Wörterbuch/Übersetzung,
  §5). Stoppwörter („pose“, „new“, „copy“, Zahlen, Pack-/Autornamen-Heuristik: Wörter, die nur in genau einem
  Wurzelordner vorkommen und dort fast überall, sind eher Pack-Namen) verwerfen.
- **Bekanntes Wort → bestehender oder Standard-Tag** (Wörterbuch-Synonyme, z. B. „sit“, „seated“, „座る“, „坐“ →
  `Sitting`).
- **Unbekanntes, häufiges Wort → Kandidat für neuen Tag**: „Tag ‚Yoga‘ anlegen und N Posen zuweisen?“. Beim Anlegen
  wählt der Nutzer die Kategorie (Vorschlag: aus Wörterbuch, sonst „Other“).
- Bei vorhandenen Tags zusätzlich gelernte Korrelation: Wort → Tag, wenn ein hoher Anteil der Posen mit diesem Wort
  den Tag trägt (Mindestanzahl, damit Zufall nicht zählt).

### 4.3 Stufe 3 — Ähnlichkeit zu getaggten Posen
- Fingerabdruck je Pose aus der Skelettrechnung (normierte Gelenkrichtungen/-winkel der Hauptknochen, ~20–40 Werte).
- k-nächste Nachbarn unter getaggten Posen; Tag wird vorgeschlagen, wenn er unter den Nachbarn deutlich gehäuft ist.
  Begründung: „ähnelt 7 Posen mit ‚Hug‘“.
- **Gruppen-Nachbarn**: Posen derselben Gruppe / desselben Ordners teilen oft Tags (Ort, Tätigkeit) → schwaches
  Zusatzsignal.
- Wirkt nur, wo Tags existieren; wächst beim Kaltstart-Nutzer mit.

### 4.4 Gruppen (Nutzerentscheidung 2026-12-01)
Posen einer Gruppe **erben die Gruppen-Tags** (wirksame Tags = eigene ∪ Gruppe; wie der Filter heute). Gruppe und
Posen werden getrennt *und* gemeinsam betrachtet:
- **Ziel Gruppe**: Tags, die für die Gruppe als Ganzes gelten (Ort, Tätigkeit, gemeinsame Haltung — z. B. `Hug`,
  `Sex`), werden der Gruppenkarte vorgeschlagen und in die Gruppen-Tags geschrieben. Signal: Mehrheit/alle Mitglieder
  bekommen den Vorschlag, oder Pfad/Ähnlichkeit auf Gruppenebene.
- **Ziel Pose**: posen-eigene Tags (Gender, abweichende Haltung eines Mitglieds) gehen an die einzelne Pose.
  **Gender nie an eine Gruppe.**
- Ein Tag, den die Pose schon über die Gruppe hat, gilt als vorhanden → kein Vorschlag für das Mitglied.
- Gruppen-Tags zählen als Lernbeispiele (Stufe 2/3, Kalibrierung) für die Mitglieder.
- In der Prüfansicht erscheinen Gruppen-Vorschläge als Gruppenkarte, Posen-Vorschläge als einzelne Kachel (auch
  wenn die Pose zu einer Gruppe gehört).

### 4.5 Zusammenführen
- Haltungs-Tags sind **nicht exklusiv**: eine Pose kann mehrere tragen, wenn sie nicht eindeutig ist oder mehrere
  passen (Nutzerentscheidung). Erkenner liefern je Haltung eine eigene Sicherheit; Grenzfälle dürfen zwei Haltungen
  vorschlagen.
- Pro (Pose, Tag) eine Sicherheit 0–1 aus den Quellen; Begründungen werden gesammelt (max. 2–3 kurze Gründe).
- Nur Tags, die die Pose noch nicht hat. Schwellwert, darunter kein Vorschlag (Anti-Ziel „Vorschlagsflut“).
- **Abgelehnt** (in der Prüfansicht abgewählt und dann übernommen, oder im Inspektor weggeklickt) wird dauerhaft je
  (Pose, Tag) gespeichert und nie wieder vorgeschlagen. Zurücksetzbar in den Einstellungen.

## 5. Übersetzung (CJK)

- **Eingebautes Wörterbuch** (offline, deterministisch): einige hundert posen-relevante Begriffe JA/ZH (vereinfacht
  + traditionell) und englische Synonyme → Standard-Tags; plus Anzeige-Wörter. Liegt als eingebettete Ressource bei.
  Primärquelle für die Tag-Ableitung.
- **XUnity AutoTranslator** (weiche Abhängigkeit, per Reflection/Soft-Dependency; fehlt es, einfach Original):
  - übersetzt Pose-/Ordnernamen mit CJK-Zeichen für die **Anzeige**; standardmäßig **an** (Nutzerentscheidung: wer
    XUA installiert hat, akzeptiert die Online-Übersetzung ohnehin). Einstellung zum Abschalten.
  - Ergebnisse in eigenem Cache (Datei neben den übrigen PoseBrowser-Daten) → jeder Name nur einmal übersetzt.
  - Anfragen gedrosselt (Warteschlange, wenige pro Sekunde, nur sichtbare/benötigte Namen zuerst).
  - Für Tag-Ableitung nur als Zusatzquelle für Wörter außerhalb des Wörterbuchs; solche Vorschläge mit geringerer
    Sicherheit und Begründung „übersetzt“.
- Anzeige: übersetzter Name, Original im Tooltip/Inspektor. Suche findet beides.

## 6. Daten und Performance

### 6.1 Posendaten lesen
`PauseCtrl.FileInfo.Load` (decompiliert): group, category, no (Int32), normalizedTime (Single, ab Version 101),
enableIK (Bool), activeIK[5], dicIK (Int32 count; je Int32 key + ChangeAmount), enableFK, activeFK[7], dicFK (dito),
expression[4]. `ChangeAmount.Load` = pos(3×Single), rot(3×Single, Euler, lokal), scale(3×Single).
Ein neuer engine-freier Parser (`Model/PoseData*.cs`) liest das im Hintergrund-Thread, direkt im Anschluss an
`PoseFileHeader`.

### 6.2 Referenzskelett
- Tabelle (Knochen-ID → Elternknochen, Ruhe-Offset, Ruhe-Rotation) für die FK-Schlüssel und IK-Ziel-IDs, jeweils für
  weiblichen und männlichen Standardkörper.
- Wird **einmal im Spiel** mit einem Dump-Werkzeug erzeugt (Standardfigur laden, `FKCtrl`/IK-Ziele auslesen) und als
  eingebettete Ressource ins Plugin gelegt — nicht zur Laufzeit beim Nutzer. Dump für HS2; AI nutzt dasselbe Skelett
  (prüfen); KKS hat ein anderes Skelett → eigener Dump oder Stufe 1-Posture für KKS deaktiviert (Builder-Entscheidung
  nach Aufwand; Gender und Stufe 2/3-Pfad funktionieren unabhängig).
- Vorwärtskinematik und Merkmale engine-frei (eigene kleine Vektor/Quaternion-Typen, wie `Layout.Box`), damit xUnit
  ohne Unity läuft.

### 6.3 Cache und Rechenzeit
- Merkmale + Fingerabdruck + Sex je Pose kommen in den `PBIDX`-Cache (`LibraryIndex`, CacheVersion erhöhen); nur
  geänderte Dateien (Größe/mtime) werden neu gelesen.
- Vorschlags-Berechnung (Stufe 2/3) im Hintergrund, angestoßen nach Scan und nach Tag-Änderungen (entprellt); Ergebnis
  wird wie der Scan über `Poll` im Hauptthread übernommen. Kein Rechnen pro Frame.
- Abgelehnte Vorschläge + Tag-Kandidaten-Entscheidungen: eigene kleine Datei (gzip oder Textformat wie
  `TagCategories`), gesichert durch `scripts/backup-pb-data.ps1` (Pfad ggf. ergänzen).

## 7. Oberfläche

### 7.1 Prüfansicht „Vorschläge“ (Tag für Tag)
```
┌ Vorschläge ──────────────────────────────────────────────┐
│ [Neu] Sitting · 142 Posen            [Übernehmen (139)]  │
│ ┌──┐┌──┐┌──┐┌──┐┌──┐┌──┐┌──┐┌──┐  sortiert nach         │
│ │✓ ││✓ ││✓ ││✗ ││✓ ││✓ ││✓ ││✓ │  Sicherheit            │
│ └──┘└──┘└──┘└──┘└──┘└──┘└──┘└──┘  Klick = ab-/anwählen  │
│ Grund: Hüfte tief · Basis-Anim. „Sitzen“ · Ordner        │
│ ‹ Vorheriger Tag      Kneeling (38) · Yoga (neu, 34) ›   │
└──────────────────────────────────────────────────────────┘
```
- Liste der vorgeschlagenen Tags (bestehende + „Neu“-Standard-Tags + Wort-Kandidaten), sortiert nach Anzahl/Nutzen.
- Raster = vorhandene Galerie-Kacheln (justified rows, Thumbnail-Cache wiederverwenden), alle vorausgewählt, Klick
  wählt ab. „Übernehmen“ taggt die gewählten, speichert die abgewählten als abgelehnt.
- Neuer Wort-Kandidat: beim Übernehmen Tag-Name (editierbar, Englisch vorbelegt) + Kategorie wählen.
- Erreichbar über einen Eintrag/Button im Filter-Panel oder der Kopfzeile (Builder-Entscheidung im Stil von
  Projekt 1); ersetzt während der Prüfung die Galerie-Spalte, Filter bleiben nutzbar (Vorschläge nur innerhalb der
  aktuell gefilterten Menge — z. B. nur ein Ordner).
- Hover zeigt Begründung der einzelnen Pose.

### 7.2 Inspektor
Im reservierten Platz unter dem TagEditor (`Ui/Inspector.cs`): Vorschlags-Chips der ausgewählten Pose mit „+“, Grund
als Tooltip, „×“ lehnt ab. Bei Mehrfachauswahl: Tags, die für die Mehrheit vorgeschlagen werden.

### 7.3 Einstellungen
- Online-Übersetzung über XUA (an), übersetzte Namen anzeigen (an).
- Vorschläge an/aus; Mindest-Sicherheit (Schieber, Standard vom Builder kalibriert).
- „Abgelehnte Vorschläge zurücksetzen“.

## 8. Qualitätsmaßstab
- Kalibrierung an den getaggten Posen des Nutzers: Stufe 1-Posture auf den ~3.520 getaggten Posen auswerten
  (Treffer/Fehlalarme je Tag). Als vollständig beurteilt gelten nur Posen mit *irgendeinem* wirksamen Haltungs-Tag
  (eigener oder Gruppe); dort zählt ein fehlender Haltungs-Tag als „nein“. Posen ohne jeden Haltungs-Tag (~787) bleiben
  bei der Messung außen vor. Schwellen so wählen, dass vorausgewählte Vorschläge in der Prüfansicht überwiegend
  stimmen (Richtwert ≥ 90 % Präzision bei den Haltungs-Tags). Werkzeug dafür als Test/Skript gegen die echte
  Bibliothek (`D:/Honey Select/UserData/studio/pose`), nicht im Spiel.
- Stufe 3 per Kreuzvalidierung auf denselben Daten (Tag weglassen, wieder vorschlagen lassen).

## 9. Vom Nutzer entschieden
- Bestätigung nur per Klick; Tag-für-Tag-Prüfansicht + Inspektor-Chips.
- Kaltstart über feste Erkenner + Wort-Kandidaten; Ähnlichkeit als lernende dritte Stufe.
- Standard-Tags Englisch.
- CJK: Anzeige- und Tag-Übersetzung; XUA-Online-Übersetzung standardmäßig an.
- Haltungserkennung per mathematischem Referenzskelett (C).
- Gruppen-Tags werden an Mitglieder vererbt; Vorschläge getrennt für Gruppe und Pose (§4.4).
- Mehrere Haltungen pro Pose erlaubt.
- Gender erst gegen vorhandene Tags messen, Vorauswahl davon abhängig.

**Annahmen des Entwurfs (vom Nutzer gegenzuprüfen):** Kalibrierung nur auf Posen mit Haltungs-Tag (§8); Gender nie
für Gruppen; abgelehnte Vorschläge dauerhaft gespeichert und zurücksetzbar; Vorschläge in der Prüfansicht nur
innerhalb der aktuellen Filtermenge; KKS-Haltungserkennung darf entfallen, wenn das Skelett zu aufwendig ist.

## 10. Dem Builder überlassen
Merkmalsformeln und Schwellen (kalibriert, §8), Fingerabdruck-Aufbau, Stoppwort-/Pack-Namen-Heuristik, Wörterbuch-
Inhalt, Dateiformate, genauer Einstiegspunkt der Prüfansicht, Drosselung der Übersetzung, ob `Leaning`/`Hanging`
erkannt werden.

## 11. Randbedingungen
- Nur HS2/AI/KKS-Builds (net46+); Model-Code engine-frei, xUnit-testbar.
- In-Game-Tests bündeln (Neustart ≈ 8 min); vor Tests `scripts/backup-pb-data.ps1`.
- Nicht pushen ohne Anweisung.
