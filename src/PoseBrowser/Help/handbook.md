# start | Getting started
Pose Browser Next shows every pose file under **UserData/studio/pose** as a gallery. You find poses with tags, folders and search, apply them to the characters you selected in Studio, and keep the library tidy with tags, groups and automatic thumbnails.

Open it with the **mannequin button** in Studio's left toolbar. The window remembers its size, position and layout.

![overview.jpg]
1. **Title** — drag the header to move the window; drag any edge or corner to resize it.
2. **Character tabs** — the characters currently selected in Studio. The highlighted tab is the character whose filter set is shown (see Search & filters).
3. **Window buttons** — mirror the pose of the selected characters (left and right swap), undo / redo the last pose change, show or hide the filter and inspector columns, this handbook (?), minimize to the floating logo, the main menu (…), close.
4. **Filter column** — search, presets, tag filters, view options and the folder tree.
5. **Gallery bar** — number of poses in view, save a new pose, select all / invert / none, previous / next pose, zoom.
6. **Gallery** — the poses in view, in their real image format. Group cards hold several poses.
7. **Inspector** — details and actions for the selection, plus the History (with the stash), Items, Chars and Plugins tabs.

## The first start
On the first start the browser reads the whole library once and builds an index. This runs in the background; the gallery fills while it works. Later starts only re-read files that changed.

> Tip: almost every button explains itself — hover it for a tooltip. The **?** buttons open the matching page of this handbook.

# gallery | Gallery & selection
The gallery shows the poses of the current folder and filters, row by row, each in its real format (portrait, square or landscape).

![gallery.jpg]
1. **Selected poses** — a red frame and a check mark.
2. **Count** — poses in view and how many are selected.
3. **Select all / invert / none** — work on what the gallery shows (see Selecting many below).
4. **Previous / next pose** — steps through the view in order and applies the pose to the selected characters.
5. **Zoom** — makes the rows taller or shorter; Ctrl + mouse wheel over the gallery does the same.
6. **Inspector** — with several poses selected it offers actions for all of them.

## Mouse
- **Click** a pose: select it and apply it to the characters selected in Studio.
- **Ctrl + click** or the check box in the corner: add or remove a pose from the selection without applying it.
- **Shift + click**: select everything between the last clicked pose and this one.
- **Group cards** open with the arrow in the lower right corner; see Groups.

## Selecting many
Three buttons in the gallery bar, left of previous / next:
- **Select all** (double check mark) — every pose and group card the gallery shows.
- **Invert** — what is shown and selected gets deselected, the rest of the view selected; a selection hidden by the filters stays.
- **Select none** (dashed square) — clears the selection.

> Tip: the previous / next buttons and the matching hotkeys always work on what the gallery shows, in this order — set a folder and filters first, then step through.

# filters | Search & filters
The filter column decides which poses the gallery shows. Everything combines: folder, search text, tags and view options.

![filters.jpg]
1. **Search** — matches pose names and paths, also translated names. A small icon on the right switches to regular expressions.
2. **Character filter** — every Studio character has its own filter set. **Auto** follows the character you select in Studio; **Manual** keeps the current one. The character tabs in the header switch sets by hand.
3. **Clear filters** — appears when anything is filtered.
4. **Presets** — saved filter sets. **+** saves the current filters; right-click a preset to rename or delete it.
5. **Suggestions** — opens the tag-suggestion review (see Tag suggestions).
6. **Capture** — Smart Capture for the selection or the whole view (see Smart Capture).
7. **Untagged** — also show poses without any tag.
8. **Included tag** (red) — a click includes a tag. The number on each chip tells how many poses would be left.
9. **Excluded tag** (crossed out) — a right-click excludes a tag.
10. **Show** — any pose / only with image / only without image; any / only groups / no groups; **Favourites only** shows just the poses marked with the star (the number is how many favourites there are).
11. **Sort** — by name, last used, changed or created; the arrow flips the direction.

## How tags combine
- Tags of the **same category** are OR-ed: *Sitting* or *Kneeling*.
- Different **categories** are AND-ed: (*Sitting* or *Kneeling*) and *Sofa*.
- A category can be set to **missing tag = fits anywhere**: a pose without any tag of that category then matches every tag of it. Useful for places — a pose without a place tag fits on any furniture.
- Excluded tags remove poses that carry them.
- For such a category the filter column shows **Include “fits anywhere”**: turn it off to see only poses that really carry the tag. Poses that only fit because they have no tag of the category get a ∞ mark.

