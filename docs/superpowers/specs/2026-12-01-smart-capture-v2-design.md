# Smart Capture — Runde 2 (kurzes Design)

Stand: 2026-12-01 · Basis: `2026-12-01-smart-capture-design.md` · Branch `smart-capture`

## Warum
Erste echte Nutzung (Gruppen-Thumbnails, Promo-Bilder) hat zwei Fehler gezeigt, und der Nutzer will die Kamera vor dem
Lauf sehen und einstellen können sowie Figuren, die in die Aufnahme-Kamera schauen.

## Fehler
1. **Gruppenkarten behalten ihr altes Format.** `GalleryView` merkt sich das Seitenverhältnis pro Gruppe; das Vergessen
   (`ForgetGroupImage`) ruft niemand auf. Fix: Wird ein Gruppenbild geschrieben (manuell, Smart Capture, Pack-Import),
   vergisst die Galerie das gemerkte Format.
2. **Einfarbig ist deckend.** Die Partner bekommen die Studio-Silhouettenfarbe der Figur (Alpha meist 1). Fix:
   Deckkraft höchstens 50 % (Alpha = min(eigenes Alpha, 0,5)). Studio stellt Silhouetten-Transparenz dar (Nutzer bestätigt).
3. **Übersetzung speichert Nicht-Übersetzungen.** Liefert AutoTranslator den Originaltext zurück (nur Leerzeichen
   verändert, weiter japanisch/chinesisch), wird das als fehlgeschlagen behandelt: nicht gespeichert, beim nächsten
   Start erneut versucht. Vorhandene solche Einträge werden beim Laden verworfen.
4. **Kamera nach einem Lauf:** prüfen, ob ein Lauf die Studio-Kamera verstellt (Beobachtung bei den Promo-Aufnahmen);
   nur fixen, wenn es sich bestätigt.

## Neu
5. **Kamera-Einstellungen mit Vorschau im Start-Dialog.**
   - Schieberegler: seitlicher Winkel, Neigung, Rand (dieselben Einstellungen wie im Settings-Abschnitt).
   - Vorschau: der erste Eintrag des Plans genau so, wie er aufgenommen würde (Pose angewendet, andere Figuren
     ausgeblendet, Format und Ausschnitt berechnet). Pfeile blättern durch die Einträge, bei Gruppen auch durch
     Gruppenbild und Mitgliederbilder. Regler-Änderungen rendern die Vorschau neu (gedrosselt).
   - Die Vorschau nutzt denselben Szenen-Schnappschuss wie ein Lauf: „Abbrechen“ stellt alles wieder her, „Start“
     übernimmt nahtlos.
6. **Augen schauen zur Aufnahme-Kamera** (Option im Start-Dialog, Standard an).
   - Nur die Augen (Nutzer: „der Kopf ist Teil der Pose“). Augen-Blickmodus „Adjust“, Blickziel = Position der
     Aufnahme-Kamera für genau dieses Bild (nicht die Spielkamera). Bei Gruppen schaut auf jedem Bild jede sichtbare
     Figur in die Kamera.
   - Reihenfolge: Rahmen berechnen (Kopf bewegt sich nicht, also bleibt er gültig) → Blickziel setzen → kurz warten,
     bis die Augen da sind → aufnehmen.
   - Der Schnappschuss sichert Blickmodus und Blickziel jeder Figur und stellt sie danach wieder her.

## Nicht in dieser Runde
- Pixel-Kontrolle (Ansatz C), Kopf mitdrehen.
