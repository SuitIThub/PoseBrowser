# PoseBrowser Next — UI-Neubau (Design)

Stand: 2026-11-30 · Status: Entwurf zur Freigabe

## 1. Absicht und Warum

Der PoseBrowser (Modul der Plugin-Suite `HS2-Sandbox`, `src/PoseBrowser`) funktioniert, aber seine Oberfläche ist
„all over the place“: Kopfzeilen-Buttons und Aktionsleiste rechnen ihre eigene Breite aus und sprengen das Fenster,
acht angedockte Seitenfenster wandern neben dem Hauptfenster her, die Aktionsleiste ist UI- und UX-technisch
„katastrophal“, und das Filtern fühlt sich mühsam an. Global Search als Gastgeber kommt nicht infrage – dessen
Fenster ist bei Skalierung und Größenänderung zu unflexibel.

Ziel: Ein komplett neu aufgebauter PoseBrowser mit durchdachtem Layout und besserer Bedienung, optisch an
NextGenWorkspace (NGW) angelehnt, aber eigenständig (eigene Einstellungen, läuft ohne NGW). NGWs Posen-Button in der
Seitenleiste öffnet künftig diesen PoseBrowser statt Global Search.

Der Nutzer arbeitet hauptsächlich über **Tag-Filter** (Posen-Namen sind für Filterung unbrauchbar), nutzt **Gruppen**
und Mehrfach-Anwendung intensiv (262 Gruppen, meist F/M-Paare mit gespeicherten Positionen), die **History** stark
(bis 500 Schritte/Figur), Stash/Items/Import selten, Favoriten und die Layouts List/Mini gar nicht. Typischer Ablauf:
Szenen-Abläufe bauen, dabei jede Figur für jede Szene neu posieren – mit je eigenem Filter pro Figur.

## 2. Ziele, Nicht-Ziele, Anti-Ziele

**Ziele**
- Layout, das bei jeder Fenstergröße funktioniert: Bereiche schrumpfen, klappen ein oder scrollen; kein Element
  bestimmt die Mindestbreite des Fensters.
- Neues Filter-Modell (Kategorien, „fehlt = passt überall“, Filter pro Figur) – der Kern der UX-Verbesserung.
- Galerie mit echten Seitenverhältnissen (justified rows) und Gruppenkarten mit eigenem Bild.
- Aktionen gehören zur Auswahl (Inspektor) statt in eine Button-Leiste.
- Drei wählbare Stil-Vorlagen + eigene Akzentfarbe.
- Minimaler Performance-Einfluss (siehe §8) – ausdrücklicher Nutzerwunsch.

**Nicht-Ziele (in diesem Projekt)**
- Smart-Thumbnail-Capture (Pose vermessen, Format wählen, Kamera automatisch ausrichten) → eigenes Folgeprojekt 3.
- Tag-Vorschlagssystem (aus Posendaten, Pfad/Name, Gruppen-Nachbarn lernen) → eigenes Folgeprojekt 2. Im Inspektor
  wird nur der Platz dafür vorgesehen.
- Web-Modul (`src/PoseBrowser.Web`, `assets/pose-web`) – entfällt.
- KK (net35) – entfällt.
- Einbettung in Global Search – entfällt.

**Anti-Ziele (wäre ein Fehlschlag, selbst wenn es technisch läuft)**
- Bestehende Daten (Tags, Gruppen, Positionen, Items, History) gehen verloren oder werden unlesbar für die alte DLL.
- Das Fenster ist im Leerlauf spürbar teurer als NGW-Fenster, oder Scrollen durch 10.000 Posen ruckelt.
- Filtern braucht weiterhin Umwege wie die heutige „ODER + Ausschlussliste“-Krücke.

## 3. Rahmenbedingungen

- **Klon:** neues Repo als Nachbarordner `H:/Dateien/Dokumente/Repos/HS2-Sandbox-PoseBrowserNext`, geklont vom
  aktuellen `HEAD` (`3393038`). Die uncommitteten Änderungen im Original betreffen nur das Web-Modul und werden nicht
  übernommen. Andere Module der Suite bleiben im Klon unangetastet (nur PoseBrowser wird umgebaut).