# folders | Folders
The folder tree at the bottom of the filter column mirrors **UserData/studio/pose**.

![folders.jpg]
1. **All poses** — every pose of the library, ignoring folders.
2. **Root only** — only the poses directly in the pose folder.
3. **New folder** — creates a folder inside the current one.
4. **Folder menu** (right-click a folder) — new folder inside, rename, export the folder as ZIP, delete (only when empty).

Folders open and close with the small arrow. **Include subfolders** below the tree decides whether a folder also shows the poses of its subfolders. Japanese and Chinese folder names are shown translated when translation is on.

> Tip: poses are moved or copied between folders from the inspector (More actions → Move to folder / Copy to folder).

# apply | Applying poses
Select one or more characters in Studio's workspace, then click a pose. The browser applies it to every selected character.

![apply.jpg]
1. **Character tabs** — the characters selected in Studio.
2. **Studio selection** — select characters in the workspace on the right; Ctrl + click selects several.
3. **Apply group** — applies a whole group (see Groups).

## One pose, several characters
A single pose goes to every selected character.

## Several poses, several characters
With several poses (or a group) selected, **Apply to characters** distributes them over the selected characters:
- Poses tagged **Male** go to the next free male character of the **Chars** list, poses tagged **Female** to the next free female one (see Chars tab).
- Untagged poses take the next free character — in Chars-list order, then the remaining selected characters.
- With more characters than poses, the characters left over get the poses again, in turn.
- Without a Chars list the selected characters are used in selection order; Male/Female-tagged poses then only follow that order. Fill the Chars list when the sex matters.

## After applying
- **Heels**: the Heelz rules on the Plugins tab can switch heels off or on by pose tag (for example off for *Sitting*).
- The animation is stopped (speed 0) after applying when that option is on, so the pose stays exactly as saved.
- Every change is recorded in the **History** and can be undone.
- **Mirror**: the button left of undo / redo in the window header mirrors the current pose of the selected characters — left and right swap (FK and IK, the hand switches and hand shapes). It works on FK or IK poses, not on a running animation, and can be undone.
- Parts unchecked in Settings → *Pose parts to load* are never loaded (for example *Chest*, so the breasts stay on physics).

# inspector | Inspector: Selection
The Selection tab shows what you selected in the gallery: one pose, several poses or a group.

![inspector.jpg]
1. **Preview** — the thumbnail in its real format.
2. **Favourite and rename** — the star marks a favourite (see *Favourites only* in Search & filters); the pencil renames the pose (display name only).
3. **Apply** — applies the pose to the selected characters.
4. **Tags** — × removes a tag, the field below adds one (type, Enter). Suggested tags appear under SUGGESTED.
5. **Actions** — **Update** overwrites the pose from the scene, **Image** takes a new thumbnail (Smart Capture), **Items** opens the Items tab.
6. **More actions** — the menu below.

![inspector_menus.jpg]
- **Update pose, keep image** / **Update pose and capture a new image** — store the current pose of the first selected character into this file.
- **Move / Copy to folder**, **Duplicate**, **Rename file to match the name**, **Copy path**, **Export (ZIP)**, **Remove from group**, **Delete** (a copy goes to *!_AutoBackup* first).

## Several poses
![inspector_multi.jpg]
With several poses selected you can apply them to characters, add or remove tags for all of them at once (a tag shown filled is on every pose), make them a **Group**, take **Images**, mark them as **Favourite**, and move, copy, duplicate, export or delete them together.

# history | History & undo
Every pose change the browser makes is recorded per character. The History tab lists it, newest first, below the stash (see Stash).

![history.jpg]
- **Undo / Redo** at the top (also in the window header) step back and forth.
- **Click an entry** to restore that state.
- **Pose / Position / Rotation** choose what a click restores — for example only the pose, keeping where the character stands.
- *from …* shows which pose was replaced.
- The **★** on an entry (shown on hover) keeps that state in the stash.

The number of entries kept per character is set in the settings (History per character). The history survives restarts.

