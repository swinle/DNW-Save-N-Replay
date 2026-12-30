# DNW Save & Replay

A mod for Drag'n Wash (DNW Mod Loader 1.10.0 or newer). Version 0.3.0 adds more save slots
to the original save screen and a save progress editor. It has no episode select or replay
mode.

## Features

- 30 save slots by default (3 to 999), three per page, with previous/next arrows.
- Slots 1-3 are your existing saves. Nothing is renamed or converted by the mod.
- A backup is taken before the game overwrites or deletes a save.
- A damaged save shows as `Error`. It is not loaded or overwritten.
- **Edit Progress** on the save screen: change a slot's progress, edit story flags, or restore
  a backup.

## Progress editor

Open the save slot screen and choose **Edit Progress**. `<` and `>` pick the slot.

- `-` and `+` choose the new progress (0 to 15). Nothing is written until **Apply Changes** is
  confirmed. The selected save is modified; no new save is created.
- Load the slot from the save screen afterwards to play from the new progress.
- Progress 0 to 14 is the next wash; 15 is finished and goes to the ending. The game shows 0
  as `New`.
- Each level shows its dragon, that dragon's visit number and the game's internal level name.
  The game has no day or episode names. After a game update the editor shows numbers only
  until you have loaded a save.

**Story Flags** (advanced) lists flags by group with search. Each can be Unset, True or False,
and nothing changes until **Apply Flags** is confirmed. Unset removes the flag from the save.
Use it to fine-tune anything, including choices, after a progress change.

The editor backs up the slot before every change, checks the result by reading it back, and
refuses to edit a damaged or empty save. A damaged or deleted slot can still be restored from
a backup.

## Story flag synchronization

**Apply Changes** shows a screen with **Automatically synchronize progression flags** (on by
default). With it off, only the level number changes. With it on:

1. Progression flags are set for washes you skip and removed for washes you will replay.
2. You are asked about missing story decisions. Choices already recorded are kept.
3. A review lists every change. Nothing is written until you press **Apply**. The level and
   flags are then written together, after one backup.

If you have a backup at exactly the chosen progress, **Story state** lets you take all story
flags from it instead. Other backups are never used.

Wash numbers below are progress + 1.

| Wash | Automatically managed flags |
| ---- | --------------------------- |
| 1    | `level_1`, `level_1_complete`, `has_talked_to_ryan` |
| 5    | `level_5`, `MedkitCompleted`, `level_5_complete` |
| 6    | `level_6_started` |
| 8    | `DeliveredMountFrame`, `HasMountFrame`, `BuiltMount`, `PlacedMount`, `conrad_jerked_off_3`, `conrad_used_mount_3` (`PlacedMountForUse` is only removed) |
| 9    | `has_asked_question` (only removed) |
| 10   | `PicnicPlaced`, `PicnicCompleted` |
| 11   | `DapUpCutscene`, `DapUpCutsceneDone`; Ryan + Conrad scene flags on that route |
| 13   | Ryan scene flags on the Ryan route |
| 14   | Conrad scene flags on the Conrad route |
| 15   | Alexander scene flags if Alexander was romanced |

Scene flags are the `..._sex_scene` trigger and its `finished_watching_...` flag. Skipping past
a scene marks it watched; going back to its wash removes both, so it plays again.

| Wash | Decision | Choices and flags |
| ---- | -------- | ----------------- |
| 8    | Conrad, visit 3 | "I know a dragon, Ryan. I could get you two in contact?" (`suggested_ryan_to_conrad` = true); "I wouldn't mind hanging out..." (false). Unset acts as false. |
| 10   | Ryan's picnic | If suggested: "I know this one red dragon. I think you'd like him!" (`ryan_conrad_romanced`). Otherwise: "I don't have anyone off the top of my head." (`conrad_romanced`). Always: "I wouldn't mind... If I was that someone." (`ryan_romanced`). If none is recorded, later washes ask with a fallback menu. |
| 15   | Alexander, visit 5 (Ryan + Conrad only) | "I wouldn't mind!" (`alexander_romanced`); "I'm going to be busy tonight. Sorry." (nothing recorded). |

Going back before a decision asks whether to clear the recorded choice (recommended) or keep
it. All other flags are left alone, including `DiscardedShoe`, `HasPhoenixFeather` and spawn
flags.

These rules were checked against game version `12/1/2026_1cbd844d`. On any other version
synchronizing is turned off until the mod is updated.

## Build

Requires the .NET SDK, the game, and the loader installed in the game folder.

```
dotnet build src\DnWSaveReplay
```

The result is `dist\DnWSaveReplay\`. If the game is not in the default Steam folder, add
`-p:GameDir="D:\path\to\Drag'n Wash"` or set `DNW_GAME_DIR`.

## Install

Close the game, then copy the `dist\DnWSaveReplay` folder into the game's `Mods` folder, so
that you have `Mods\DnWSaveReplay\mod.json` and `Mods\DnWSaveReplay\DnWSaveReplay.dll`.
(`dotnet build src\DnWSaveReplay -p:Deploy=true` does the same.)

Before the first run it is worth copying your whole save folder somewhere safe:
`%USERPROFILE%\AppData\LocalLow\Gator Dragon Games\DragNWash`

To uninstall, delete `Mods\DnWSaveReplay`. Slots 4 and up stay on disk and reappear if you
reinstall.

## Settings

`Mods\config\dnwsavereplay.json` (created on first run; edit with the game closed):

| Setting          | Default | Meaning                                                    |
| ---------------- | ------- | ---------------------------------------------------------- |
| `MaxSlots`       | 30      | Number of slots. Lowering it hides slots, never deletes them. |
| `BackupsPerSlot` | 20      | Recent backups kept per slot (see Backups).                |

## Backups

**Restore Backup** in the progress editor lists a slot's backups with date, progress, reason
and recorded romance. Restoring replaces the whole save, after backing up the current one.

Identical saves are stored only once. The newest `BackupsPerSlot` are kept, plus the newest one
for every progress value and for every reason, so old levels and deleted saves stay available.

## Restoring a backup by hand

Backups are in the save folder, under
`DnWSaveReplayBackups\<your id>\slot<N>\`.
`<your id>` is your Steam ID, or `defaultUser` without Steam.

File names look like `20260101-183000-000_delete-v1.dgn`: date and time, then why it was taken:
`write` (before a game save), `delete`, `edit` or `restore`.

1. Close the game.
2. Copy the backup you want (copy, do not move).
3. Paste it as `savegame.dgn`, replacing any existing file:
   - `-v1` files go in `<your id>\slot<N>\`
   - `-v0` files (old save format) go in `<your id>_slot<N>\`

## If you see "NOT SAVED"

The slot's file is damaged or could not be backed up, so the mod stopped the game from
writing to it. Progress made after the message is not being stored. Quit, restore a backup,
and check `Mods\ModLoader.log` for the reason.

## Limitations

- Steam Cloud may only synchronise slots 1-3. Treat slots 4 and up as local to this PC.
- Past `BackupsPerSlot`, only one backup per older progress value is kept, so an older choice
  at the same progress may be gone. Raise the setting to keep more.
- A game update that changes the save code or save screen may require a mod update.

## Credits

Story flag names and descriptions are adapted from `FlagCatalog.csv` in
[dragnwash-localization](https://github.com/TomXV/dragnwash-localization) by Tom_XV (MIT).