- **Ziele/Spiele:** net472-Targets – HS2 (Haupt-Testziel), KKS, AI (AI-Shoujo). KK-Target und alle net35-Rücksichten
  (`Net35Compat`, `.cursor/rules/cross-game-posebrowser.mdc`) entfallen für den PoseBrowser; `LangVersion latest`
  und moderne C#-Mittel sind erlaubt. Spielspezifisches weiter über `#if HS2 / KKS / AI`.
- **Daten-Kompatibilität:** gleiche Plugin-GUID (`com.hs2.sandbox.posebrowser`), gleiche Dateien in
  `BepInEx/config/com.hs2.sandbox/` (`pose_tags.tsv`, `pose_groups.tsv`, `pose_items.tsv`,
  `pose_browser_character_config.json`, `pose_stash.json`, `pose_browser_filter_presets.json`). Neue Informationen
  nur in **zusätzlichen** Dateien; die alte DLL muss weiterhin mit den Daten arbeiten können (Rückweg).
  Ausnahme History: neues, sparsameres Format in neuer Datei; die alte `pose_browser_history.json` (≈10 MB) wird
  beim ersten Start einmalig übernommen und bleibt unverändert liegen.
- **Pose-Dateiformat** (`【pose】`, Version 101, PNG + angehängte Daten, `.dat` ohne Bild) bleibt unverändert.
- **Unabhängig von NGW:** keine Referenz in eine der beiden Richtungen (siehe §7).

## 4. Ansätze (wie gebaut wird)

1. **IMGUI mit eigener Layout-Engine und eigenem Komponenten-Kit** – *gewählt.* Wie NGW und der bisherige
   PoseBrowser, aber ohne `GUILayout`: ein eigener Messen-dann-Verteilen-Schritt (Rect-basiert), virtualisierte
   Galerie, Komponenten im NGW-Stil. Bewährt in dieser Umgebung, passt zur Suite, Skalierung einfach. Grenzen: echte
   Hintergrund-Unschärfe teuer, Animationen von Hand.
2. **uGUI (Canvas) komplett im Code** – echte GPU-Batches, Masken, Blur-Shader, App-Gefühl; aber viel mehr Code,
   fummeliges Zusammenspiel mit Studios Canvases/Eingabe, fremde Technik in der Suite.
3. **Hybrid** (Galerie als Canvas, Rest IMGUI) – Performance dort, wo sie zählt, aber zwei Systeme in einem Fenster
   (Eingabe, Fokus, Skalierung doppelt).

Der Nutzer hat die Wahl dem Builder überlassen („mach das, was sinnvoller ist, beachte die Performance“).
Gewählt wurde 1, weil das Kernproblem der Layout-Aufbau ist, nicht die Render-Technik; die Performance-Anforderungen
in §8 machen IMGUI hier ausreichend sparsam.

## 5. Fenster-Aufbau (vom Nutzer gewählt: Variante C, drei Spalten)

```
┌ ◐ Poses ············· [● Mia] [John] ··· ↶ ↷ ⋯ ┐
│ FILTER      │ GALERIE                    │ INSPEKTOR    │
│ ⌕ Suche     │ ▭ ▭▭ ▭▭▭▭(Gruppe ▦2) ▭      │ [Auswahl|History|Stash|Items|Chars]
│ Presets     │ ▭▭▭ ▨ ▭                    │ großes Bild  │
│ Haltung …   │ └ ausgeklappte Gruppe ┘    │ Name, Tags   │
│ Ort … ☑univ │                            │ Aktionen     │
│ Ordner-Baum │                            │              │
└─────────────┴────────────────────────────┴──────────────┘
```

**Kopfzeile:** Icon + Titel, Figuren-Reiter (wessen Filter gilt, siehe §6.3), Undo/Redo, „⋯“-Menü (Neue Pose
speichern, Import, Export, Thumbnails aufnehmen, Datei-Reparatur, Tag-Kategorien bearbeiten, Einstellungen, Hilfe).
Elemente, die nicht passen, wandern ins „⋯“-Menü statt das Fenster zu verbreitern.

