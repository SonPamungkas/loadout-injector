<img width="1917" height="527" alt="image" src="https://github.com/user-attachments/assets/3a741826-bc16-4130-afd9-f83f03b31fba" />

Loadout Injector lets you decide what every weapon station on every aircraft in *Nuclear Option* can carry—and remembers your loadouts per aircraft so respawning takes one click.

- Every station runs off a plain-text allow-list enforced across the hangar, saved presets, mission files, and AI aircraft.
- Edit those lists right **in the hangar** (`SNAPSHOT`), **in your browser** (`loadout_interface.html`), or **by hand** in a text editor.
- Your last loadout saves automatically as `DEFAULT` every time you fly.

## Install

1. Install **BepInEx 5** (`win_x64` Mono pack).
2. Drop `LoadoutInjector.dll` into `Nuclear Option/BepInEx/plugins/`.
3. Put `loadout_interface.html` wherever you like. It's optional and runs straight in your web browser.

No other mods are required.

## Quick Start

https://github.com/user-attachments/assets/f962cd1a-58f1-4317-80c6-db425a5aa28b

1. Launch the game and open **Encyclopedia → Aircraft**. This generates the config folders for every aircraft—modded ones included—inside `BepInEx/plugins/preset-loadout/`.
2. Head to the hangar and pick an aircraft.
3. Click **SNAPSHOT** on the left, test weapons directly on the model, and hit **SNAP** to save what you've mounted.
4. Fly. Your loadout is remembered for next time.

## Editing Stations in the Hangar (`SNAPSHOT`)

The **SNAPSHOT** panel shows every weapon in the game, including ones that station would never normally offer.

| Control | What it does |
| --- | --- |
| Station tabs | Switch between stations. Each tab shows what's currently mounted on it. |
| Search box | Filter by display name or internal ID. |
| `All / Vanilla / Modded / In station` | Narrow down the weapon list. |
| Click a weapon | Mounts it on the aircraft so you can preview how it looks. Nothing is saved yet. |
| **SNAP** | Saves everything currently equipped to each station's allow-list. |
| **-** | Removes that weapon from the station's allow-list. |
| **evt / EVENT** | Toggles the weapon as event content across every aircraft. |
| **Close** | Closes the panel and strips off anything you didn't **SNAP**. |

A few things to keep in mind:

- There's no automatic clipping or fit check here, so orbit the model and judge for yourself whether a mount looks right.
- Matching left and right stations update together, just like the normal dropdowns.
- Vanilla rules still apply: one cargo mount per station, blocked stations, and mission bans.
- Trial weapons are never written into your `DEFAULT` preset.

## Loadout Presets

You'll find the **Loadout Presets** panel on the right side of the loadout screen.

- **`DEFAULT`** stores whatever you last equipped. It saves automatically and reloads the next time you open the hangar.
- Clicking any preset restores its weapons, cargo, fuel, and livery.
- Click **Edit** to manage your list:
  - **Add** saves your current loadout under whatever name you type in the box.
  - **Overwrite** replaces the selected preset with what you have equipped right now.
  - **Rename** and **Delete** work on your own presets (Delete asks to confirm first). Built-in presets can be edited but not deleted, so you can always get them back.
  - **Dump Vanilla** writes the game's built-in AI loadouts out as presets. **Watch out:** this overwrites any edits you made to those built-in presets. Your own custom presets are left untouched.

## [Editing in the Browser](https://sonpamungkas.github.io/loadout-injector/)

https://github.com/user-attachments/assets/5aa08382-d8a6-4ddc-a50f-26387210ee96

You'll need an internet connection for this one, since the page pulls its styling and zip library online.

1. Run the game once and open **Encyclopedia → Aircraft**.
2. Compress your `BepInEx/plugins/preset-loadout` folder (`.zip` or `.rar`).
3. Open `loadout_interface.html` and drop or drag the archive onto the page.
4. Make your edits (nothing on your disk is touched yet)
5. Click **EXPORT .ZIP**, then extract it into `BepInEx/plugins/` and let it overwrite the existing files.
6. Restart the mission.

