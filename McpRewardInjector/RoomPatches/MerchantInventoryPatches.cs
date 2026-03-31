using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector.RoomPatches;

/// <summary>
/// Patches MerchantInventory creation to inject queued relics into slots 1 &amp; 2.
/// 兼容多版本：查找 CreateForNormalMerchant / CreateInventory / Create 等候选名
/// </summary>
public static class MerchantInventoryPatches
{
    private static readonly string[] CreateCandidates =
        ["CreateForNormalMerchant", "CreateInventory", "Create", "CreateForMerchant"];

    public static void Apply(Harmony harmony)
    {
        var method = FindCreateMethod();
        if (method != null)
        {
            harmony.Patch(method,
                postfix: new HarmonyMethod(typeof(MerchantInventoryPatches), nameof(CreatePostfix)));
            McpMod.Logger.Info($"[Patch] MerchantInventory create → {method.Name}");
        }
        else
        {
            McpMod.Logger.Error(
                "[Patch] MerchantInventory: no create method found, shop relic slot injection won't work");
        }
    }

    private static MethodInfo? FindCreateMethod()
    {
        var type = typeof(MerchantInventory);
        foreach (var name in CreateCandidates)
        {
            var method = AccessTools.Method(type, name);
            if (method != null && method.DeclaringType == type) return method;
        }

        // Fallback: static method returning MerchantInventory with Player parameter
        return type.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m => m.ReturnType == typeof(MerchantInventory)
                                 && m.GetParameters().Any(p => p.ParameterType == typeof(Player)));
    }

    /// <summary>
    /// Postfix: after inventory is created, replace slot 0 &amp; 1 with queued relics.
    /// The __result parameter receives the return value from the patched method.
    /// </summary>
    public static void CreatePostfix(MerchantInventory __result, Player player)
    {
        if (!RewardPool.HasAnyShopSlotRelics()) return;

        var entries = __result.RelicEntries;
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

            if (!IsInGrabBag(player, canonical))
            {
                McpMod.Logger.Error($"[ShopRelicInject] Relic '{relicId}' not in grab bag, skipping");
                continue;
            }

            if (player.Relics.Any(r => r.Id == canonical.Id))
            {
                McpMod.Logger.Error($"[ShopRelicInject] Player already owns '{relicId}', skipping");
                continue;
            }

            var entry = entries[slotIdx];
            var oldId = entry.Model?.Id.Entry ?? "(empty)";

            try
            {
                var mutable = canonical.ToMutable();

                // MerchantRelicEntry.Model — try direct property set, fall back to reflection
                var modelProp = typeof(MerchantRelicEntry).GetProperty("Model",
                    BindingFlags.Public | BindingFlags.Instance);
                modelProp?.SetValue(entry, mutable);

                entry.CalcCost();

                player.RelicGrabBag.Remove(canonical);
                player.RunState.SharedRelicGrabBag.Remove(canonical);

                McpMod.Logger.Info($"[ShopRelicInject] Slot {slotIdx}: {oldId} → {relicId} (cost: {entry.Cost})");
            }
            catch (Exception ex)
            {
                McpMod.Logger.Error(
                    $"[ShopRelicInject] Failed to inject '{relicId}' into slot {slotIdx}: {ex.Message}");
            }

            slotIdx++;
        }
    }

    private static bool IsInGrabBag(Player player, RelicModel relic)
    {
        if (player.RelicGrabBag.Contains(relic) || player.RunState.SharedRelicGrabBag.Contains(relic)) return true;
        return false;
    }
}