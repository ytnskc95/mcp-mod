using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using McpMod.McpPlayerManager;

namespace McpMod.McpShopManager;

/// <summary>
/// Replace a shop relic slot with a specific relic.
/// Validates:
///   1. Player is in a shop
///   2. Target slot exists and is stocked
///   3. Replacement relic exists in player's grab bag OR shared grab bag
///   4. Replacement relic has the SAME rarity as the slot's current relic
///   5. Player doesn't already own it
/// </summary>
public static class ShopRelicReplacer
{
    /// <summary>
    /// List relics available for replacement at a given slot index.
    /// Returns all relics in the grab bag(s) matching the slot's rarity.
    /// </summary>
    public static object ListAvailableForSlot(int slotIndex)
    {
        var (player, inventory, error) = GetShopContext();
        if (error != null) return new { status = "error", message = error };

        var entries = inventory!.RelicEntries;
        if (slotIndex < 0 || slotIndex >= entries.Count)
            return new { status = "error", message = $"Invalid slot index {slotIndex}. Shop has {entries.Count} relic slots." };

        var entry = entries[slotIndex];
        if (!entry.IsStocked || entry.Model == null)
            return new { status = "error", message = $"Slot {slotIndex} is sold out." };

        var currentRarity = entry.Model.Rarity;
        var available = GetAvailableRelicsForRarity(player!, currentRarity);

        return new
        {
            status = "ok",
            slot_index = slotIndex,
            current_relic = new
            {
                id = entry.Model.Id.Entry,
                name = entry.Model.Title?.GetRawText(),
                rarity = currentRarity.ToString(),
                cost = entry.Cost
            },
            available = available.Select(r => new
            {
                id = r.Id.Entry,
                name = r.Title?.GetRawText(),
                rarity = r.Rarity.ToString()
            }).OrderBy(r => r.id).ToArray()
        };
    }

    /// <summary>
    /// Replace the relic at slotIndex with the specified relic.
    /// </summary>
    public static object ReplaceSlot(int slotIndex, string relicNameOrId)
    {
        var (player, inventory, error) = GetShopContext();
        if (error != null) return new { status = "error", message = error };

        var entries = inventory!.RelicEntries;
        if (slotIndex < 0 || slotIndex >= entries.Count)
            return new { status = "error", message = $"Invalid slot index {slotIndex}. Shop has {entries.Count} relic slots." };

        var entry = entries[slotIndex];
        if (!entry.IsStocked || entry.Model == null)
            return new { status = "error", message = $"Slot {slotIndex} is sold out." };

        var targetRarity = entry.Model.Rarity;

        // Resolve the replacement relic
        var (relic, resolveError) = ResolveRelic(relicNameOrId, targetRarity, player!);
        if (resolveError != null)
            return new { status = "error", message = resolveError };

        // Check player doesn't already own it
        if (player!.Relics.Any(r => r.Id == relic!.Id))
            return new { status = "error", message = $"Player already owns '{relic!.Id.Entry}'." };

        var oldId = entry.Model.Id.Entry;
        var oldName = entry.Model.Title?.GetRawText();

        // Perform the replacement via reflection (SetModel is private)
        try
        {
            var mutableRelic = relic!.ToMutable();
            var modelProp = typeof(MerchantRelicEntry).GetProperty("Model",
                BindingFlags.Public | BindingFlags.Instance);
            modelProp?.SetValue(entry, mutableRelic);

            // Recalculate cost
            entry.CalcCost();

            // Remove from grab bag so it won't appear again
            player.RelicGrabBag.Remove(relic);
            player.RunState.SharedRelicGrabBag.Remove(relic);

            McpMod.Logger.Info($"[ShopRelicReplacer] Slot {slotIndex}: {oldId} → {relic.Id.Entry}");

            return new
            {
                status = "ok",
                message = $"Replaced slot {slotIndex}: {oldName} → {relic.Title?.GetRawText()}",
                slot_index = slotIndex,
                old_relic = oldId,
                new_relic = new
                {
                    id = relic.Id.Entry,
                    name = relic.Title?.GetRawText(),
                    rarity = relic.Rarity.ToString(),
                    cost = entry.Cost
                }
            };
        }
        catch (Exception ex)
        {
            return new { status = "error", message = $"Failed to replace: {ex.Message}" };
        }
    }