# stash | Stash
The stash is a clipboard for poses that are not saved as files: keep the current pose of a character, try other poses, and put the kept one back with one click. It sits at the top of the **History** tab.

![stash.jpg]
- Select **one** character in Studio and press **Stash selected character**.
- Click an entry to apply it to the selected characters.
- **Remove an entry after applying it** keeps the stash short.
- The **★** on a history entry puts that earlier state into the stash.
- The small button on the right opens the stash as its own **floating window**, which stays open when the browser is closed. It has its own hotkey.

# items | Items for a pose
Some poses need props — a chair, a glass, a phone. The Items tab links Studio workspace items to a pose so they can be loaded together with it.

![items.jpg]
- Select the pose, select the item(s) in the Studio workspace, then **Add selected workspace item(s)**.
- Items keep their position relative to the character, optionally attached to a body part.
- **Load** puts them back; choose whether **position**, **rotation** and **scale** are restored, and **As free item** to place an item freely instead of attaching it to the body part. Positions are adjusted to the character's body height.
- One item can be the **main item**. Smart Capture can load it for the thumbnail and remove it again afterwards.

# chars | Chars: character order
When several poses are applied at once, the Chars tab decides which character gets which pose.

![chars.jpg]
- **Load characters from the scene** adds the characters of the scene.
- The arrows change the order, × removes a character; the *F* / *M* button switches the sex of a slot.
- Male-tagged poses go to the first free male slot, female-tagged poses to the first free female slot; untagged poses take the next free character.
- Without this list the selected characters are used in selection order.
- **Remove characters not in the scene** cleans up the list.

# tags | Tags & categories
Tags describe a pose — posture, place, activity, props. They are stored next to the browser's settings, never in the pose files, so the files stay untouched.

## Tagging
- In the inspector type a tag and press Enter; × removes it.
- With several poses selected a tag is added to or removed from all of them.
- Group tags count for every member of the group.
- Tag suggestions do most of the work for you (see Tag suggestions).

## Categories
Main menu → **Tag categories…**

![tag_categories.jpg]
- Each category groups tags in the filter column (Posture, Place, Activity, Prop, Gender, Other …).
- The buttons on a category rename it, move it up or down, or delete it (its tags move to *Other*).
- **Missing tag = fits anywhere** — see Search & filters.
- **Right-click a tag** to move it to another category. **Add category** creates a new one.

# suggestions | Tag suggestions
The browser suggests tags for poses and groups. Nothing is tagged without your click.

Where suggestions come from:
- **Posture** (Standing, Sitting, Lying, Kneeling …) is read from the pose data itself — the skeleton, not the picture.
- **Gender** comes from the pose file.
- **Words** in folder and file names (also translated Japanese / Chinese names) become tag suggestions or new tags.
- **Similar poses** you already tagged teach the browser your own tags.

![suggestions.jpg]
1. **The tag** being reviewed and how many poses it is suggested for.
2. **Previous / next tag**.
3. **Apply** — tags all checked poses.
4. **Why** — the reason for this suggestion, e.g. *hips high, legs straight*.
5. **Check marks** — confident suggestions start checked. Click a tile to change it.

> Note: **Apply** also rejects every unchecked pose for this tag — it will not be suggested again. With nothing checked the button reads **Not this tag**. *Reset rejected suggestions* in the settings brings them back.

## In the inspector
Under **SUGGESTED** the inspector shows suggestions for the selected pose. **Left-click** adds the tag, **right-click** rejects it.

The minimum certainty and the whole feature can be set in the settings.

# groups | Groups
A group keeps poses together that belong together — a couple, a scene with three characters. The gallery shows a group as one card.

![groups.jpg]
1. **Group card** — shown with the group image in its real format.
2. **Member count**.
3. **Open / close** the group to see its members.
4. **Member images** — each member's own pose, the partners shown as see-through silhouettes.
5. **Apply group to characters** — puts every member pose on the selected characters (by Male / Female tag and the Chars list).
6. **Layout** — *Save positions* stores how the characters stand relative to the first pose; *Restore saved positions* puts them back when applying, optionally adjusted for body height and object scale. *No layout: back to own arrangement* — a group without saved positions puts the characters back where they stood before a group layout moved them, instead of leaving them where the previous group put them. Characters you moved yourself in between keep their place.
7. **Group tags** — count for every member.
8. **Capture** — group image plus one image per member (Smart Capture).

