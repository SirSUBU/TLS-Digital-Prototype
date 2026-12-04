# Player upgrades and waves

Use the PlayerAbilities scene. All new settings are saved assets; no setup menu is needed after pulling.

## Player settings

Select the player's **Player Stats** component. `Assets/PlayerProgression/Data/PlayerBaseStats.asset` holds health, incoming damage, movement, dash timing, rate limits and defense caps.

The baseline is **60 HP / 10 damage per hit**, preserving the previous six-hit health pool. Primary fire rate and proc rate start at 1x. Attack assets still hold each attack's base interval, damage and projectile settings.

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
- Pause before equipping. The Player Stats Inspector has clearly labeled preview buttons during Play; they do not spend scrap. No shop prices, pickup spawning or purchase screen are included here.

## Enemy progression

Select **Enemy Spawner > Wave Schedule**, or `Assets/PlayerAbilities/Data/EnemyWaves.asset`. Each phase defines start time, spawn spacing, prefabs and relative weights. Endless Survival now uses the threshold/replacement settings on this asset instead of fixed target/max counts. Opening: common melee and ranged. At 20s all five normal types enter the pool; at 30s the advanced weights increase and clusters/swarms become possible. At 40s the threshold increases to 20. Boss Hen appears at 120s; normal replacements become three at 120s and stay there. A regular-enemy minimum prevents swarms from emptying the spawn loop. See [enemies](Enemies.md) for the precise rules. Retries reset the schedule and pauses freeze progression. The original demo scene keeps its old spawning when no schedule is assigned.

Design reference: Vampire Survivors separates [stat passives](https://vampire.survivors.wiki/w/Passive_items) from weapon attacks. These values and shop APIs are specific to Talos.

Upgrade icons: supplied Sci-Fi Pixel Art UI, Blue Skills 27, 46, 19, 5, 33, 60 and 35 respectively.