    /// <summary>
    /// Get all grab bag relics matching a rarity (union of player + shared bags).
    /// Excludes relics the player already owns and those blacklisted from shops.
    /// </summary>
    private static List<RelicModel> GetAvailableRelicsForRarity(Player player, RelicRarity rarity)
    {
        var result = new HashSet<RelicModel>();
        var runState = player.RunState;
        var ownedIds = new HashSet<ModelId>(player.Relics.Select(r => r.Id));

        // Player's grab bag
        var playerBag = player.RelicGrabBag;
        AddFromBag(playerBag, rarity, ownedIds, runState, result);

        // Shared grab bag
        var sharedBag = runState.SharedRelicGrabBag;
        AddFromBag(sharedBag, rarity, ownedIds, runState, result);

        return result.ToList();
    }

    private static void AddFromBag(RelicGrabBag bag, RelicRarity rarity,
        HashSet<ModelId> ownedIds, RunState runState, HashSet<RelicModel> result)
    {
        try
        {
            // Access internal _deques via reflection
            var dequesField = typeof(RelicGrabBag).GetField("_deques",
                BindingFlags.NonPublic | BindingFlags.Instance);
            var deques = dequesField?.GetValue(bag) as Dictionary<RelicRarity, List<RelicModel>>;
            if (deques == null) return;

            if (deques.TryGetValue(rarity, out var list))
            {
                foreach (var relic in list)
                {
                    if (!ownedIds.Contains(relic.Id) && relic.IsAllowed(runState))
                        result.Add(relic);
                }
            }
        }
        catch { }
    }

    /// <summary>
    /// Resolve a relic by ID or localized name. Validate rarity match and bag availability.
    /// </summary>
    private static (RelicModel? relic, string? error) ResolveRelic(string nameOrId, RelicRarity requiredRarity, Player player)
    {
        // Try exact ID match first
        var relic = ModelDb.AllRelics
            .FirstOrDefault(r => string.Equals(r.Id.Entry, nameOrId, StringComparison.OrdinalIgnoreCase));

        // Try title match
        if (relic == null)
        {
            var matches = ModelDb.AllRelics
                .Where(r => r.Rarity == requiredRarity)
                .Where(r => (r.Title?.GetRawText() ?? "").Contains(nameOrId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 1) relic = matches[0];
            else if (matches.Count > 1)
                return (null, $"Ambiguous: '{nameOrId}' matches {matches.Count} relics: " +
                    string.Join(", ", matches.Select(r => $"{r.Id.Entry}({r.Title?.GetRawText()})")) +
                    ". Use exact Entry ID.");
        }

        if (relic == null)
            return (null, $"Relic '{nameOrId}' not found.");

        // Rarity check
        if (relic.Rarity != requiredRarity)
            return (null, $"Rarity mismatch: '{relic.Id.Entry}' is {relic.Rarity}, but slot requires {requiredRarity}. Only same-rarity replacement allowed.");

        // Grab bag check
        var available = GetAvailableRelicsForRarity(player, requiredRarity);
        if (!available.Any(r => r.Id == relic.Id))
            return (null, $"Relic '{relic.Id.Entry}' is not in the grab bag. It may have already been pulled or is not available in this run.");

        return (relic, null);
    }

    private static (Player? player, MerchantInventory? inventory, string? error) GetShopContext()
    {
        var player = PlayerUtils.GetCurrentPlayer();
        if (player == null)
            return (null, null, "Player not found.");

        var merchantRoom = player.RunState.CurrentRoom as MegaCrit.Sts2.Core.Rooms.MerchantRoom;
        if (merchantRoom == null)
            return (null, null, "Not in a shop room.");

        var inventory = merchantRoom.Inventory;
        if (inventory == null)
            return (null, null, "Shop inventory not initialized.");

        return (player, inventory, null);
    }
}