## Creating a group
Select two or more poses that are not in a group yet and press **Group** in the inspector.

![group_more.jpg]
**More actions** on a group: move or copy the whole group to a folder, export it as ZIP, select its poses, or **Ungroup**.

# capture | Smart Capture
Smart Capture takes thumbnails automatically. For every pose it applies the pose, measures the character, turns the camera so the whole body is in the frame and the face looks to the camera, picks the format (16:9, 1:1 or 9:16) and saves the image — without a click per pose.

It works on the **selected poses or groups** of the current view; with nothing selected, on everything in view. Start it with **Capture** in the filter column, **Image** in the inspector, or from the radial menu.

![capture.jpg]
1. **Plan** — how many images, poses and groups; entries that cannot be captured with the selected characters are skipped (hover the Capture button to see why).
2. **What to capture** — poses without image (*.dat*), poses with an old or own image, poses that were already auto-captured.
3. **Load main item** — single poses get their main item for the picture (see Items).
4. **Camera** — **anchor** (head, chest or hips: the body part the camera turns to), **format** (Auto picks the one the character fills most, or a fixed 16:9, 1:1 or 9:16), side angle (−180° to 180°: positive shows the face side, negative the other side, 180° is from behind), look from above (negative: from below), free margin and **zoom**. At zoom 1.0× the whole character is in the image; zooming in keeps the anchor in the image and lets the rest grow out of it — with the head as anchor the body leaves at the bottom, with the chest at the top and bottom.
5. **Wait per shot** — time for hair and clothes to settle; 1.5 s is recommended.
6. **Eyes look at the camera** — only the eyes turn to the capture camera; the head stays as the pose has it.
7. **Live preview** — exactly the image that will be taken.
8. **Browse** through the shots of the plan.
9. **Capture this** — takes only the shot in the preview with these settings and shows the next one; the dialog stays open, so every pose can get its own settings.
10. **Manual…** — frame the shots yourself (see below).
11. **Start** — captures the whole plan automatically.

![capture_progress.jpg]
While it runs the window steps aside; a small panel shows progress, the last image, **Pause** and **Cancel** (Esc). Afterwards the scene is put back exactly: camera, poses, positions, visibility, colours, eyes.

## Manual capture
**Manual…** hides the window and the dialog. The shot from the preview is set up and the Studio camera is placed where Smart Capture would put it; from there you steer the camera as usual. A frame shows what will be saved:
- **Format** — Auto (follows the character on the screen), 16:9, 1:1 or 9:16.
- **Auto-scale** — the frame follows the character. Drag a **corner** to resize it (the ratio stays) or the **border** to move it; that turns auto-scale off.
- **Capture** saves the image and goes straight to the next shot; **Skip** goes on without an image; **Cancel** (Esc) returns to the dialog. After the last shot the dialog comes back as well.

Manual images carry no mark: they count as own images, so an automatic run only replaces them when *poses with an old or own image* is ticked.

## Groups
A group needs as many selected characters as it has members (more are fine). It gets its group image plus one image per member with the partners as see-through silhouettes.

## Marks
Every automatic image carries an invisible mark in the PNG, so the browser knows what was auto-captured. *Reset auto-capture marks* in the settings makes all of them count as not captured again — no file is changed.

> Smart Capture needs HoneySelect 2 or AI-Shoujo. In Koikatsu Sunshine the classic capture frame is used.

# files | Saving & managing poses
## Save a new pose
Select the character in Studio and open the folder the pose should go to.

![save_pose.jpg]
1. **Save** — the button in the gallery bar (also main menu → **Save new pose…**).
2. **Name** — the name of the new pose.
3. **OK** — saves the pose of every selected character into the current folder (one file per character); Smart Capture takes the thumbnail.

## Update a pose
Inspector → **Update**: overwrites the pose file with the current pose of the first selected character — with or without a new image.

## Rename, move, copy, delete
- The pencil next to the name changes the display name; *Rename file to match the name* renames the file too.
- **Move / Copy to folder**, **Duplicate** and **Delete** are in *More actions*.
- Before a file is overwritten or deleted a copy goes to **UserData/studio/pose/!_AutoBackup**.
- Tags, groups and items follow a pose when it is renamed or moved inside the browser.

