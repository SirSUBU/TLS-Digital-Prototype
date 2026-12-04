# Editing enemies

Open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity`.

- `Assets/Enemies/Prefabs`: health, movement, range and timing live on each prefab's **Enemy Agent**. The Game Manager does not override them.
- `Assets/PlayerAbilities/Data/EnemyWaves.asset`: phase times, weights, replacement counts, group sizes/chances/spacing, and the boss encounter.
- `Assets/Enemies/Data/FlameHitboxes.asset`: saved flame damage shapes keyed by sprite references, not filenames.

## Behavior components

`EnemyAgent` handles pursuit, attack timing and defeat. Choose Contact, Projectile or Sprite Area for normal attacks. The enemy kind is an event label; it no longer selects boss or drone behavior.

**Enemy Attack Cycle** on BossHenEnemy handles radial and close-range attacks. Edit its clips, state name, ring count/radius, walking distance and muzzle position. Both attacks use Enemy Agent's impact frame (16). The Animator's actual state duration controls release timing, including trimmed clips.

**Enemy Swarm Movement** is saved disabled on MiniDroneEnemy. The spawner enables it only on crossing-swarm copies. Those copies move straight, do not shoot, and can deal one contact hit each. Ordinary drones use Enemy Agent's reposition-after-every-attack and attack-outside-range settings.

**Health Bar** is a saved child of BossHenEnemy. Expand it to edit the white frame, red fill and left-edge fill pivot. **Enemy Health Bar** updates the fill; **Prototype Enemy Health** holds the reference. The same component can be added to another enemy without a kind check.

## Survival settings

- Common melee/ranged start immediately. Other normal enemies enter the pool at 20 seconds; their weights increase at 30 seconds.
- Group rules reference prefabs. From 30 seconds, common enemies have a 30% chance of a 6-7 enemy cluster; mini drones have a 40% chance of a 10-15 drone crossing swarm.
- At/below 10 survivors, a normal kill requests 2 replacements. At 40 seconds the threshold becomes 20. At 120 seconds replacements become 3 and stay at 3. Above the threshold, a kill requests 1.
- Groups replace an ordinary kill batch. Departing swarms do not award kills or scrap. A configurable minimum of regular enemies refills without rolling groups, so swarms cannot leave the ordinary spawn loop empty.
- Boss Hen first appears at 120 seconds with 100 HP. Repeat Boss is off by default. Ordinary enemies continue after its defeat.
- Target Alive and Max Alive are legacy wave settings; endless survival uses the replacement thresholds and regular-enemy minimum instead. The threshold is not a hard population cap.
- Pause freezes progression; retry clears enemies/projectiles and restarts the timer at zero.

For another variant, duplicate the closest prefab and change its references/settings. Add it to a phase and, optionally, a group rule. Normal play needs no Editor builder.

The optional **Rebuild Selected Attack Hitboxes** menu replaces a selected hitbox asset using its source clips and pixel color. Review generated shapes before saving; body details can share the flame color. Renaming artwork does not require a rebuild.
