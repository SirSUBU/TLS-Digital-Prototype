# Primary weapons

Open the PlayerAbilities scene. Select **Player - Guns and Abilities > Player Weapons**.

- **1 / 2** select a gun slot; left click fires; right click uses that gun's burst.
- **Esc** pauses. Drag gun cards to rearrange them, or click a gun card to cycle through owned weapons not already in another slot.
- Switching, replacing and dragging guns preserve the same shared burst cooldown. Retry resets the loadout and timers.

Rifle, shotgun, shuriken and kunai start owned for the prototype. Change **Starting Unlocked** when the shop is ready.

## Where things are

- `Assets/PlayerWeapons/Data`: one folder per weapon, containing its weapon asset, primary attack and burst attack.
- `Assets/PlayerWeapons/Prefabs/Projectiles`: saved bullet, kunai and shuriken prefabs. The bursts also reuse the existing Plasma Bolt and Heavy Missile prefabs.
- **Weapon Muzzle** under the player: where shots originate.
- **Player HUD > Action Bar > Weapons**: saved, editable gun cards. `WeaponHUD` updates them; `WeaponSlotDrag` handles the mouse.
- `PlayerWeapons`: selection, ownership, equipping and timers. `WeaponDefinition`: weapon settings. `ProjectileVolley`: shared shot/spread calculation. `PrototypePlayer`: movement, health and the held sprite.

## Adding a weapon or slot

Duplicate a weapon folder. Give the weapon and its attacks unique IDs, assign sprites and projectile prefabs, then add the weapon to **Catalog**. Put it in **Starting Unlocked** to try it immediately. All attack values are editable assets; `AbilityDefinition` is the shared attack-settings type for guns and abilities.

Add/change entries in **Gun Slots** before Play. The HUD follows that list instead of assuming two guns.

## Shop connection

Validate the item and ownership before spending `PlayerWallet`. Call `Unlock(weapon)` after a purchase, then `TryEquip(slot, weapon)` during an allowed equipment change. `CanEquip` checks first; `TrySwapSlots` rearranges guns. `LoadoutChanged` notifies UI.

The shop can use `SetEquipmentChangesAllowed` and `SetGameplayInputEnabled`. It must also pause/block movement and ability input. Purchases are per-run; pausing preserves them.
