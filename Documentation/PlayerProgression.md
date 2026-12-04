# Player upgrades and waves

Use the PlayerAbilities scene. All new settings are saved assets; no setup menu is needed after pulling.

## Player settings

Select the player's **Player Stats** component. `Assets/PlayerProgression/Data/PlayerBaseStats.asset` holds health, incoming damage, movement, dash timing, rate limits and defense caps.

The baseline is **60 HP / 6 damage per hit**. Incoming damage stays flat for 90 seconds, then gradually reaches 9 HP at five minutes. Edit the damage curve to change this pacing. Primary fire rate and proc rate start at 1x. Attack assets still hold each attack's base interval, damage and projectile settings.

- **Fire rate** affects normal primary shots.
- **Proc rate** affects weapon bursts, active abilities, Echo Shot and orbit repeat-hit intervals.
- Interval = the attack's base interval divided by its rate. Existing cooldown deadlines never reset when stats or equipment change.
- Rate and damage-reduction caps are editable in the baseline asset. Temporary buffs pause with the run and clear on death/retry.

## Support items and temporary buffs

`Data/Upgrades` contains Vitality (+12 max HP/rank), Rapid Fire (+10% fire rate/rank), Quick Trigger (+10% proc rate/rank), Armor (5% reduction/rank), and Recovery (1 HP/second/rank).

Three **Starting Support Slots** are empty by default. Change the array size to change capacity. An equipped item uses one slot regardless of its rank. Raising max HP does not heal, so swapping an HP item cannot refill health.

Overdrive grants +40% fire rate for 8 seconds; Guard grants 35% damage reduction for 8 seconds. They use no permanent support slot. Picking up the same buff refreshes its duration, rather than stacking copies. All these numbers are editable starting values.

## Shop / pickup handoff

- Read `PlayerStats.catalog`; check `CanUpgrade(item)` before spending money.
- `TryUpgrade(item)` grants the next owned rank. `TryEquip(slot, item)` equips an owned support item while not playing; `TryUnequip(slot)` clears it. `GetRank` and `GetEquipped` provide UI state.
- `TryApplyPowerUp(item)` starts a timed buff; `PowerUpRemaining(item)` supplies its timer. Call this from a future pickup or approved shop purchase.
- Subscribe to `StatsChanged` to refresh UI. Retry resets ranks, equipment and temporary buffs to the configured defaults.
- Pause before equipping. The Player Stats Inspector has clearly labeled preview buttons during Play; they do not spend scrap. Shop prices and the purchase screen are still separate from this system.

## Recovery, XP and stats

- **Recovery:** 0.5 HP/second after four seconds without taking damage. Recovery upgrades add to this rate and use the same delay. Tune these in `Data/PlayerBaseStats.asset`.
- **Health packs:** two appear at the start; another is attempted every 25 seconds, with a limit of five. Enemy kills have a 12% drop chance. `Data/HealthDrops.asset` controls spawning. `Prefabs/HealthPickup.prefab` controls the 12 HP heal, collection radius and 45-second lifetime. Full-health players leave packs for later.
- **Levels:** each kill gives 5 XP, separately from scrap. Level 2 needs 20 XP; each following level needs 15 more. Each level adds 5% attack damage, 4% fire rate and 4% ability rate. Max HP rises by 5 every two level-ups (levels 3, 5, 7, etc.). Leveling gives no free heal or regeneration increase; base recovery stays at 0.5 HP/second. Each bonus has an editable Every Levels interval. Edit `Data/ExperienceSettings.asset` to change rewards, thresholds or the level cap.
- **Stats:** Tab or the Stats button opens the panel and pauses. Closing it resumes only if the panel caused the pause. It shows current health, recovery, incoming damage, attack rates, defense and movement speed.

XP, level bonuses and health packs reset on retry. Level bonuses use no support slots and do not reset attack cooldowns. Other features can award XP through `PlayerExperience.GrantExperience(amount)` during play.

In the Hierarchy, **Health Drops** owns the pickup instances. The player's **Player Experience** component holds the XP settings. The saved **Player HUD** prefab contains the experience meter, Stats button and Player Stats panel; its **Player Progress HUD** component connects them. Data and pickup paths above are under `Assets/PlayerProgression`.

## Enemy progression

Select **Enemy Spawner > Wave Schedule**, or `Assets/PlayerAbilities/Data/EnemyWaves.asset`. Each phase defines start time, spawn spacing, prefabs and relative weights. Endless Survival now uses the threshold/replacement settings on this asset instead of fixed target/max counts. Opening: common melee and ranged. At 20s all five normal types enter the pool; at 30s the advanced weights increase and clusters/swarms become possible. At 40s the threshold increases to 20. Boss Hen appears at 120s; normal replacements become three at 120s and stay there. A regular-enemy minimum prevents swarms from emptying the spawn loop. See [enemies](Enemies.md) for the precise rules. Retries reset the schedule and pauses freeze progression. The original demo scene keeps its old spawning when no schedule is assigned.

Design reference: Vampire Survivors separates [stat passives](https://vampire.survivors.wiki/w/Passive_items) from weapon attacks. These values and shop APIs are specific to Talos.

Upgrade icons: supplied Sci-Fi Pixel Art UI, Blue Skills 27, 46, 19, 5, 33, 60 and 35 respectively.