## Library tools
![main_menu.jpg]
- **Repair pose files…** scans every pose file for broken layouts (wrong extension, duplicated previews …) and rebuilds them. Originals are backed up.
- **Rescan library** reads the whole pose folder again — useful after changing files outside the game.

![repair.jpg]

# zip | Import & export
Poses travel as ZIP packs — with their thumbnails, tags, groups, group layouts and items.

- **Export**: *Export (ZIP)* in the inspector (poses or a group), *Export folder (ZIP)* in the folder menu, or *Export library (ZIP)* in the main menu.
- **Import**: main menu → **Import ZIP…**, pick the pack, then choose the folder it is imported into. The dialog shows what the pack contains first.
- Packs from older Pose Browser and Studio Sandbox versions can be imported.

# translation | Japanese & Chinese names
Many pose packs use Japanese or Chinese names. When **XUnity AutoTranslator** is installed, the browser translates these names:
- in the gallery, the inspector and the folder tree (the original stays in the tooltip and in the inspector),
- for the search — you can search for the English words,
- for tag suggestions — translated words become tag ideas.

Translations are cached, so each name is translated only once. Both options (translate, show translated names) are on the **Plugins** tab under XUnity AutoTranslator.

> If names stay untranslated, check that AutoTranslator itself translates game texts — the browser uses its online translation.

# minimize | Minimize & radial menu
The **–** button in the header shrinks the browser to a floating mannequin logo, so the scene is free.

![radial.jpg]
- **Click** the logo to bring the window back.
- **Drag** the logo to move it anywhere; its position is remembered.
- **Hover** the logo: a ring of buttons opens — restore window, Smart Capture of the current pose, next pose, redo, random pose, undo, previous pose, favourite.
- With **Heelz** installed (HS2/AI), the restore button becomes a **heels** button: click switches heels on or off for the selected characters (off if any of them wears heels, otherwise on — and pinned, see Plugins); right-click opens the browser on the Heelz settings. Restoring the window is then a click on the logo.

![radial_edge.jpg]
At a screen edge or corner the ring folds into a half or quarter circle, so every button stays on screen.

Opening the browser from the toolbar always shows the full window.

# hotkeys | Hotkeys
Every action can get a hotkey — none is set by default. Set them in the **Configuration Manager** (F1) → *Pose Browser · Keyboard shortcuts*. Hotkeys work while the browser is open or minimized (not while you type in a text field); *Toggle Pose Browser window*, the stash and Heelz also work while it is closed.

- **Next pose / Previous pose** — step through the view and apply.
- **Next / Previous browse target (folder step)** — select the next / previous pose without applying it.
- **Toggle Pose Browser window** — open or close.
- **Toggle minimize (PB chip)** — window ⇄ floating logo.
- **Undo / Redo pose change**.
- **Random pose** — a random pose of the view.
- **Toggle favourite** — for the current pose.
- **Smart capture current pose** — a new thumbnail of the current pose.
- **Open smart capture** — the Smart Capture dialog.
- **Focus search** — cursor into the search field.
- **Toggle tag review** — the tag-suggestion review.
- **Apply selected poses** — the selection onto the selected characters.
- **Mirror pose** — mirror the pose of the selected characters (left and right swap).
- **Toggle undocked pose stash** — the floating stash window.
- **Toggle Heelz Control window** — opens the browser on the Plugins tab with Heelz; press again to close it.

# settings | Settings
Main menu → **Settings…**

![settings1.jpg]
## Look
- **Graphite, Glass, Gallery** — three styles.
- **Accent colour** — colour picker or hex code; used for buttons, selection and the floating logo.
- **UI scale** — makes the whole window larger or smaller.

## Applying poses
- **Stop the animation (speed 0) when a pose is applied**.
- **History per character** — how many entries are kept.
- **Auto-capture delay** — the wait per Smart Capture shot (recommended 1.5 s).
- **Thumbnail resolution** — long side of the images Smart Capture saves (256–1024 px, default 512). Larger images stay sharp on big screens and high UI scales, but each pose file gets bigger. Existing images keep their size until they are captured again.

