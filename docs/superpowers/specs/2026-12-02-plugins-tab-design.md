# Plugins tab, Heelz integration, History + Stash merged — design

Approved in conversation 2026-12-02.

## Why
The right column is getting crowded, and the Heelz Control window feels old and clumsy (grey Unity look, two
overlapping switches per character, a separate tag-picker window). Plugin integrations are scattered over the
settings dialog and the Configuration Manager.

## What
1. **Tabs:** Selection · History · Items · Chars · Plugins (five, as before). Two tab rows were considered and
   rejected (rows jump, harder to scan).
2. **History + Stash merged** into the History tab:
   - top: "Stash selected character" (+ floating-window button), then the stash entries (★, pinned), then
     "Remove an entry after applying it" and "Clear the stash…";
   - below: undo/redo, restore options and the automatic history per selected character as before;
   - new: a ★ button on a history row copies that state into the stash.
   - The floating stash window and its hotkey stay.
   - Saved tab index is migrated once (old Stash tab → History, Items/Chars shift by one).
3. **Plugins tab:** one collapsible card per known plugin with status (found / missing), what the Pose Browser
   does with it and its settings:
   - **Heelz** (HS2/AI only): per character in the scene a row with name, shoes/heel status and a segmented
     switch **Auto | On | Off**; below, the rules "Heels off for" / "Heels on for" as tag chips with the same
     add-tag field as the inspector (suggestions from known tags).
   - **HS2PE / AIPE / KKPE:** "Save breast/butt physics into poses".
   - **NextGenWorkspace:** "Its Poses button opens the Pose Browser".
   - **XUnity AutoTranslator:** "Translate Japanese/Chinese names", "Show translated names".
   - The settings dialog's Integration section is replaced by a button that opens the Plugins tab.
4. **Heelz mode model** — one switch replaces Default/On/Off + "Auto":
   - Auto = tag rules decide (override Default until a rule sets On/Off, auto enabled).
   - On / Off = pinned (override ForceOn / ForceOff, auto disabled: rules leave it alone).
   - Legacy state "auto disabled, override Default" shows as Auto; choosing a mode normalises it.
5. **Heelz Control window removed.** Its hotkey ("Toggle Heelz Control window") opens the browser on the
   Plugins tab with the Heelz card open (and closes it when that is already showing).
6. **Radial menu** (HS2/AI, Heelz found): the "Restore window" slot becomes **Heelz**:
   - left click: toggle the selected characters — if any of them currently has heels active, all go Off,
     otherwise all go On; this pins (rules don't override it on the next pose).
   - right click: restore the window on the Plugins tab with the Heelz card open.
   - Restoring the window is still a click on the logo. Without Heelz (or on KKS) the slot stays "Restore".
7. **Handbook:** stash/history pages merged, new "plugins" page (Heelz), minimize page mentions the Heelz slot;
   context "?" on the Plugins tab.

## Engine-free, tested
- `HeelzModes`: state ⇄ mode mapping and the radial toggle target.
- `InspectorTabs.Migrate(oldIndex, version)`; `NextOptions` stores the tab layout version.
- `PoseBrowserStash.AddSnapshot` for the ★ from history (stash file format unchanged).

## Not in scope
A general restyle of the rest of the UI.