Keep in mind that extracting a zip can't delete files already sitting on disk. If you renamed or deleted a preset in the browser, you'll need to remove the old file yourself.

| Tab | What you can do |
| --- | --- |
| **Hardpoint Matrix** | Check weapons on or off per station, reorder them, copy a list to other stations, and toggle event content. |
| **Mission Loadouts** | Create, clone, rename, and delete presets. Set weapons, fuel, livery, and cargo. |
| **Ordnance Registry** | Browse every weapon and station in one place. |

`Ctrl+Z` and `Ctrl+Y` handle undo and redo.

### Blocked Stations

Some stations can't be loaded at the same time. On the cargo jet, for example, filling the Cargo Bay locks out both Drop Bays. The page dims any blocked station and labels it **BLOCKED BY**, matching how the game behaves.

### Loading Cargo

1. In **Mission Loadouts**, set a station to **Custom Cargo**.
2. Pick a unit and click **ADD**. Only units that fit in the remaining space and weight show up.
3. Click a loaded unit to pull it back out, or hit **CLEAR** to empty the bay.

Units marked with `^` can be airdropped. Because the browser editor can't see airbase depots or available stock, the game may still leave out a vehicle even if it technically fits.

Unit sizes and weights come from `hardpointdictionary_units.csv`. If your zip doesn't include that file, the page can only offer units your existing presets already use and won't check fit—just launch the game once, open the encyclopedia, and re-zip the folder.

## Editing the Files by Hand

Each station gets its own JSON file:

```text
preset-loadout/<aircraft>/weaponstation<number>/<station name>.json
```

Folder names use the game's internal IDs (for example, the Vagrant is `VTOLTrainer1`), and `hardpointdictionary_stations.csv` lists every aircraft along with its stations. You don't have to count pylons either—each file is already named after the station it belongs to.

```json
{
    "allowedWeapons": [
        "AAM1_double",
        "AAM1_single",
        "AAM2_single"
    ]
}
```

- Put a comma after every line except the last. Dropping new entries at the top or middle of the list is usually the easiest way to avoid breaking the JSON.
- Grab weapon IDs from the `jsonKey` column in `hardpointdictionary_mounts.csv`.
- A handful of internal IDs still carry an old round count—for example, `AShM2_internalx8` actually holds 6. If `jsonKey` and `ammo` disagree and `assetName` matches `ammo`, use `assetName` instead.
- Changes are picked up whenever a mission starts or restarts.

### Important: The List Is a Whitelist

If a weapon is listed, it's allowed. If it's missing from the file, **nothing can load it**—not the hangar, not saved presets, not mission files, and not the AI. Leave existing entries alone unless you actually want them removed.

If you'd rather only add weapons and never block vanilla ones, set `Strict Station Whitelist` to `false` in the config.

## AI Aircraft

AI planes pull from the same pool of built-in loadouts and your presets, and they still follow mission restrictions on restricted and nuclear weapons.

> Editing a preset changes what the enemy flies too.

If you'd rather have AI build freely from your station allow-lists instead, set `AI Always Randomises Loadout` to `true` (this ignores built-in loadouts and their fuel settings).

## Settings

Found in `BepInEx/config/neutral.loadoutinjector.cfg`:

| Section | Setting | Default | Effect |
| --- | --- | --- | --- |
| Integrations | Loadout Presets UI | `true` | Shows the preset panel in the hangar. |
| Enforcement | Strict Station Whitelist | `true` | Station JSONs fully define what can mount. Set to `false` to make them additive only. |
| Enforcement | AI Always Randomises Loadout | `false` | AI builds from station lists instead of built-in loadouts (and ignores their fuel settings). |
| Debug | Verbose Logging | `false` | Writes extra troubleshooting detail to the log. |
| Debug | Write Hardpoint Dictionary | `true` | Generates the three `hardpointdictionary_*.csv` files. |

## Troubleshooting

