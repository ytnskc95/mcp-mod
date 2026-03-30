using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Rooms;
using McpMod.McpPlayerManager;

namespace McpMod.McpShopManager;

/// <summary>
/// 商店遗物查询工具
/// </summary>
public static class ShopRelicUtils
{
    private static MerchantRoom? GetCurrentMerchantRoom()
    {
        var player = PlayerUtils.GetCurrentPlayer();
        if (player == null) return null;
        return player.RunState.CurrentRoom as MerchantRoom;
    }

    /// <summary>
    /// 查询当前商店中的所有遗物
    /// </summary>
    public static object GetShopRelics()
    {
        var merchantRoom = GetCurrentMerchantRoom();
        if (merchantRoom == null)
            return new { status = "error", message = "Not in a shop room." };

        var inventory = merchantRoom.Inventory;
        if (inventory == null)
            return new { status = "error", message = "Shop inventory not initialized." };

        var relics = inventory.RelicEntries.Select((entry, index) => new
        {
            index,
            entry_id = entry.Model?.Id.Entry ?? "(sold out)",
            name = entry.Model?.Title?.GetRawText() ?? "(sold out)",
            rarity = entry.Model?.Rarity.ToString() ?? "N/A",
            cost = entry.IsStocked ? entry.Cost : 0,
            isStocked = entry.IsStocked,
        }).ToList();

        return new { status = "ok", relicCount = relics.Count, relics };
    }
}
