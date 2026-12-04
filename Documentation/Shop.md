# Shop

A traditional upgrade shop: spend scrap on weapons, stat upgrades and timed boosts. A run starts with only the Rifle and Shotgun (1 / 2) and an empty action bar. Everything else is bought here. Its look follows the reference video's Shop / Select Trait screens. Its rules are Talos's own.

## First-time setup

After pulling, open `Assets/PlayerAbilities/Scenes/PlayerAbilities.unity`, save it, then run **Talos > Shop > Create Missing Shop** once. This creates:

- `Assets/Shop/Data/ShopCatalog.asset`: items, prices and opening rules.
- `Assets/Shop/UI/Shop.prefab`: the shop Canvas, added to the scene and connected to Game Manager and the player.
- `Assets/Shop/UI/ShopOfferCard.prefab`: one card in the list.
- `Assets/Shop/UI/PixelDroid Shop SDF.asset`: the HUD font with all printable ASCII, including `%` and `,`.

Once the shop exists, the menu refuses to run again. Edit the saved objects directly. Commit the generated assets so teammates skip this step.

## Playing

Press **B** or click **SHOP / B** under the scrap panel. The game pauses while the shop is open. **Resume Battle**, B or Esc closes it. Pick a tab, select a card, then press **Buy**.

| Tab | Buying does | Notes |
|---|---|---|
| Weapons | Unlocks the ability and puts it in the next open action-bar slot (Q, E, F, G) | Plasma Bolt, Echo Shot, Orbit Guard, Heavy Missile. Sold once. Orbit Guard and Echo Shot fire automatically. Drag slots while paused to rearrange. |
| Upgrades | Adds one rank and equips it in a free support slot | The price rises per owned rank. A new upgrade needs a free support slot, so the card shows **SLOTS FULL** when there isn't one. |
| Boosts | Starts the timed buff (Overdrive, Guard) | Buying again refreshes the timer. |

Select an owned primary to sell it for half its price. Rifle and Shotgun cost 100 scrap each, Shuriken 120 and Kunai 140. Keep at least one gun. Buying fills an open gun slot; if both are occupied, click a paused gun card to cycle in your purchase. Edit the prices and resale fraction on the shop catalog.

Purchases, scrap and ranks reset on retry with the rest of the run.

## Editing prices and items

Select `ShopCatalog.asset`:

- **Entries**: set exactly one of **Ability**, **Weapon** or **Upgrade**. Abilities are the action-bar weapons. **Weapon** is a primary gun for the 1/2 slots; all four are sold here. An upgrade with a duration is listed as a Boost automatically. **Price** is the first purchase. **Price Increase Per Rank** applies to upgrades only. **Rarity** only changes the card colour (blue, purple or gold).
- **Open Key** changes the shortcut. **Open Every Seconds** opens the shop automatically during play (0 = off).
- The item must also be in the player's own catalog (**Player Abilities**, **Player Weapons** or **Player Stats > Catalog**). Otherwise the card shows **LOCKED**.

Starting prices (scrap per kill is 10): Plasma Bolt 150, Echo Shot 200, Orbit Guard 300, Heavy Missile 400; Vitality 80 (+40/rank), Rapid Fire 100 (+50), Quick Trigger 100 (+50), Armor 120 (+60), Recovery 150 (+75); Overdrive and Guard 60.

## Code

- `ShopController` holds the rules: open/close and pausing, price, item state, and `TryBuy`. It always calls `PlayerWallet.TrySpend` before granting an item, and refunds if granting fails. Other code can listen to `Purchased` or `OpenChanged`.
- `ShopWindow` and `ShopOfferCard` only display state. Numbers in descriptions are coloured with the catalog's highlight colour. Weapons without a written description show their shot and burst damage.
- Pixel-art frames are in `Assets/Shop/Art` (9-sliced and tinted in the Inspector).
- Starting loadout lives on the `PlayerWithAbilities` prefab: **Player Weapons > Starting Unlocked** is Rifle + Shotgun, and **Player Abilities > Starting Unlocked** and each slot's **Starting Ability** are empty. Shuriken and Kunai start unowned.
- Scatter Pulse is not sold. With four slots, a fifth ability would show **SLOTS FULL** once the others are bought. Add it to the catalog if slots or unequipping are added later.
- Don't rerun **Talos > Abilities > Create Missing Passive Examples**. It adds Orbit Guard and Echo Shot back to the starting loadout.
