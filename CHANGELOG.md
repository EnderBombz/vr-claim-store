# Changelog

## 2.2.1

- `/claimstore` (or `/claimstore open`) now opens the store window and is described in `/help`.
- Players without the mod installed get a message explaining how to use the window or the purchase commands.

## 2.2.0

- New store window: press Ctrl+L (rebindable) or type `.claimstore` to buy claim blocks and areas without commands.
- Shows your rusty gears, current limits, prices and the total cost before you buy.
- "Max" button picks the largest amount you can afford.
- The window is optional: players without the mod can still join and use the `/claimstore` commands.
- Purchases are always validated by the server, and are refused if the price changed while the window was open.
- Purchase messages are now available in English and Brazilian Portuguese.

## 2.1.0

- Updated for Vintage Story 1.22 (.NET 10). Tested on 1.22.8.
- Fixed an exploit that allowed players to get claim areas for free by entering a very large amount.
- Purchase commands now reject zero, negative or excessively large amounts.
- No config changes: your existing prices are kept.
