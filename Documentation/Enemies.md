# Editing enemies

Open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity` for the integrated game.

- `Assets/Enemies/Prefabs`: open an enemy prefab to change health, movement, range, attack timing, or behavior in **Enemy Agent**. The Game Manager no longer replaces these values at spawn time.
- `Assets/PlayerAbilities/Data/EnemyWaves.asset`: edit when enemies appear, their weights, spawn spacing and replacement thresholds. Add a prefab to a phase to introduce another enemy.
- `Assets/Enemies/Data/FlameHitboxes.asset`: saved damage rectangles for each flame sprite. These preserve the original hit shapes. **Enemy Sprite Attack** on the flame prefab reads this asset; it does not depend on artwork filenames.

To add a variant, duplicate the closest prefab, choose Contact, Projectile or Sprite Area, and assign its art/animation/projectile references. Most variants use the generic attack style; Boss Hen and the Mini Drone have dedicated behavior for radial attacks and repositioning/swarm movement. Directional attacks are checked top to bottom; angles are measured from horizontal toward up/down.

`EnemyAgent` handles movement, attack timing and defeat. `EnemyProjectile` handles enemy shots. `EnemySpawner` owns spawned enemies and clears them on retry. `PrototypeEnemyHealth` connects player damage to defeat and the scrap reward. Changing an enemy prefab's starting health changes spawned copies.

For new sprite attacks, create a Sprite Attack Hitboxes asset and fill its frames, or select it and use **Talos > Enemies > Rebuild Selected Attack Hitboxes**. The optional generator selects pixels by color and replaces all saved rectangles. Review the generated shapes: body details can share the attack color. Do not rebuild the existing flame asset just to rename artwork.

The old prototype scene still supports its original spawn settings. Use the wave schedule for new content. Editor builders recreate demo assets; normal gameplay does not need them.

## Endless survival

The integrated scene uses the existing `EnemyWaves.asset` with **Endless Survival** enabled. The old demo scene still uses its original spawner when no schedule is assigned. The HUD now counts elapsed active play time. Pause freezes all milestones.

- 0–19 seconds: common melee/ranged only (50/50); opening count retains scene's 4–5.
- 20–29 seconds: 35/35/10/12/8 (melee/ranged/flame/mini/walker). At 30 seconds: 30/30/14/16/10.
- From 30 seconds, the first enemy selection for a kill event has a 30% common-cluster chance (6–7 of same type), or a 40% mini-swarm chance (10–15). These override the entire ordinary replacement batch. A cluster is placed as a unit offscreen; blocked requests are retried.
- Survivors counted after a kill: at or below 10, spawn 2; at 40 seconds the threshold becomes 20. From 120 seconds spawn 3 at/below threshold, +1 per further minute. Above threshold spawn 1. No hard maximum applies to survival, including groups. Legacy targetAlive/maxAlive settings apply only to old wave behavior.
- Solo mini drones finish each attack, choose a random nearby legal position (including closer/farther), complete movement, then attack. No old range-ring restriction after first attack; blocked destinations may cause recovery in place.
- Swarms cross the map without shooting or pursuing, using trigger colliders so they fly across walls. Each can give one standard melee hit, respecting existing defense/invulnerability. Defeated members award normal scrap; their kills do not request replacements. Surviving members despawn as a group after reaching the opposite edge and leaving the camera.
- Boss Hen has 100 HP, 1.4 units/sec movement, melee edge-gap initiation, 12–16 distance-based walking steps (0.55 units/step), a 12-shot radial attack, and an aimed shoulder-drone projectile. Both release at animation frame 16 and play through before movement. Boss projectiles use existing laser speed and player hit logic. First spawn at or after 120s (as soon as safe offscreen placement exists); respawn 120s after defeat, not on fixed global intervals. No ordinary replacements from boss defeat. White/red health bar uses existing sprite material.

Boss artwork uses 109 frames from the provided Livery 1 pack; the idle/jump folders are intentionally unused. Tune boss health, speed, clips, ring count/radius, step distance, muzzle and bar offset on BossHenEnemy.prefab.

Open **Talos > Enemies > Validate Survival Configuration** to check the saved phase/boss references and boundary math, then test actual gameplay in PlayerAbilities.unity. This is an edit-mode check, not a substitute for Play Mode.
