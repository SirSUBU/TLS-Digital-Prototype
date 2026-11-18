# Talos: The Last Stand — digital prototype

Cheese Studio: Saubdiel, Uzziel, Allen and Adam.

Survive for two minutes in a small arena. Aim and fire at melee robots and ranged drones, use a short dash to reposition, and use a cooldown burst to clear space. Press any key at the small popup to begin. Two inventory slots hold a rapid blaster and a spread shotgun; switch with 1/2 during play. On death or survival, press R to retry.

## Open and play

1. Save your work and close Unity before updating the checkout. Keep any uncommitted work safe; do not use a hard reset to update.
2. Pull `main`. For a new checkout, clone this entire repository.
3. Open the project folder in **Unity 6000.6.8f1**, the version in `ProjectSettings/ProjectVersion.txt`. Let Unity import its packages and assets. On Windows, use a short checkout path (for example, `C:\Projects\Talos`) to avoid long paths inside Unity's package cache.
4. Open `Assets/Prototype/Scenes/Prototype.unity` and press Play. This is the playable game; `EnemyPrototype.unity` is Uzziel's separate enemy test scene.

The scene, configuration, enemy prefabs, animations, PNGs, font and their `.meta` files are included. **You do not need any ZIP in Downloads, a local artwork folder, or an asset-generation menu to play.** The small prototype images and font are stored directly in Git, so they do not require Git LFS downloads.

| Action | Input |
| --- | --- |
| Move | WASD / arrow keys |
| Aim | Mouse |
| Fire | Hold left mouse |
| Switch gun | 1 / 2 |
| Five-shot burst | Right mouse; 3.5-second cooldown |
| Dash | Left Shift / Space; 2.6-second cooldown |
| Pause / resume | Escape / P |
| Start | Any keyboard key / mouse click |
| Retry after result | R / Enter |

Dash is movement, not damage immunity. Getting hit briefly protects the player from repeated contact damage. There is no shop, currency, progression, boss or multiplayer in this prototype.

## Building

The enabled build scene is `Assets/Prototype/Scenes/Prototype.unity`. Use File → Build Profiles and select the desktop platform installed in your Unity Hub. The supplied standalone build is Windows x64; teammates on macOS should play in the Editor or build for macOS with the matching Unity module.

`PrototypeBuild.BuildWindows` is also a batch-mode entry point. Pass `-prototypeBuild <output/Talos.exe>` to choose its output directory. It verifies the saved scene before building. No generation step is required.

## Missing enemy artwork error

The old branch contained scripts that expected `Assets/Enemies/Art`, but did not include the actual artwork or generated assets. This checkout includes the exact filenames those scripts require, along with their Unity metadata. Pull all of the updated `main` branch rather than copying only `.cs` files.

Run `python Tools/verify_project.py` to check the shipped source artwork and metadata without starting Unity. If a file is missing, restore that file **and its `.meta`** from Git. Don't rename the supplied files or let Unity assign replacement GUIDs for files that already have metadata.

For optional regeneration, use **Talos → Prototype → Rebuild Playable Prototype** outside Play Mode. This overwrites the generated prototype scene and configuration. The enemy builder now creates its own animation directories on a fresh checkout. Use the rebuild command only when intentionally regenerating; normal teammates just open the saved scene.

## Small technical map

- `PrototypeGame`: builds the simple arena at runtime, connects Uzziel's spawner to the player, owns the timer and start/pause/result/retry states.
- `PrototypePlayer`: movement, sprite animation, aim, fire, dash and damage received through `EnemyTarget.HitRequested`.
- `PrototypeProjectile`: swept 2D collision, enemy health and short visual hit/trail effects. Existing enemy death callbacks still drive replacement spawns and score.
- `PrototypeHUD`: a small ready/pause/result popup, health bar, timer and two gun slots drawn with the supplied UI artwork/font. There is no title screen or separate loadout menu.
- `PrototypeConfig.asset`: all serialized asset references and round duration. No machine-specific paths.
- `Assets/Enemies`: Uzziel's enemy code, prefabs, animation assets and isolated test scene.

## Verification

`python Tools/verify_project.py` checks asset hashes, `.meta` coverage and required ready-to-play files. In Unity batch mode, `PrototypeBuild.VerifyAssets` loads the committed scene and checks its dependencies without regenerating it.

The Windows player supports an opt-in integration test: launch `Talos.exe --prototype-smoke -smokeReport <absolute/report.json> -smokeScreenshot <absolute/game.png>`. It exercises any-key start, 1/2 weapon switching, real prefab spawning, projectile damage, death, cooldowns, pause, timer victory and repeated retry. The player exits with code 0 when all checks pass. This test mode is inactive during normal play.

Before submission, each teammate should run one full two-minute round and one deliberate death/retry on their own machine. Tune enemy speed, hit points or duration after playtesting; avoid adding systems before this loop is reliable.

## Assets and credit

Pixel Art SciFi Toolkit Vol.04 (enemy artwork), Vol.05 (Hero2 pilot and weapons), and Sci-Fi Pixel Art UI were supplied locally by the team. Pack notes credit BarelyApes; the UI pack includes PixelDroid-Regular. Only selected original files are included. `Documentation/AssetSources/manifest.json` records each original archive path and SHA-256 hash, with the supplied notes alongside it. The arena floor is generated by the prototype code.
