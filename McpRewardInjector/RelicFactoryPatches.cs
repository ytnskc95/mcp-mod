using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 拦截 RelicFactory.PullNextRelicFromBack，在商店生成遗物时注入预设遗物。
///
/// 工作流程（与卡牌奖励注入一致）：
///   1. 进入商店前，通过 API 向 ShopRelicRewardPool 添加遗物 ID
///   2. MerchantRoom.Enter → MerchantInventory.PopulateRelicEntries
///      → 对每个槽位调用 RelicFactory.PullNextRelicFromBack(player, rarity, blacklist)
///   3. 本 Patch 在每次调用时检查 pool 中是否有待注入的遗物
///   4. 如果有，按 FIFO 顺序取出，强制返回该遗物（忽略槽位原始稀有度）
///   5. 从 GrabBag 中移除，保持与原始逻辑一致
/// </summary>
[HarmonyPatch(typeof(RelicFactory))]
public static class RelicFactoryPatches
{
    [HarmonyPatch(nameof(RelicFactory.PullNextRelicFromBack))]
    [HarmonyPatch(new[] { typeof(Player), typeof(RelicRarity), typeof(IEnumerable<RelicModel>) })]
    [HarmonyPrefix]
    public static bool PullNextRelicFromBack_Prefix(
        ref RelicModel __result,
        Player player,
        RelicRarity rarity,
        IEnumerable<RelicModel> blacklist)
    {
        if (!RewardPool.IsShopRewardEnabled || !RewardPool.HasAnyShopRelicRewards())
            return true;

        // 从队列中尝试取出下一个待注入的遗物
        var nextRelicId = RewardPool.PeekNextShopRelicId();
        if (nextRelicId == null)
            return true;

        // 在 ModelDb 中查找目标遗物
        RelicModel? targetRelic = ModelDb.AllRelics
            .FirstOrDefault(r => string.Equals(r.Id.Entry, nextRelicId, StringComparison.OrdinalIgnoreCase));

        if (targetRelic == null)
        {
            McpMod.Logger.Error($"[RelicFactoryPatches] Relic '{nextRelicId}' not found in ModelDb, skipping injection");
            RewardPool.ConsumeNextShopRelicId(); // 消耗掉无效的 ID，避免卡住
            return true; // 回退到原始逻辑
        }

        // 检查是否在黑名单中（已经在商店中的遗物）
        var blacklistSet = (blacklist as RelicModel[]) ?? blacklist.ToArray();
        if (blacklistSet.Contains(targetRelic))
        {
            McpMod.Logger.Info($"[RelicFactoryPatches] Relic '{nextRelicId}' is in blacklist, skipping");
            RewardPool.ConsumeNextShopRelicId();
            return true;
        }

        // 检查运行中是否可用
        if (!targetRelic.IsAllowed(player.RunState))
        {
            McpMod.Logger.Info($"[RelicFactoryPatches] Relic '{nextRelicId}' is not allowed in current run, skipping");
            RewardPool.ConsumeNextShopRelicId();
            return true;
        }

        // 成功注入
        RewardPool.ConsumeNextShopRelicId();
        __result = targetRelic;

        // 与原逻辑一致：从 GrabBag 中移除，避免后续重复出现
        player.RelicGrabBag.Remove(targetRelic);
        player.RunState.SharedRelicGrabBag.Remove(targetRelic);

        McpMod.Logger.Info($"[RelicFactoryPatches] Injected relic '{targetRelic.Id}' (requested: '{nextRelicId}', slot rarity was: {rarity})");
        return false;
    }
}