**Linke Spalte (Filter):** Suchfeld (optional Regex), Filter-Presets (kompakte Liste), Tag-Kategorien als Chips mit
Trefferzahl, Schalter „auch universelle“ je Kategorie mit dieser Eigenschaft, Umschalter Filter-pro-Figur
automatisch/manuell, Ordner-Baum (Alle Posen / Nur Wurzel / Ordner; Ordner anlegen/umbenennen/löschen/exportieren
per Kontextmenü). Einklappbar.

**Mitte (Galerie):** siehe §6.4.

**Rechte Spalte (Inspektor) mit Tabs:**
- *Auswahl* – kontextabhängig:
  - eine Pose: großes Bild, Name (umbenennbar), Pfad, Tags direkt bearbeiten (Chips + Hinzufügen), Favorit-Stern,
    Hauptaktion **Anwenden**, dazu Aktualisieren (optional mit neuem Thumbnail), Items, „⋯“ (Verschieben, Kopieren,
    Hier duplizieren, Pfad kopieren, Exportieren, Löschen mit Backup). Platz für spätere Tag-Vorschläge.
  - mehrere Posen: Anzahl, Sammel-Tags (Tag-Abdeckung „alle/einige/keine“ wie heute), **Auf Figuren verteilen**
    (Mehrfach-Anwendung nach Chars-Listen), Gruppieren (mit Namensvorschlag), Thumbnails aufnehmen, Exportieren,
    Verschieben/Kopieren, Löschen.
  - eine Gruppe: Gruppenbild, Name, Gruppen-Tags, **Auf Figuren anwenden**, Positionen speichern/löschen,
    Schalter relative Position/Körpergröße/Objekt-Skalierung, Gruppenbild aufnehmen, Mitglieder-Thumbnails,
    Exportieren, Auflösen.
- *History* (Undo/Redo pro Figur, Sprung zu Eintrag), *Stash*, *Items*, *Chars* (Prioritätslisten) – Funktion wie
  heute, neu gestaltet. Der Stash behält seinen Hotkey für ein schwebendes Fenster.

Beide Seitenspalten sind einklappbar; mit beiden eingeklappt entsteht die schmale „Mini“-Nutzung (ersetzt die
Layouts List/Mini). Spaltenbreiten per Ziehen, gespeichert.

## 6. Verhalten

### 6.1 Tag-Kategorien
- Jeder Tag gehört zu genau einer Kategorie. Startbelegung (aus den vorhandenen Tags abgeleitet, editierbar):
  Haltung (Standing, Sitting, Lying, Kneeling, Leaning, Hanging), Ort (Floor, Bed, Sofa, Chair, Table, Pole),
  Tätigkeit (Posing, Dancing, Combat, Sport, Yoga, Bathing, Hug, Carrying, Walking, Talking, Kissing, Sex, Oral,
  Penetration, Masturbation, Fingering …), Requisit (Phone, Dildo), Geschlecht (Male, Female), Sonstige (alles
  Nicht-Zugeordnete).
- Gespeichert in neuer Datei `pose_tag_categories.tsv` (Tag → Kategorie; Kategorie-Reihenfolge, Eigenschaften).
  Die Tags selbst bleiben unverändert in `pose_tags.tsv` / Gruppen-Tags in `pose_groups.tsv`.
- **Änderung 2026-12-01 (Nutzer):** Filter sind standardmäßig exklusiv; „fehlt = passt überall“ ist für keine Kategorie
  mehr Standard (alte Dateien werden einmalig umgestellt), bleibt aber im Kategorien-Editor einschaltbar. Neu: ein
  Häkchen im Kategorie-Kopf wählt alle Tags der Kategorie als ODER („irgendein Ort“). Die Ort-Tag-Bereinigung entfällt.
- (ursprünglich) Kategorie-Eigenschaft **„fehlt = passt überall“** – an für Ort (Nutzer bestätigt:
  „kein Tag heißt überall“). Geschlecht: aus (Nutzerentscheidung 2026-12-01 — ungetaggte Posen sollen beim Male/Female-Filter nicht mitkommen; im Kategorien-Editor einschaltbar).
- Bearbeiten: Dialog „Tag-Kategorien“ im „⋯“-Menü (Tags zwischen Kategorien verschieben, Kategorien
  anlegen/umbenennen/sortieren, Eigenschaft setzen).

