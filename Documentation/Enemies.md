# Editing enemies

Open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity` for the integrated game.

- `Assets/Enemies/Prefabs`: open an enemy prefab to change health, movement, range, attack timing, or behavior in **Enemy Agent**. The Game Manager no longer replaces these values at spawn time.
- `Assets/PlayerAbilities/Data/EnemyWaves.asset`: edit when enemies appear, their weights, spawn spacing and population limits. Add a prefab to a phase to introduce another enemy.
- `Assets/Enemies/Data/FlameHitboxes.asset`: saved damage rectangles for each flame sprite. These preserve the original hit shapes. **Enemy Sprite Attack** on the flame prefab reads this asset; it does not depend on artwork filenames.

To add a variant, duplicate the closest prefab, choose Contact, Projectile or Sprite Area, and assign its art/animation/projectile references. The enemy kind is a label used by hit events, not a behavior switch. Directional attacks are checked top to bottom; angles are measured from horizontal toward up/down.

`EnemyAgent` handles movement, attack timing and defeat. `EnemyProjectile` handles enemy shots. `EnemySpawner` owns spawned enemies and clears them on retry. `PrototypeEnemyHealth` connects player damage to defeat and the scrap reward. Changing an enemy prefab's starting health changes spawned copies.

For new sprite attacks, create a Sprite Attack Hitboxes asset and fill its frames, or select it and use **Talos > Enemies > Rebuild Selected Attack Hitboxes**. The optional generator selects pixels by color and replaces all saved rectangles. Review the generated shapes: body details can share the attack color. Do not rebuild the existing flame asset just to rename artwork.

The old prototype scene still supports its original spawn settings. Use the wave schedule for new content. Editor builders recreate demo assets; normal gameplay does not need them.
