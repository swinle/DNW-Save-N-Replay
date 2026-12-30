# DNW Save & Replay

A save management and editing mod for **Drag'n Wash**, requiring DNW Mod Loader 1.10.0 or newer.

Version 0.3.0 adds additional save slots, a save progress editor, automatic story flag synchronization, and backup/restore functionality.

There is no episode select or replay mode. Instead, you can directly edit your save's progress and story state.

## Features

- **30 save slots by default** (configurable from 3 to 999), with three slots per page and previous/next arrows.
- **Original save compatibility:** Slots 1–3 are your existing saves. Nothing is renamed or converted by the mod.
- **Automatic backups:** Protects saves before the game overwrites or deletes them.
- **Save protection:** Damaged saves show as `Error` and cannot be loaded or overwritten.
- **Edit Progress:** Change a save's progress, synchronize story flags, edit individual flags, and restore backups.
- **Story decision prompts:** When moving forward past certain decisions, choose how you want your story to progress.

## Installation

**You only need the release ZIP and DnW Mod Manager. You do not need to build the mod yourself.**

1. Download and open [DnW Mod Manager](https://github.com/KrazenLabs/dnw-modmanager) if you haven't already.
2. Make sure the DNW Mod Loader is installed and updated to version **1.10.0 or newer**.
3. Go to the [DNW Save & Replay GitHub Releases](../../releases/latest).
4. Download the ready-to-install `.zip` file from the latest release under **Assets**. Do not download GitHub's automatically generated `Source code (zip)` archive.
5. Open DnW Mod Manager and select **Install from zip...**.
6. Select the downloaded DNW Save & Replay ZIP and let the manager install it.
7. Launch Drag'n Wash. The mod should now be installed!

Before using the mod for the first time, it is strongly recommended to back up your entire save folder:

`%USERPROFILE%\AppData\LocalLow\Gator Dragon Games\DragNWash`

### Updating

When a newer release becomes available, download its ZIP and install it through DnW Mod Manager to update the mod.

Your existing saves and settings should remain intact.

### Uninstalling

Remove DNW Save & Replay through DnW Mod Manager.

Your save files, including additional slots, remain on disk. If you reinstall the mod, your additional slots will still be available.

## Progress Editor

Open the save slot screen and choose **Edit Progress**.

Use `<` and `>` to select a save slot.

- `-` and `+` choose the new progress value (0 to 15).
- Nothing is written until **Apply Changes** is confirmed.
- The selected save is modified; no new save is created.
- Load the slot from the save screen afterwards to play from the new progress.
- Progress 0 to 14 is the next wash; 15 is finished and goes to the ending. The game shows 0 as `New`.
- Each level shows its dragon, that dragon's visit number and the game's internal level name.

The game has no official day or episode names. After a game update, the editor may show numbers only until you have loaded a save.

## Story Flags

The advanced **Story Flags** editor lists flags by group with search functionality.

Each flag can be set to:

- **Unset**
- **True**
- **False**

Nothing changes until **Apply Flags** is confirmed. Unset removes the flag from the save.

Use this feature to fine-tune individual story choices, progression, romance, scenes, and other game events.

### Automatic Story Flag Synchronization

When changing progress, **Apply Changes** provides an option called **Automatically synchronize progression flags**, enabled by default.

With it enabled:

1. Progression flags are updated to reflect the selected level.
2. Flags associated with later washes are removed when moving backwards, where appropriate.
3. When moving forward past story decisions, you may be asked which choices you want to make.
4. Existing recorded choices are preserved.
5. A review screen shows the proposed flag and decision changes before applying them.
6. The level and approved flag changes are written together after a backup.

With synchronization disabled, only the level number changes.

If you have a backup at exactly the chosen progress, **Story state** lets you take all story flags from it instead. Other backups are never used.

### Automatically Managed Progression Flags

Wash numbers below are progress + 1.

| Wash | Automatically managed flags |
|---|---|
| 1 | `level_1`, `level_1_complete`, `has_talked_to_ryan` |
| 5 | `level_5`, `MedkitCompleted`, `level_5_complete` |
| 6 | `level_6_started` |
| 8 | `DeliveredMountFrame`, `HasMountFrame`, `BuiltMount`, `PlacedMount`, `conrad_jerked_off_3`, `conrad_used_mount_3` (`PlacedMountForUse` is only removed) |
| 9 | `has_asked_question` (only removed) |
| 10 | `PicnicPlaced`, `PicnicCompleted` |
| 11 | `DapUpCutscene`, `DapUpCutsceneDone`; Ryan + Conrad scene flags on that route |
| 13 | Ryan scene flags on the Ryan route |
| 14 | Conrad scene flags on the Conrad route |
| 15 | Alexander scene flags if Alexander was romanced |

Scene flags are the `..._sex_scene` trigger and its `finished_watching_...` flag. Skipping past a scene marks it watched; going back to its wash removes both, so it plays again.

### Story Decisions

| Wash | Decision | Choices and flags |
|---|---|---|
| 8 | Conrad, visit 3 | "I know a dragon, Ryan. I could get you two in contact?" (`suggested_ryan_to_conrad` = true); "I wouldn't mind hanging out..." (false). Unset acts as false. |
| 10 | Ryan's picnic | If suggested: "I know this one red dragon. I think you'd like him!" (`ryan_conrad_romanced`). Otherwise: "I don't have anyone off the top of my head." (`conrad_romanced`). Always: "I wouldn't mind... If I was that someone." (`ryan_romanced`). If none is recorded, later washes ask with a fallback menu. |
| 15 | Alexander, visit 5 (Ryan + Conrad only) | "I wouldn't mind!" (`alexander_romanced`); "I'm going to be busy tonight. Sorry." (nothing recorded). |

Going back before a decision asks whether to clear the recorded choice (recommended) or keep it.

All other flags are left alone, including `DiscardedShoe`, `HasPhoenixFeather` and spawn flags.

These rules were checked against game version `12/1/2026_1cbd844d`. On any other version, synchronizing is turned off until the mod is updated.

## Backups

The mod automatically creates backups before modifying saves.

**Restore Backup** in the progress editor lists a slot's backups with date, progress, reason and recorded romance.

Restoring replaces the entire save, after backing up the current one. This makes restoration reversible.

Identical saves are stored only once. The newest `BackupsPerSlot` are kept, plus the newest one for every progress value and for every reason, so older levels and deleted saves remain available.

### Restoring a Backup Manually

Backups are in the save folder, under:

`DnWSaveReplayBackups/<your id>/slot<N>/`

`<your id>` is your Steam ID, or `defaultUser` without Steam.

File names look like `20260101-183000-000_delete-v1.dgn`: date and time, followed by why it was taken:

- `write` — before a game save.
- `delete` — before deleting a save.
- `edit` — before editing progress or flags.
- `restore` — before restoring a backup.

To restore manually:

1. Close the game.
2. Copy the backup you want. **Copy, do not move.**
3. Paste it as `savegame.dgn`, replacing any existing file:
   - `-v1` files go in `<your id>/slot<N>/`.
   - `-v0` files (old save format) go in `<your id>_slot<N>/`.

## Settings

Settings are stored in:

`Mods/config/dnwsavereplay.json`

The file is created on first run. Edit it with the game closed.

| Setting | Default | Meaning |
|---|---:|---|
| `MaxSlots` | 30 | Number of slots. Range: 3–999. Lowering it hides slots but never deletes them. |
| `BackupsPerSlot` | 20 | Recent backups kept per slot (see Backups). |

## If You See "NOT SAVED"

The slot's file is damaged or could not be backed up, so the mod stopped the game from writing to it.

Progress made after the message is not being stored.

Quit, restore a backup, and check `Mods/ModLoader.log` for the reason.

## Limitations

- Steam Cloud may only synchronize slots 1–3. Treat slots 4 and up as local to this PC.
- Past `BackupsPerSlot`, only one backup per older progress value is kept, so an older choice at the same progress may be gone. Raise the setting to keep more.
- A game update that changes the save code or save screen may require a mod update.

## Credits

Story flag names and descriptions are adapted from `FlagCatalog.csv` in [dragnwash-localization](https://github.com/TomXV/dragnwash-localization) by Tom_XV (MIT).

Built with [DNW Mod Loader](https://github.com/KrazenLabs/dnw-modloader).

Mod installation is supported through [DnW Mod Manager](https://github.com/KrazenLabs/dnw-modmanager).

---

## Building from Source (Developers)

Requires the .NET SDK, the game, and DNW Mod Loader installed in the game folder.

```bash
dotnet build src\DnWSaveReplay
```

The result is `dist\DnWSaveReplay\`.

If the game is not in the default Steam folder, add:

`-p:GameDir="D:\path\to\Drag'n Wash"`

or set `DNW_GAME_DIR`.

For local development, `dotnet build src\DnWSaveReplay -p:Deploy=true` also deploys the mod directly to the game.