### 6.2 Filtern
- Innerhalb einer Kategorie ODER, zwischen Kategorien UND. Klick = muss, Rechtsklick = darf nicht (rot), erneuter
  Klick = neutral.
- Jeder Chip zeigt die Trefferzahl, die bei Hinzunahme entstünde; Chips mit 0 Treffern ausgegraut.
- Bei „fehlt = passt überall“-Kategorien: Posen ohne Tag dieser Kategorie zählen als Treffer und sind in der Galerie
  dezent als „universell“ markiert; Schalter „auch universelle“ blendet sie aus.
- Gruppen: wie heute über effektive Tags (Pose-Tags ∪ Gruppen-Tags).
- Textsuche (Name + Pfad, optional Regex), Ordner-Auswahl, „nur mit/ohne Thumbnail“, „nur/ohne Gruppen“ bleiben.
- Presets speichern den kompletten Filterzustand (inkl. Kategorien); die bestehende Preset-Datei wird gelesen
  (altes ODER/UND-Format wird beim Laden bestmöglich ins Kategorie-Modell übersetzt).
- **Einmalige Bereinigung** (Menüpunkt, mit Vorschau und Bestätigung, ändert nichts ohne Zustimmung): Posen, die alle
  üblichen Ort-Tags gleichzeitig tragen (z. B. Sitting+Bed+Chair+Sofa), verlieren die Ort-Tags → „passt überall“.
- Sortierung: Zuletzt benutzt, Geändert, Erstellt, Name; auf-/absteigend.

### 6.3 Filter pro Figur
- Jede Studio-Figur hat ihren eigenen Filterzustand. Kopfzeilen-Reiter zeigen die gewählten Figuren und welche gerade
  „aktiv“ ist.
- Modus (Schalter im Filter-Panel): **automatisch** – Klick auf eine Figur in Studio aktiviert ihren Filter;
  **manuell** – nur über die Reiter. (Nutzerentscheidung: beides, umschaltbar.)
- Gebunden an die Figur, nicht ans Geschlecht (Nutzer verwendet bewusst weibliche Posen bei Männern u. ä.).
- Persistenz: während der Szene pro Figur (dicKey); zusätzlich gemerkt pro Figurenname, damit dieselbe Figur in einer
  anderen Szene ihren letzten Filter wiederbekommt. *(Builder-Entscheidung, siehe §10.)*

### 6.4 Galerie
- Justified rows: jede Zeile füllt die Breite, Höhe passt sich an; Zielhöhe per Zoom-Regler/Strg+Mausrad.
- Echtes Seitenverhältnis jedes Thumbnails (aus PNG-Kopf, ohne das Bild zu laden). Ohne Thumbnail (`.dat` oder
  fehlend): gestalteter Platzhalter, Seitenverhältnis 1:1. (Heute sind ~99 % der PNGs quadratisch, weil das
  Aufnahme-Tool quadratisch erzwingt – die Galerie muss trotzdem jedes Format korrekt zeigen.)
- Gruppen = **eine Karte** mit eigenem Gruppenbild (Platzhalter, solange keins aufgenommen wurde), Badge mit
  Mitgliederzahl. Klick klappt die Mitglieder als eigene Zeile direkt unter der Zeile der Gruppenkarte auf
  (mehrere Gruppen gleichzeitig aufklappbar). Eine Gruppe erscheint, sobald sie oder eines ihrer Mitglieder den
  Filter erfüllt (wie heute).
- Klick = auswählen + anwenden (wie heute); Rechtsklick = nur anwenden; Strg/Shift = Mehrfachauswahl; Checkbox beim
  Überfahren = auswählen ohne Anwenden. Klick auf Gruppenkarte wählt die Gruppe (Inspektor zeigt Gruppen-Aktionen),
  Doppelklick wendet die Gruppe auf die Figuren an.
- Name unter dem Bild oder als Overlay (abhängig von der Stil-Vorlage), Favorit-Stern, Tags beim Überfahren.

### 6.5 Gruppenbild
- Aufnahme über das bestehende Thumbnail-Aufnahme-Werkzeug (Core `ThumbnailCaptureSession`, unverändert) aus dem
  Gruppen-Inspektor: Gruppe anwenden, Rahmen setzen, aufnehmen.
