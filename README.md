<img src="workshop/image.png" alt="Custom Run Configs" width="200" align="right" />

# Custom Run Configs

A [Slay the Spire 2](https://store.steampowered.com/app/2868840/) mod that saves your Custom Mode setups under a name so you can load them back with one click.

**[Subscribe on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3762751752)**

## Features

Adds two buttons to the Custom Mode screen, next to the seed field:

- **Save Config** — stores the currently selected character, ascension, seed, and modifiers under a name you choose. Saving with an existing name overwrites that config.
- **Load Config** — lists your saved configs with a summary (character · ascension · modifier count · seed). Loading applies everything back to the screen through the game's normal selection paths, so you can preview and tweak before embarking. Each row also has a Delete button.

Configs are stored as plain JSON in `mod_configs/CustomRunConfigs.json` inside the game's user data directory (`user://`), outside the save profiles — they survive game updates and modded/vanilla profile switching, and are easy to hand-edit or back up.

## Compatibility

- **Game version:** built against STS2 v0.107.1 (early access — game updates can break mods).
- **Multiplayer:** works in singleplayer and as multiplayer host. Clients can't change lobby settings, so the buttons are inert for them.
- **Other mods:** character buttons and modifier tickboxes are located by type rather than scene path, so mods that restructure the Custom Mode screen (e.g. BaseLib's scrollable character list) and mods that add custom characters or modifiers work fine.
- If a config references a character that is locked or not installed, your current selection is kept and a warning is logged.

## Building from source

Requirements: [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) and an installed copy of the game (its bundled assemblies are the mod SDK — nothing else to download).

1. Point the `Sts2App` property in `CustomRunConfigs.csproj` at your game install. The defaults assume Steam on macOS (Apple Silicon); on Windows, set `Sts2DataDir` to the game's `data_sts2_windows_x86_64` folder and `Sts2ModsDir` to the `mods` folder next to the executable.
2. `dotnet build -c Release`

Every build installs the mod straight into the game's local `mods/` folder (restart the game to pick up changes) and stages the payload into `workshop/content/` for publishing.

## How it works

A single Harmony postfix on `NCustomRunScreen._Ready` injects the buttons and dialogs (plain Godot controls). Loading a config drives the game's own APIs — selecting the character's real button, `StartRunLobby.SyncAscensionChange`/`SetSeed`, and ticking the modifier list then emitting its `ModifiersChanged` signal — so all vanilla side effects and multiplayer sync happen exactly as if you'd clicked everything by hand. The per-character "Character Cards" modifier is disambiguated by appending the character id to the stored key (`MODIFIER.CHARACTER_CARDS|CHARACTER.SILENT`).

## Publishing (maintainers)

Uploads use MegaCrit's official [sts2-mod-uploader](https://github.com/megacrit/sts2-mod-uploader) (Steam must be running):

```
ModUploader upload -w workshop
```

`workshop/mod_id.txt` pins uploads to Workshop item 3762751752 — don't delete it. Update the `changeNote` in `workshop/workshop.json` before uploading a new version, and bump `version` in `CustomRunConfigs.json`.
