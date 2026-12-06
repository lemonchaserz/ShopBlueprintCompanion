## How it works
Shop Blueprint Companion synchronizes a player's Shop permissions with learned Rust recipes. Learning a blueprint in inventory or unlocking its recipe at a workbench grants access. Reopen the Shop category to see the item. Completing a workbench tree can unlock additional listings.

## Requirements
Requires Mevent's paid Shop plugin, purchased separately. That plugin can be found here:
* [Mevent's Shop - Lone.Design](https://lone.design/product/shop-rust-plugin/)
* [Mevent's Shop - Codefling](https://codefling.com/plugins/shop)

## Installation
1. Install Shop and complete its template setup with /shop.install.
3. Place `ShopBlueprintCompanion.cs` in oxide/plugins/ and reload the Shop plugin.

## Permissions
* <shopblueprintcompanion.use> - aloows users to check their own progress or sync their blueprints
* <shopblueprintcompanion.admin> - allows admin to check other players progress or synctheir blueprints

## Chat Commands
* /shopbp - shows tier and individual recipe progress.
* /shopbp item <shortname> - checks recipe and access for one item.
* /shopbp missing tier1 - lists outstanding recipes for a tier.
* /shopbp sync  - rechecks direct permissions.
* /shopbp player <online Steam ID or quoted name> - lets admins check or sync another player.

## Configuration

```json
{    
  "Manual sync cooldown (seconds)": 15,    
  "Online sync interval (seconds)": 60    
}
```
- **Manual sync cooldown** — How long a player or admin must wait between uses of `/shopbp sync`.
- **Online sync interval** — How often the companion rechecks Shop access for connected players. It also checks when a player connects or learns a blueprint.

## Localization

On first load, the companion creates its English language file at `oxide/lang/en/ShopBlueprintCompanion.json`. To add a translation, copy the file into the appropriate language folder, such as `oxide/lang/fr/ShopBlueprintCompanion.json`, and translate the message values.

Keep the message keys, numbered placeholders such as `{0}`, and command names such as `/shopbp` intact. Use `\n` for a line break.

```json
{
  "Denied": "You do not have permission to use /shopbp.",
  "AdminOnly": "Only admins can check another player.",
  "PlayerUsage": "Use /shopbp player <online Steam ID or quoted name> [command].",
  "NoPlayer": "Use a unique online player name or Steam ID.",
  "Loading": "Blueprint data is still loading. Try again in a moment.",
  "Unavailable": "The Shop catalog or workbench data is unavailable. Try again after it loads.",
  "Ambiguous": "Several listings share that name. Use the item shortname.",
  "UnknownItem": "No blueprint-linked listing matches that item.",
  "Usage": "Use /shopbp, /shopbp missing tier1|tier2|tier3 [page], /shopbp item <name>, or /shopbp sync.",
  "Target": "{0} · ",
  "Status": "Shop blueprint progress\n{0}\n{1}\n{2}\n{3}/{4} individual listing recipes learned.\n/shopbp missing tier1 · /shopbp item <name> · /shopbp sync",
  "Tier": "Tier {0} · {1}/{2} · {3}",
  "Unlocked": "unlocked",
  "Locked": "locked",
  "Learned": "learned",
  "Unknown": "unknown",
  "Item": "{0} · recipe {1} · Shop access {2}",
  "Cooldown": "Try syncing again in {0} seconds.",
  "Mismatch": "Sync complete. {0} permissions still differ from blueprint progress. Ask an admin to check group access.",
  "Current": "Shop access is up to date.",
  "Synced": "Shop access synced. Permissions updated: {0}.",
  "Complete": "{0} complete. All {1} recipes learned.",
  "PageRange": "Choose a page from 1 to {0}.",
  "Missing": "{0} · {1} remaining · page {2}/{3}\n{4}",
  "Next": "\nNext: {0} missing {1} {2}"
}
```
## License and Credits

**Companion source code**  
Shop Blueprint Companion (`ShopBlueprintCompanion.cs`) is copyright © 2026 lemonchaserz and is released under the MIT License. The full license text is included in the source file.

**Shop preset**  
The optional preset (`Default.json`) credit goes to **fullwiped** for the Shop Config that provided the foundation for the preset’s pricing and bundle quantities. The MIT License applies only to the companion source code. [fullwiped’s Shop Config](https://lone.design/product/shop-config/)

**Required plugin**  
Shop Blueprint Companion integrates with **Shop** by **Mevent**, available separately.