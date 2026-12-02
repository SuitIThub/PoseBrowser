# Pose Browser

A pose library for the Studio of **Honey Select 2**, **AI-Shoujo** and **Koikatsu Sunshine** (BepInEx 5 plugin).

Browse, filter and tag your saved poses as a gallery, apply them to one or several characters,
keep a history and a stash per character, link props to poses, and create thumbnails automatically
with Smart Capture. A complete handbook with pictures is built in (the **?** button in the window).

Originally part of [HS2-Sandbox](https://github.com/SuitIThub/HS2-Sandbox); developed here on its own since 2026-12.

## Download

| Game | File |
|------|------|
| Honey Select 2 | `HS2Sandbox.PoseBrowser.dll` |
| AI-Shoujo | `AISandbox.PoseBrowser.dll` |
| Koikatsu Sunshine | `KKSSandbox.PoseBrowser.dll` |

Get the DLL for your game from the [releases](../../releases) and put it into `BepInEx/plugins/`.
The file names and plugin IDs are unchanged from the HS2-Sandbox builds, so settings, hotkeys and pose data carry over —
replace the old DLL rather than installing both.

**Requires:** BepInEx 5.4.21+, the game's ModdingAPI (KKAPI / HS2API / AIAPI).
**Optional:** XUnity AutoTranslator (translated names and tags), Heelz, PE pose compatibility, NextGenWorkspace (pose button).

## Building

```powershell
./build.ps1                     # build HS2 + AI + KKS, run the tests
./build.ps1 -Install "D:\Honey Select\BepInEx\plugins\HS2-Sandbox"
```

Needs the .NET SDK 8+. Game references come from the IllusionMods NuGet feed (`nuget.config`).

| Folder | Contents |
|--------|----------|
| `src/PoseBrowser` | the plugin (model, UI, integrations, handbook) |
| `src/Core` | shared helpers (window host, services, character selection, capture) |
| `targets/<Game>/PoseBrowser` | per-game project and plugin entry point |
| `tests/PoseBrowser.Tests` | engine-free unit tests |
| `docs` | pack format (`POSE_ZIP_FORMAT.md`), design specs and plans |

## Releases

Pushing a tag `v*` builds all three DLLs on GitHub Actions and attaches them to a release.

## License

See [LICENSE](LICENSE).