## Pose parts to load
One switch per FK part (Body, Neck, Chest, Right hand, Left hand, Hair, Skirt) and IK part (Body, Right arm, Left arm, Right leg, Left leg). An unchecked part is not loaded with any pose: it keeps the state the character has — its on/off switch and its bone values. Example: uncheck **FK Chest** and the breasts stay on physics, whatever the pose has saved. Undo and history entries always restore the complete state.

![settings3.jpg]
## Plugins
Settings for other plugins (Heelz, HS2PE, NextGen Workspace, translation) are on the **Plugins** tab; *Open the Plugins tab* goes there.

## Tag suggestions
Turn suggestions on or off, set the minimum certainty, reset rejected suggestions.

## Smart Capture
Side angle, look from above, margin, load main item, *Reset auto-capture marks*.

## Updates
- **Check for updates when Studio starts** — once per start the browser asks GitHub whether a newer release exists. If so, an **Update** chip with the new version appears at the top right of the window; click it to open the release page with the download.
- The installed version is shown below the switch.

# data | Data & files
The browser never writes tags or groups into your pose files. Its own data lives in **BepInEx/config/com.hs2.sandbox/**:

- **pose_tags.tsv**, **pose_tag_categories.tsv** — tags and categories.
- **pose_groups.tsv**, **pose_group_thumbs/** — groups, their layouts and group images.
- **pose_items.tsv** — items linked to poses.
- **pose_stash.json**, **pose_browser_history.v2.gz** — stash and history.
- **pose_char_filters.json**, **pose_browser_filter_presets.json** — character filters and presets.
- **pose_tag_suggest.tsv**, **pose_name_translations.tsv** — rejected suggestions and cached translations.
- **pose_browser_character_config.json**, **studio_character_priority.json** — the Chars order.
- **pose_browser_next_options.json** — window, look and layout.
- **pose_library_index.bin** — the library index (rebuilt automatically when deleted).

Backups of changed or deleted pose files: **UserData/studio/pose/!_AutoBackup**.

> Back up this folder together with your poses — tags and groups are worth hours of work.

# integration | Working with other plugins
- **NextGen Workspace** — its *Poses* button opens this browser (can be turned off on the Plugins tab).
- **Heelz** — heels per character and by pose tag (see Plugins & Heelz).
- **HS2PE** — breast and butt physics can be stored in poses and restored with them.
- **XUnity AutoTranslator** — translates Japanese and Chinese names (see Japanese & Chinese names).
- **KKAPI** — provides the toolbar button. Hotkeys are BepInEx shortcuts, set in the Configuration Manager.

# plugins | Plugins & Heelz
The **Plugins** tab in the right column lists the plugins the Pose Browser works with. Each card shows whether the plugin was **found**, what the browser does with it, and its settings — click a card's name to open or close it.

![plugins.jpg]
1. **Heelz card** — click the name to open or close it; *found* means Heelz is installed.
2. **Auto | On | Off** — the switch per character (see below).
3. **Heels off for poses tagged** — the off rules.
4. **Heels on for poses tagged** — the on rules.
5. **Other plugins** — HS2PE, NextGen Workspace, XUnity AutoTranslator, each with its settings.

## Heelz (HS2 / AI)
Every character in the scene has a row with its name, whether it wears shoes and heels (and the heel height), and one switch:
- **Auto** — the tag rules below decide whenever a pose is applied. The row shows *auto ·* and what is active right now.
- **On / Off** — pinned: heels stay on or off, the rules leave this character alone.

Below the characters are the rules:
- **Heels off for poses tagged** — for example *Sitting*, *Lying*.
- **Heels on for poses tagged** — for example *Standing*.
- Type a tag and press Enter, or pick one of the suggested tags; click a tag to remove it. When a pose matches both lists, *off* wins.

> The heels button of the radial menu (see Minimize & radial menu) switches the selected characters on or off and pins them. Right-click it to come back here.

Undo and history jumps reset characters on Auto to Heelz' own default; pinned characters keep their setting.

## Other plugins
- **HS2PE / AIPE / KKPE** — *Save breast/butt physics into poses*.
- **NextGen Workspace** — *Its Poses button opens this browser*.
- **XUnity AutoTranslator** — *Translate Japanese/Chinese names* and *Show translated names* (see Japanese & Chinese names).
