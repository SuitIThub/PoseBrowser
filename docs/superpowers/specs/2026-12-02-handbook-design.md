# PoseBrowser Next — Nachschlagewerk (Projekt B, kurzes Design)

Stand: 2026-12-02 · Basis: Branch `browser-polish`

## Entscheidungen (Nutzer)
- Natives Handbuch im Pose Browser, **nicht** mehr über das HS2Wiki-Framework.
- Öffnet in der **mittleren Spalte** (wie die Tag-Prüfansicht): links Inhaltsverzeichnis mit Suche, rechts die Seite.
- „Help“ im Menü und „?“ in der Kopfzeile; kleine „?“-Symbole an wichtigen Stellen springen zur passenden Seite.
- Bilder: echte Aufnahmen mit nummerierten Markierungen, als JPG in die DLL eingebettet; **NSFW erlaubt**
  (Studio ist von Natur aus NSFW).
- Gliederung: 22 Seiten (Erste Schritte … Zusammenspiel mit NGW/Heelz/HS2PE), vom Nutzer bestätigt.

## Meine Entscheidungen
- Inhalt als eine eingebettete Text-Datei `handbook.md` (eigenes kleines Format: `# id | Titel`, Absätze, `- ` Listen,
  `**fett**`, `![bild.jpg]`, `> Tipp`), Parser und Suche engine-frei mit Tests. Sprache: Englisch (wie die Oberfläche).
- Ein Test prüft, dass jedes referenzierte Bild existiert und jede Seiten-Id, auf die ein „?“ springt, existiert.
- HS2Wiki-Registrierung wird im Pose Browser nicht mehr aufgerufen (Datei bleibt in Core, andere Module nutzen Core).
- KK/KKS: dasselbe Handbuch; Smart-Capture-Seite nennt die HS2/AI-Beschränkung.
