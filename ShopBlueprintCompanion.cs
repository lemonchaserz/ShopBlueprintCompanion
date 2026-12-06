using System;
using System.Collections.Generic;
using System.Linq;
using Oxide.Core.Plugins;

namespace Oxide.Plugins
{
    [Info("Shop Blueprint Companion", "lemonchaserz", "0.5.3")]
    [Description("Synchronizes Shop permissions with a player's learned Rust blueprints.")]
    public class ShopBlueprintCompanion : RustPlugin
    {
        private const string BlueprintPrefix = "shop.bp.";
        private readonly Dictionary<int, string> itemPermissions = new Dictionary<int, string>();

        private sealed class WorkbenchTier
        {
            public readonly int Level;
            public readonly string Permission;
            public readonly HashSet<int> Recipes = new HashSet<int>();

            public WorkbenchTier(int level)
            {
                Level = level;
                Permission = "shop.tier" + level;
            }

            public bool IsComplete(HashSet<int> known)
            {
                return Recipes.Count > 0 && Recipes.IsSubsetOf(known);
            }
        }

        private readonly WorkbenchTier[] tiers =
        {
            new WorkbenchTier(1), new WorkbenchTier(2), new WorkbenchTier(3)
        };

        private const string UsePermission = "shopblueprintcompanion.use";
        private const string AdminPermission = "shopblueprintcompanion.admin";
        private readonly Dictionary<string, float> nextManualSync = new Dictionary<string, float>();

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                { "Denied", "You do not have permission to use /shopbp." },
                { "AdminOnly", "Only admins can check another player." },
                { "PlayerUsage", "Use /shopbp player <online Steam ID or quoted name> [command]." },
                { "NoPlayer", "Use a unique online player name or Steam ID." },
                { "Loading", "Blueprint data is still loading. Try again in a moment." },
                { "Unavailable", "The Shop catalog or workbench data is unavailable. Try again after it loads." },
                { "Ambiguous", "Several listings share that name. Use the item shortname." },
                { "UnknownItem", "No blueprint-linked listing matches that item." },
                { "Usage", "Use /shopbp, /shopbp missing tier1|tier2|tier3 [page], /shopbp item <name>, or /shopbp sync." },
                { "Target", "{0} · " },
                { "Status", "Shop blueprint progress\n{0}\n{1}\n{2}\n{3}/{4} individual listing recipes learned.\n/shopbp missing tier1 · /shopbp item <name> · /shopbp sync" },
                { "Tier", "Tier {0} · {1}/{2} · {3}" },
                { "Unlocked", "unlocked" },
                { "Locked", "locked" },
                { "Learned", "learned" },
                { "Unknown", "unknown" },
                { "Item", "{0} · recipe {1} · Shop access {2}" },
                { "Cooldown", "Try syncing again in {0} seconds." },
                { "Mismatch", "Sync complete. {0} permissions still differ from blueprint progress. Ask an admin to check group access." },
                { "Current", "Shop access is up to date." },
                { "Synced", "Shop access synced. Permissions updated: {0}." },
                { "Complete", "{0} complete. All {1} recipes learned." },
                { "PageRange", "Choose a page from 1 to {0}." },
                { "Missing", "{0} · {1} remaining · page {2}/{3}\n{4}" },
                { "Next", "\nNext: {0} missing {1} {2}" },
            }, this, "en");
        }

        private string Message(BasePlayer reader, string key, params object[] values)
        {
            var format = lang.GetMessage(key, this, reader.UserIDString);
            return values.Length == 0 ? format : string.Format(format, values);
        }

        private const string IntervalSetting = "Online sync interval (seconds)";
        private const string CooldownSetting = "Manual sync cooldown (seconds)";
        private const int DefaultOnlineSyncInterval = 60;
        private const int DefaultManualSyncCooldown = 15;
        private int manualSyncCooldown;

        protected override void LoadDefaultConfig()
        {
            Config[IntervalSetting] = DefaultOnlineSyncInterval;
            Config[CooldownSetting] = DefaultManualSyncCooldown;
        }

        private int ReadSeconds(string setting, int fallback)
        {
            int seconds;
            if (int.TryParse(Convert.ToString(Config[setting]), out seconds) && seconds > 0)
                return seconds;
            PrintWarning(string.Format("Invalid or missing {0}. Using {1} seconds.", setting, fallback));
            return fallback;
        }

        private void Init()
        {
            manualSyncCooldown = ReadSeconds(CooldownSetting, DefaultManualSyncCooldown);
            permission.RegisterPermission(UsePermission, this);
            permission.RegisterPermission(AdminPermission, this);
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            nextManualSync.Remove(player.UserIDString);
        }

        [ChatCommand("shopbp")]
        private void BlueprintCommand(BasePlayer player, string command, string[] args)
        {
            SendReply(player, CommandResponse(player, args));
        }

        private string CommandResponse(BasePlayer caller, string[] args)
        {
            bool admin = permission.UserHasPermission(caller.UserIDString, AdminPermission);
            if (!admin && !permission.UserHasPermission(caller.UserIDString, UsePermission))
                return Message(caller, "Denied");

            var target = caller;
            if (args.Length > 0 && string.Equals(args[0], "player", StringComparison.OrdinalIgnoreCase))
            {
                if (!admin) return Message(caller, "AdminOnly");
                if (args.Length < 2) return Message(caller, "PlayerUsage");
                var matches = BasePlayer.activePlayerList.Where(p => p.UserIDString == args[1] ||
                    string.Equals(p.displayName, args[1], StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
                if (matches.Length != 1) return Message(caller, "NoPlayer");
                target = matches[0];
                args = args.Skip(2).ToArray();
            }

            var known = GetLearnedRecipes(target);
            if (known == null || target.IsReceivingSnapshot)
                return Message(caller, "Loading");
            string prefix = target == caller ? "" : Message(caller, "Target", target.displayName);
            string action = args.Length == 0 ? "status" : args[0].ToLowerInvariant();
            switch (action)
            {
                case "status":
                    if (args.Length > 1) break;
                    if (!HasFullProgressData()) return Message(caller, "Unavailable");
                    return prefix + Message(caller, "Status",
                        TierStatus(caller, target, known, tiers[0]),
                        TierStatus(caller, target, known, tiers[1]),
                        TierStatus(caller, target, known, tiers[2]),
                        itemPermissions.Keys.Count(known.Contains), itemPermissions.Count);
                case "missing":
                    if (args.Length < 2 || args.Length > 3) break;
                    return MissingResponse(caller, target, known, args, prefix);
                case "item":
                    if (args.Length < 2) break;
                    if (itemPermissions.Count == 0) return Message(caller, "Unavailable");
                    return ItemResponse(caller, target, known, args, prefix);
                case "sync":
                    if (args.Length != 1) break;
                    if (!HasFullProgressData()) return Message(caller, "Unavailable");
                    return ManualSync(caller, target, known, prefix);
            }
            return Message(caller, "Usage");
        }

        private bool HasFullProgressData()
        {
            return itemPermissions.Count > 0 && tiers.All(tier => tier.Recipes.Count > 0);
        }

        private string MissingResponse(BasePlayer caller, BasePlayer target, HashSet<int> known, string[] args, string prefix)
        {
            int page = 1;
            if (args.Length == 3 && !int.TryParse(args[2], out page)) return Message(caller, "Usage");
            var tier = args[1].ToLowerInvariant();
            var workbench = tiers.FirstOrDefault(entry => tier == "tier" + entry.Level);
            if (workbench == null) return Message(caller, "Usage");
            if (workbench.Recipes.Count == 0) return Message(caller, "Unavailable");
            string command = target == caller ? "/shopbp" : "/shopbp player " + target.UserIDString;
            var recipes = workbench.Recipes;
            const int pageSize = 8;
            var names = recipes.Where(id => !known.Contains(id)).Select(id => ItemManager.FindItemDefinition(id).displayName.english)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
            if (names.Length == 0) return prefix + Message(caller, "Complete", tier, recipes.Count);
            int pages = (names.Length + pageSize - 1) / pageSize;
            if (page < 1 || page > pages) return prefix + Message(caller, "PageRange", pages);
            string result = prefix + Message(caller, "Missing", tier, names.Length, page, pages,
                string.Join(", ", names.Skip((page - 1) * pageSize).Take(pageSize)));
            return page < pages ? result + Message(caller, "Next", command, tier, page + 1) : result;
        }

        private string ItemResponse(BasePlayer caller, BasePlayer target, HashSet<int> known, string[] args, string prefix)
        {
            string query = string.Join(" ", args.Skip(1)).Trim();
            var item = ItemManager.FindItemDefinition(query.ToLowerInvariant());
            if (item == null || !itemPermissions.ContainsKey(item.itemid))
            {
                var found = itemPermissions.Keys.Select(id => ItemManager.FindItemDefinition(id))
                    .Where(d => d != null && string.Equals(d.displayName.english, query, StringComparison.OrdinalIgnoreCase))
                    .Take(2).ToArray();
                if (found.Length > 1) return Message(caller, "Ambiguous");
                if (found.Length == 0) return Message(caller, "UnknownItem");
                item = found[0];
            }
            return prefix + Message(caller, "Item", item.displayName.english,
                Message(caller, known.Contains(item.itemid) ? "Learned" : "Unknown"),
                Message(caller, permission.UserHasPermission(target.UserIDString, itemPermissions[item.itemid]) ? "Unlocked" : "Locked"));
        }

        private string ManualSync(BasePlayer caller, BasePlayer target, HashSet<int> known, string prefix)
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            float next;
            if (nextManualSync.TryGetValue(caller.UserIDString, out next) && next > now)
                return Message(caller, "Cooldown", (int)Math.Ceiling(next - now));
            nextManualSync[caller.UserIDString] = now + manualSyncCooldown;
            int changed = SyncPermissions(target.UserIDString, known);
            int mismatches = CountListingMismatches(target.UserIDString, known);
            mismatches += tiers.Count(tier => tier.IsComplete(known) != permission.UserHasPermission(target.UserIDString, tier.Permission));
            if (mismatches > 0) return prefix + Message(caller, "Mismatch", mismatches);
            return prefix + (changed == 0 ? Message(caller, "Current") : Message(caller, "Synced", changed));
        }

        private string TierStatus(BasePlayer caller, BasePlayer target, HashSet<int> known, WorkbenchTier tier)
        {
            return Message(caller, "Tier", tier.Level, tier.Recipes.Count(known.Contains), tier.Recipes.Count,
                Message(caller, permission.UserHasPermission(target.UserIDString, tier.Permission) ? "Unlocked" : "Locked"));
        }

        private void OnServerInitialized()
        {
            foreach (var tier in tiers)
                BuildTierRecipes(tier.Level, tier.Recipes);
            RefreshShopPermissions();
            // Also catches administrative BP resets and unlocks from other plugins.
            timer.Every(ReadSeconds(IntervalSetting, DefaultOnlineSyncInterval), SyncOnline);
        }

        private void BuildTierRecipes(int level, HashSet<int> tierRecipes)
        {
            tierRecipes.Clear();
            var definition = ItemManager.FindItemDefinition("workbench" + level);
            if (definition == null) return;
            var deployable = definition.GetComponent<ItemModDeployable>();
            if (deployable == null || deployable.entityPrefab == null) return;
            var prefab = deployable.entityPrefab.Get();
            if (prefab == null) return;
            var bench = prefab.GetComponent<Workbench>();
            if (bench == null || bench.techTrees == null) return;
            // Rust indexes workbench trees from zero (Tier 1 is level 0).
            var tree = bench.GetTechTreeForLevel(level - 1);
            if (tree == null || tree.nodes == null) return;

            foreach (var node in tree.nodes)
            {
                if (node == null || node.IsGroup() || node.itemDef == null) continue;
                var recipe = node.itemDef.Blueprint;
                if (recipe == null || recipe.defaultBlueprint || recipe.NeedsSteamDLC || recipe.NeedsSteamItem) continue;
                tierRecipes.Add(node.itemDef.itemid);
            }
        }

        private void OnPlayerConnected(BasePlayer player)
        {
            // PlayerInit has loaded the server-side blueprint record before this hook.
            Sync(player);
        }

        private void OnPluginLoaded(Plugin plugin)
        {
            if (plugin.Name == "Shop") NextTick(RefreshShopPermissions);
        }

        private void OnPluginUnloaded(Plugin plugin)
        {
            if (plugin.Name == "Shop") itemPermissions.Clear();
        }

        private void RefreshShopPermissions()
        {
            itemPermissions.Clear();
            var shop = plugins.Find("Shop");
            if (shop == null)
            {
                PrintWarning("Mevent's Shop is required to synchronize listing permissions.");
                return;
            }
            foreach (var key in permission.GetPermissions())
            {
                if (!key.StartsWith(BlueprintPrefix, StringComparison.Ordinal)) continue;
                if (!permission.PermissionExists(key, shop)) continue;
                var definition = ItemManager.FindItemDefinition(key.Substring(BlueprintPrefix.Length));
                if (definition == null)
                {
                    PrintWarning("No Rust item matches " + key);
                    continue;
                }
                itemPermissions[definition.itemid] = key;
            }
            SyncOnline();
        }

        private void OnPlayerStudyBlueprint(BasePlayer player, Item item)
        {
            // Rust calls this before it commits the unlock. Another plugin can cancel study.
            NextTick(() => Sync(player));
        }

        private void OnTechTreeNodeUnlock(Workbench bench, TechTreeData.NodeInstance node, BasePlayer player)
        {
            NextTick(() => Sync(player));
        }

        private void SyncOnline()
        {
            foreach (var player in BasePlayer.activePlayerList) Sync(player);
        }

        private static HashSet<int> GetLearnedRecipes(BasePlayer player)
        {
            if (player == null || !player.IsConnected) return null;
            var info = player.PersistantPlayerInfo;
            if (info == null) return null;
            return info.unlockedItems == null ? new HashSet<int>() : new HashSet<int>(info.unlockedItems);
        }

        private void Sync(BasePlayer player)
        {
            var known = GetLearnedRecipes(player);
            if (known == null) return;

            SyncPermissions(player.UserIDString, known);
        }

        private int SyncPermissions(string userId, HashSet<int> known)
        {
            var directPermissions = permission.GetUserData(userId).Perms;
            int changed = 0;
            foreach (var listing in itemPermissions)
            {
                bool earned = known.Contains(listing.Key);
                if (UpdateDirectGrant(userId, directPermissions, listing.Value, earned))
                    changed++;
            }

            foreach (var tier in tiers)
            {
                // An unavailable workbench tree is insufficient evidence to revoke access.
                if (tier.Recipes.Count == 0) continue;
                bool earned = tier.IsComplete(known);
                if (UpdateDirectGrant(userId, directPermissions, tier.Permission, earned))
                    changed++;
            }

            return changed;
        }

        private int CountListingMismatches(string userId, HashSet<int> known)
        {
            // Effective access includes group grants, which the companion leaves under admin control.
            return itemPermissions.Count(listing =>
                known.Contains(listing.Key) != permission.UserHasPermission(userId, listing.Value));
        }

        private bool UpdateDirectGrant(string userId, HashSet<string> directPermissions, string key, bool earned)
        {
            // Shop registers keys from its catalog. Only manage this player's direct grants.
            if (directPermissions.Contains(key) == earned || !permission.PermissionExists(key)) return false;
            if (earned) permission.GrantUserPermission(userId, key, null);
            else permission.RevokeUserPermission(userId, key);
            return directPermissions.Contains(key) == earned;
        }
    }
}