- Gespeichert als PNG unter `BepInEx/config/com.hs2.sandbox/pose_group_thumbs/<groupId>.png`. Im ZIP-Export als
  optionaler Eintrag; Import kommt ohne ihn aus. *(Builder-Entscheidung, siehe §10.)*

### 6.6 Übernommene Funktionen (Logik wie heute, Oberfläche neu)
Anwenden inkl. ExtendedSave-Hook, HS2PE/KKPE-Einbettung, Heelz-Tag-Regeln + Heelz-Control-Fenster, Animation
einfrieren (Option), History, Stash, Mehrfach-Anwendung mit Chars-Listen und Gender-Regeln, Gruppen inkl. relativer
Positionen/Höhen/Skalierung, Pose-Items, ZIP-Import (v2–7, Vorschau) und -Export (v5+, Baum-Packs), Speichern/
Aktualisieren/Umbenennen/Verschieben/Kopieren/Löschen mit `!_AutoBackup`, Thumbnail-Aufnahme (Einzeln, Auto,
Gruppen-Mitglieder), Datei-Reparatur, Hotkeys (BepInEx KeyboardShortcut), HS2Wiki-Hilfeseiten.

### 6.7 Entfällt
Layouts List/Mini (ersetzt durch eingeklappte Spalten), Seiten-Navigation (Paginierung), alle KI-Teile (Index-Pane,
AiSearch, AiLinkFolder, `StudioAiInterop`, Link-Ordner `_pose_links.json`), Web-Modul, separate angedockte Fenster,
Update-Prüfung (bis der Klon einen eigenen Release-Kanal hat), Minimieren-Chip (Fenster ist frei skalierbar; Hotkey
zum Ein-/Ausblenden bleibt).

## 7. NGW-Anbindung (liegt komplett im PoseBrowser)
- Nutzerwunsch: Option und „Hijack“ gehören in den PoseBrowser, damit veröffentlichte PoseBrowser-Nutzer es mit dem
  **unveränderten, öffentlichen NGW** nutzen können. NGW wird dafür nicht angefasst.
- Umsetzung: Ist NGW geladen (BepInEx-GUID `zolteq.nextgenworkspace`), setzt der PoseBrowser per Harmony einen Prefix
  auf `NextGenWorkspace.GlobalSearchBridge.OpenTab(string)` (vorhanden seit der Original-NGW 1.1.3; NGWs Posen-Button
  ruft `OpenTab("Poses")`). Bei `tab == "Poses"` und eingeschalteter PoseBrowser-Einstellung
  **„NGW-Posen-Button öffnet PoseBrowser“** (Standard: an) wird der PoseBrowser umgeschaltet und der Originalaufruf
  übersprungen; sonst läuft NGW unverändert. Typ/Methode per Name gesucht; fehlt etwas, wird einmal geloggt und nichts
  gepatcht.
- Bekannte Grenze: NGW zeigt den Posen-Button nur, wenn Global Search installiert ist und eine Figur gewählt ist –
  ohne Global Search gibt es keinen Button zum Umleiten (kein Ziel dieses Projekts).
- Studio-Toolbar-Button des PoseBrowsers bleibt.

## 8. Performance (harte Anforderungen)
- Geschlossen: kein `OnGUI`-Durchlauf, keine Per-Frame-Arbeit außer Hotkey-Abfrage.
- Offen, im Leerlauf: keine Speicher-Allokationen pro Frame; kein `GUILayout`; Layout nur neu berechnen, wenn sich
  Größe, Filter, Daten oder Zoom ändern; Repaint-Arbeit auf sichtbare Elemente beschränkt.
- Galerie virtualisiert: nur sichtbare Zeilen (+ kleiner Puffer) werden gemessen und gezeichnet; Zeilen-Layout für
  alle Treffer gecacht und nur bei Änderungen neu gebaut.
- Bibliothek einlesen im Hintergrund (Dateiköpfe, PNG-Größe) mit persistentem Index-Cache auf Platte, inkrementell
  aktualisiert; Studio bleibt beim Öffnen flüssig.
