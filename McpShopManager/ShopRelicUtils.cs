using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using McpMod.McpPlayerManager;

namespace McpMod.McpShopManager;

/// <summary>
/// 商店遗物查询工具类
/// 提供查询当前商店中遗物和所有可用遗物的功能
///
/// 商店遗物注入通过 RewardPool.shop_relic 队列 + RelicFactoryPatches 实现：
///   进入商店前通过 API 添加遗物 ID → 进入商店时自动注入
/// </summary>
public static class ShopRelicUtils
{
    /// <summary>
    /// 获取当前商店的 MerchantRoom（如果玩家在商店中）
    /// </summary>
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
        {
            return new
            {
                status = "error",
                message = "Not in a shop room. This feature is only available when visiting a merchant."
            };
        }

        var inventory = merchantRoom.Inventory;
        if (inventory == null)
        {
            return new
            {
                status = "error",
                message = "Shop inventory not initialized."
            };
        }

        var relics = inventory.RelicEntries.Select((entry, index) => new
        {
            index,
            id = entry.Model?.Id.ToString() ?? "(sold out)",
            entry_id = entry.Model?.Id.Entry ?? "(sold out)",
            name = entry.Model?.Title?.GetRawText() ?? "(sold out)",
            rarity = entry.Model?.Rarity.ToString() ?? "N/A",
            cost = entry.IsStocked ? entry.Cost : 0,
            isStocked = entry.IsStocked,
        }).ToList();

        return new
        {
            status = "ok",
            relicCount = relics.Count,
            relics
        };
    }

    /// <summary>
    /// 列出所有可用的商店遗物（Shop rarity）
    /// </summary>
    public static object ListAllShopRelics()
    {
        try
        {
            var shopRelics = ModelDb.AllRelics
                .Where(r => r.Rarity == RelicRarity.Shop)
                .Select(r => new
                {
                    id = r.Id.ToString(),
                    entry = r.Id.Entry,
                    name = r.Title?.GetRawText() ?? r.Id.Entry,
                    merchantCost = r.MerchantCost
                })
                .OrderBy(r => r.entry)
                .ToList();

            return new
            {
                status = "ok",
                count = shopRelics.Count,
                relics = shopRelics
            };
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to list shop relics: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// 列出所有遗物（所有稀有度），用于遗物注入时查看可用 ID
    /// </summary>
    public static object ListAllRelics()
    {
        try
        {
            var relics = ModelDb.AllRelics
                .Select(r => new
                {
                    entry = r.Id.Entry,
                    name = r.Title?.GetRawText() ?? r.Id.Entry,
                    rarity = r.Rarity.ToString(),
                    merchantCost = r.MerchantCost
                })
                .OrderBy(r => r.rarity)
                .ThenBy(r => r.entry)
                .ToList();

            return new
            {
                status = "ok",
                count = relics.Count,
                relics
            };
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to list all relics: {ex.Message}"
            };
        }
    }
}
