# Player abilities

Open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity`, or use **Talos > Abilities > Open Ability Scene**. This is a copy of the latest enemy scene with the new player prefab. The original `Prototype.unity` stays available.

Press Play, then any key. Aim with the mouse. **Q** fires Plasma Bolt; **E** fires Heavy Missile. The next two cards are automatic: Orbit Guard circles the player, and Echo Shot fires alongside primary attacks. See [primary weapons](PlayerWeapons.md) for gun swapping and bursts.

Press **Esc** to pause, then drag an ability onto another ability slot to swap them, or onto an empty slot to move it. Guns can also swap within their own group. Dash stays fixed. Cooldowns stay in place; retry restores the starting loadout.

## Where to edit

- **Player - Guns and Abilities** in the Hierarchy: movement, health, physics and the `PlayerAbilities` component. Its children are **Weapon** and **Ability Muzzle**.
- **Player HUD**: a saved Canvas with Health, Round Timer, Scrap and Kills, and Action Bar groups. Its reusable prefab is `Assets/PlayerAbilities/UI/PlayerHUD.prefab`.
- **Action Bar > Abilities**: editable cards with `AbilitySlotDrag`. Add/change keys in the player's **Input Slots** before Play, then use **Talos > Abilities > Sync HUD Slots** to update the saved preview. Cards use `UI/AbilitySlot.prefab`; layout groups handle spacing.
- `Assets/PlayerAbilities/Prefabs/PlayerWithAbilities.prefab`: a variant of the original Player prefab. When placing it in another scene, assign its **Game** field to that scene's Game Manager and update the manager/spawner player references.
- `Assets/PlayerAbilities/Prefabs/Projectiles`: the three projectile prefabs, with editable animation frames and hit radius.
- `Assets/PlayerAbilities/Data`: damage, speed, lifetime, spread, piercing and cooldown for each ability. The blank template is for another teammate's future projectile ability.
- `Assets/PlayerAbilities/Scripts`: `AbilityDefinition` is the saved settings; `AbilityProjectile` moves/hits; `PlayerAbilities` handles slots, input and ownership; `UI/Scripts/PlayerHUD` updates the saved Canvas.

Plasma pierces three enemies. Scatter fires five short-range shots. Heavy Missile is a strong straight shot, with no homing or explosion. Numbers are starting values for the team to tune.

## Shop handoff

The scene starts with Plasma, Missile, Orbit Guard and Echo Shot unlocked. Scatter is in **Catalog** but starts locked. Change **Starting Unlocked** and each slot's **Starting Ability** before Play.

The shop owns prices, purchase validation and unlock timing; `PlayerWallet` holds the money. The shop reads `catalog` and uses these methods:

- `IsUnlocked(ability)` checks ownership; `Unlock(ability)` grants it after an approved purchase.
- `SetEquipmentChangesAllowed(true)` allows equipping while the shop is open.
- `CanEquip(slot, ability)` / `TryEquip(slot, ability)` validate and equip owned items. Slot indexes follow the player's Input Slots list, starting at zero.
- `TryUnequip(slot)` leaves an empty slot. `TrySwapSlots(from, to)` moves or swaps owned abilities without clearing cooldowns.
- `SetGameplayInputEnabled(false)` stops extra ability input while shopping. The shop must also pause/block the existing gun and movement controls through the run controller.
- On closing, restore input and set equipment changes to false. `LoadoutChanged` tells other UI to refresh.

Purchases reset on retry; pause/resume keeps them. Unlocking does not automatically equip or spend money. A failed equip keeps the item owned.

To preview the shop handoff, select the player during Play. The **Preview a purchase** Inspector buttons can unlock and equip an ability into a chosen slot. These buttons are Editor-only and do not spend money.

## Active and passive abilities

Each ability asset has an **Activation** setting:

- **Key Press**: uses the slot's key and cooldown.
- **Orbit While Equipped**: uses an OrbitingProjectile prefab plus count, radius, speed and repeat-hit interval. It needs no key press.
- **With Primary Fire**: adds a projectile when the gun successfully fires, limited by the ability's own cooldown. Bursts do not trigger it.

**Player Passive Abilities** connects these effects. Its **Passive Effects** child contains the live orbs during Play. Moving an orbit ability between slots preserves its existing orbs; unequipping removes them. All passive damage uses the same enemy-health path as other shots, so kills still award scrap.

## Adding another ability

Duplicate a data asset and projectile prefab, give the data a unique `abilityId`, and assign its icon/prefab/stats. Add it to the player's Catalog. Leave it locked for the shop, or add it to Starting Unlocked and a starting slot. All scene objects/components are saved before Play; the setup scripts are optional authoring tools, not runtime builders.

The original scene and Build Profiles were not changed. Select this ability scene in Build Profiles when building this feature for a teammate. Coordinate before changing the shared main scene.

Projectile art: **Super Pixel Projectiles Pack 2 by Will Tice (Untied Games)**. Only the three selected animation sets were imported. Keep this credit in the game's final credits; the supplied license is in `Documentation/AssetSources/SuperPixelProjectilesPack2-license.txt`.

## Scrap wallet

Player Wallet on the player awards 10 scrap per real enemy defeat by default. Edit Starting Scrap and Scrap Per Kill in the Inspector. Retry resets the balance; pause preserves it. The shop validates the item and checks IsUnlocked before calling wallet.TrySpend(price), then abilities.Unlock(item). TrySpend returns false for an unaffordable or negative price. BalanceChanged updates other shop UI. Enemy cleanup never pays out.

HUD icons come from Sci-Fi Pixel Art UI: Blue Skills 24 (dash), 46 (burst), 14 (kills), and Gold Skills 29 (scrap). The Canvas uses the supplied PixelDroid font through TextMesh Pro.