- Thumbnails: nur für sichtbare + vorausliegende Karten laden; Dateilesen im Hintergrund, Dekodieren auf dem
  Hauptthread mit Zeitbudget pro Frame; auf Anzeigegröße verkleinert; LRU-Obergrenze; beim Schließen freigeben.
- Filter-Neuberechnung bei 10.000 Posen < 10 ms (vorberechnete Tag-Bitsets o. ä.).
- Ziel: offenes Fenster im Leerlauf nicht teurer als ein NGW-Fenster vergleichbarer Größe.

## 9. Stil-Vorlagen und Einstellungen
- Drei Vorlagen, umschaltbar (vom Nutzer gewünscht: alle drei zur Auswahl):
  1. **Graphit** – NGW-Familie (dunkelgrau, runde Ecken, Lucide-Icons), eigener Akzent (Standard warm/orange).
  2. **Glas** – halbtransparente Flächen, weiche große Rundungen, leuchtende Auswahl (ohne Hintergrund-Unschärfe;
     Unschärfe ggf. später als Option).
  3. **Galerie/Editorial** – fast schwarz, kaum Rahmen, Namen als Overlay auf dem Bild, kantig, kräftiger Akzent.
- **Akzentfarbe** frei wählbar (Farbwähler), unabhängig von der Vorlage.
- Alle Farben/Radien/Abstände kommen aus einem zentralen Stil-Objekt (Design-Tokens), nicht fest im Code.
- Eigene Einstellungen (unabhängig von NGW): Vorlage, Akzent, UI-Skalierung, Zeilenhöhe, Spaltenbreiten/
  eingeklappt, Filter-pro-Figur-Modus, Anwenden-Optionen (Animation einfrieren, Gruppen-Position/Höhe/Skalierung),
  Auto-Capture-Verzögerung, History-Länge, Plugin-Kompatibilität (Heelz, PE). UI-Zustand in der Options-Datei,
  Hotkeys und Grundoptionen in der BepInEx-Config. Einstellungen als eigene Ansicht über das „⋯“-Menü.
- Lucide-Icons als eingebettete Ressourcen im PoseBrowser (nicht aus NGW geladen).

## 10. Vom Builder entschieden (zur Prüfung)
- Bauweg IMGUI + eigene Layout-Engine (Nutzer hat die Wahl delegiert).
- Klon-Ort, Klonen vom `HEAD` ohne die uncommitteten Web-Änderungen. Im Klon wird `origin` in `upstream`
  umbenannt, damit nichts versehentlich ins Original-Repo gepusht wird; gepusht wird nur auf Anweisung.
- Klick auf eine Pose wendet sie weiterhin sofort an (heutiges Verhalten, vom Nutzer nicht beanstandet).
- AI-Shoujo-Target bleibt neben HS2 und KKS (gleiche .NET-Version); getestet wird primär HS2.
- Filter pro Figur zusätzlich pro Figurenname gemerkt.
- Gruppenbilder als PNG im Config-Ordner + optional im ZIP.
- Update-Prüfung und Minimieren-Chip entfallen.
- Doppelklick auf Gruppenkarte = Gruppe anwenden.
- Startbelegung der Tag-Kategorien wie in §6.1.

## 11. Dem Builder überlassen
Interne Architektur (Trennung Daten/Logik/Oberfläche, Namensräume, Dateiaufteilung), konkrete Layout-Engine,
Komponenten-Kit, Datenformat der neuen Dateien, Index-Cache-Format, Tokens der drei Vorlagen im Detail,
Tastatur-Bedienung der Galerie, Animationen, Reihenfolge der Umsetzung.

## 12. Folgeprojekte
- **Projekt 2 – Tag-Vorschläge:** lernt aus vorhandenen Tags; Quellen Posendaten (Gelenkwinkel/IK-Ziele → Haltung,
  Ähnlichkeit zu getaggten Posen), Pfad/Name (Ordner-Tag-Korrelation), Gruppen-Nachbarn; Vorschläge mit Begründung,
  Übernahme nur per Klick. Dazu ein Schnell-Tag-Modus für ungetaggte Posen.
- **Projekt 3 – Smart-Capture:** Pose vermessen, passendes Format (hochkant/quer) wählen, Kamera automatisch
  ausrichten; freie Seitenverhältnisse beim Aufnehmen.
