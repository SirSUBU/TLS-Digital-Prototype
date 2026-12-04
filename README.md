# Talos: The Last Stand

Cheese Studio's digital prototype.

## Player ability work

Open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity` (or **Talos > Abilities > Open Ability Scene**). You start with the Rifle and Shotgun (1 / 2). Buy Plasma Bolt, Echo Shot, Orbit Guard and Heavy Missile from the shop (B); they fill the Q / E / F / G slots. Pause to rearrange slots. See [abilities](Documentation/PlayerAbilities.md), [weapons](Documentation/PlayerWeapons.md), [upgrades / waves](Documentation/PlayerProgression.md), [shop](Documentation/Shop.md), and [enemies](Documentation/Enemies.md) for editable assets and shop hooks.

## Run it

Use **Unity 6000.6.8f1**. Open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity`, press Play, then press any key. Survive as long as possible. Boss Hen first appears at two minutes.

The Player, Camera, Arena and Enemy Spawner are already in the scene. Select Player and press **F** to find it in Scene view. Teammates only need to pull `main`; the artwork and prefabs are included.

## Controls

- WASD / arrows: move. Mouse: aim. Left click: shoot.
- 1 / 2: switch guns. Right click: burst.
- Shift / Space: dash. Escape / P: pause. Tab: player stats.
- R / Enter: retry after the round ends.

## Where things are

- `Assets/Prototype/Scripts`: player controls, combat, round state and HUD.
- `Assets/Prototype/Prefabs/Player.prefab`: player and weapon setup.
- `Assets/Enemies`: Uzziel's enemy scripts, artwork and prefabs.
- `Assets/Prototype/Data/PrototypeConfig.asset`: artwork references; the survival schedule lives in EnemyWaves.asset.

For code changes, start with `PrototypePlayer` for controls, `PrototypeGame` for the round, or `PrototypeHUD` for the UI. `PrototypeBuild` is an optional Editor setup tool; it doesn't run during normal play.

Art: the supplied BarelyApes SciFi Toolkit and Sci-Fi Pixel Art UI packs. Source notes are in `Documentation/AssetSources`.
