using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.McpRewardInjector.RoomPatches;

/// <summary>
/// Patches MerchantInventory.CreateForNormalMerchant to inject queued relics
/// into shop slots 1 &amp; 2 after the inventory is created.
///
/// For each queued relic:
///   1. Check it exists in the player's grab bag (player or shared)
///   2. Find a slot to replace (tries slot 0 first, then slot 1)
///   3. Replace the MerchantRelicEntry.Model with the queued relic
///   4. Remove the relic from grab bag (so it won't appear again)
///   5. Recalculate cost
/// </summary>
[HarmonyPatch(typeof(MerchantInventory), nameof(MerchantInventory.CreateForNormalMerchant))]
public class MerchantInventoryPatches
{
    [HarmonyPostfix]
    public static void Postfix(MerchantInventory __result, Player player)
    {
        if (!RewardPool.HasAnyShopSlotRelics()) return;

        var entries = __result.RelicEntries;
        // Slots 0 and 1 are the rollable slots; slot 2 is Shop-rarity
        int maxSlots = Math.Min(2, entries.Count);
        int slotIdx = 0;

        while (slotIdx < maxSlots && RewardPool.HasAnyShopSlotRelics())
        {
            var relicId = RewardPool.ConsumeNextShopSlotRelicId();
            if (relicId == null) break;

            var canonical = ModelDb.AllRelics
                .FirstOrDefault(r => string.Equals(r.Id.Entry, relicId, StringComparison.OrdinalIgnoreCase));
            if (canonical == null)
            {
                McpMod.Logger.Error($"[ShopRelicInject] Relic '{relicId}' not found in ModelDb, skipping");
                continue;
            }

            // Check grab bag
            if (!IsInGrabBag(player, canonical))
            {
                McpMod.Logger.Error($"[ShopRelicInject] Relic '{relicId}' not in grab bag, skipping");
                continue;
            }

            // Check not already owned
            if (player.Relics.Any(r => r.Id == canonical.Id))
            {
                McpMod.Logger.Error($"[ShopRelicInject] Player already owns '{relicId}', skipping");
                continue;
            }

            var entry = entries[slotIdx];
            var oldId = entry.Model?.Id.Entry ?? "(empty)";

            try
            {
                // Create mutable copy and set on entry
                var mutable = canonical.ToMutable();

                // MerchantRelicEntry.Model has a private setter — use reflection
                var modelProp = typeof(MerchantRelicEntry).GetProperty("Model",
                    BindingFlags.Public | BindingFlags.Instance);
                modelProp?.SetValue(entry, mutable);

                // Recalculate cost (uses player.PlayerRng.Shops)
                entry.CalcCost();

                // Remove from grab bag so it won't appear elsewhere
                player.RelicGrabBag.Remove(canonical);
                player.RunState.SharedRelicGrabBag.Remove(canonical);

                McpMod.Logger.Info($"[ShopRelicInject] Slot {slotIdx}: {oldId} → {relicId} (cost: {entry.Cost})");
            }
            catch (Exception ex)
            {
                McpMod.Logger.Error($"[ShopRelicInject] Failed to inject '{relicId}' into slot {slotIdx}: {ex.Message}");
            }

            slotIdx++;
        }
    }

    private static bool IsInGrabBag(Player player, RelicModel relic)
    {
        // Check player's personal bag
        if (player.RelicGrabBag.Contains(relic)) return true;
        // Check shared bag
        if (player.RunState.SharedRelicGrabBag.Contains(relic)) return true;
        return false;
    }
}