- **No folder for an aircraft?** Open **Encyclopedia → Aircraft** in-game so the mod generates it.
- **Weapon isn't showing up in the dropdown.** Double-check that it's in the station's JSON list, spelled accurately, and not banned by the current mission or locked behind event content.
- **A preset leaves a station empty.** That weapon isn't in the station's allow-list or the mission restricts it. Your preset file isn't overwritten—turn on `Verbose Logging` and the log will tell you which station was skipped and why.
- **Hand edits aren't taking effect.** Restart the mission (files are re-read on mission start and restart).
- **Want to reset a station back to stock?** Delete its `weaponstation<number>` folder. Deleting `preset-loadout/.schema-version` rebuilds **every** station file and **wipes all your station edits**, so back up the folder first.

## Changelog

### v3.0.0
- **SNAPSHOT:** Edit station allow-lists directly in the hangar and preview weapons on the model.
- **Browser editor:** Easier way to edit your loadout instead of by hand. Shows blocked stations and handles cargo loading the same way the in-game screen does.
- **Event content:** Can now be toggled per weapon, and the encyclopedia displays event units.
- **Hardpoint dictionary:** Split into three CSV files with placement (internal/external), event flag, cargo bay sizes, and a new units table. Note columns are gone, and the old `.log` file is cleaned up automatically.
- **Saved cargo** now loads properly when switching presets.
- **Removed the F10 reload key**—`SNAPSHOT` replaces it.
- **Modded weapons on modded aircraft** work again with Blueprinter 2.0 and show up in the hangar dropdown.
- Station files re-read on every mission start and restart.

### v2.0.0 (Nuclear Option 0.34.2)
- **Accurate mount counts:** The dictionary reads each mount's real ammo count straight from the prefab alongside its display name, flags outdated `jsonKey` counts, and writes the accurate spelling to generated station files.
- **Rebuilt hardpoint dictionary:** Replaced the bare key list with a full table (owner, `jsonKey`, display name, asset name, ammo, notes) plus a weapon-station section covering names, hardpoint counts, and exclusions.
- **Mod attribution:** Mounts and stations are tracked back to the asset bundle that shipped them.
- **Strict whitelist behavior:** Station JSONs switched from additive-only to defining the full station—anything unlisted is blocked across the hangar, presets, missions, and AI (toggleable with `Strict Station Whitelist`).
- **AI preset integration:** Built-in AI loadouts are dumped as editable presets, and AI draws from vanilla, edited, and custom presets while respecting mission restrictions.
- **Preset fixes:** Fuel now actually saves and restores (it previously read from the wrong field and always stored `0`). Presets save mounts by station name rather than index, so they survive station reordering.
- **Unified folder layout:** Presets moved from `loadout-preset/` into each aircraft's folder under `preset-loadout/`. Existing presets migrate automatically.
- **Zero mod dependencies:** Dropped Truck2 cargo mounts and removed the dependency on `com.offiry.qol`.
- **Stability:** Game hooks are now exception-guarded so a mod error won't break the encyclopedia load or hang the loading screen.

### v1.1.0 (Nuclear Option 0.34.1 Update)
- **0.34.1 compatibility:** Updated code and hooks for Nuclear Option 0.34.1's changes.
- **Dynamic file generation:** Moved JSON generation to run at instance time (when selecting an aircraft), so it picks up cross-compatible modded and vanilla weapons injected by other mods at runtime.
- **Universal hardpoint dictionary:** Scans `Encyclopedia` with fallback instantiation checks to write `hardpointdictionary.log` for all loaded vanilla and modded weapons.
- **Folder rename:** Renamed the root config folder from `loadout-preset` to `preset-loadout` to avoid clashing with the original LoadoutPreset mod.

### v1.0.0
- **Workflow rewrite:** Moved from hardcoded C# configs to JSON files loaded at runtime.
- **Cargo fixes:** Reworked `Truck2CargoMounts` to clone `HLT-Mx1` mounts so heavy payloads work across utility aircraft (Tarantula, Chimera).
- **Preset cleanup:** Deduplicated and checked 15+ aircraft configs to enforce one jammer per station and tidy up default presets.
- **Cleanup:** Stripped comments and leftover debug lines from the release build.
