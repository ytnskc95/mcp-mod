using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 拦截 RelicFactory.PullNextRelicFromBack，在商店生成第三格遗物（Shop rarity）时注入预设遗物。
///
/// 工作流程（与卡牌奖励注入一致）：
///   1. 进入商店前，通过 API 向 ShopRelicQueue 添加 Shop 遗物 ID
///   2. MerchantRoom.Enter → MerchantInventory.PopulateRelicEntries
///      → 3次 PullNextRelicFromBack: slot0(random), slot1(random), slot2(Shop)
///   3. 本 Patch 仅在 rarity == Shop 时拦截（第三格），从队列取出一个遗物
///   4. 每次进商店最多消耗一个，多余的留到下次
/// </summary>
[HarmonyPatch(typeof(RelicFactory))]
public static class RelicFactoryPatches
{
    [HarmonyPatch(nameof(RelicFactory.PullNextRelicFromBack))]
    [HarmonyPatch([typeof(Player), typeof(RelicRarity), typeof(IEnumerable<RelicModel>)])]
    [HarmonyPrefix]
    public static bool PullNextRelicFromBack_Prefix(
        ref RelicModel __result,
        Player player,
        RelicRarity rarity,
        IEnumerable<RelicModel> blacklist)
    {
        if (!RewardPool.IsShopRewardEnabled || !RewardPool.HasAnyShopRelicRewards())
            return true;

        // 仅拦截商店第三格（Shop rarity）
        if (rarity != RelicRarity.Shop)
            return true;

        // 从队列头部取出下一个待注入的遗物 ID
        var nextRelicId = RewardPool.PeekNextShopRelicId();
        if (nextRelicId == null)
            return true;

        // 在 ModelDb 中查找目标遗物
        RelicModel? targetRelic = ModelDb.AllRelics
            .FirstOrDefault(r => string.Equals(r.Id.Entry, nextRelicId, StringComparison.OrdinalIgnoreCase));

        if (targetRelic == null)
        {
            McpMod.Logger.Error(
                $"[RelicFactoryPatches] Relic '{nextRelicId}' not found in ModelDb, consuming and skipping");
            RewardPool.ConsumeNextShopRelicId();
            return true;
        }

        // 安全检查：必须是 Shop rarity（添加时已验证，这里双重保险）
        if (targetRelic.Rarity != RelicRarity.Shop)
        {
            McpMod.Logger.Error(
                $"[RelicFactoryPatches] Relic '{nextRelicId}' is {targetRelic.Rarity}, not Shop. Consuming and skipping");
            RewardPool.ConsumeNextShopRelicId();
            return true;
        }

        // 检查是否在黑名单中
        var blacklistSet = blacklist as RelicModel[] ?? blacklist.ToArray();
        if (blacklistSet.Contains(targetRelic))
        {
            McpMod.Logger.Info($"[RelicFactoryPatches] Relic '{nextRelicId}' is in blacklist, consuming and skipping");
            RewardPool.ConsumeNextShopRelicId();
            return true;
        }

        // 检查运行中是否可用
        if (!targetRelic.IsAllowed(player.RunState))
        {
            McpMod.Logger.Info(
                $"[RelicFactoryPatches] Relic '{nextRelicId}' is not allowed in current run, consuming and skipping");
            RewardPool.ConsumeNextShopRelicId();
            return true;
        }

        // 成功注入
        RewardPool.ConsumeNextShopRelicId();
        __result = targetRelic;

        // 与原逻辑一致：从 GrabBag 中移除，避免后续重复出现
        player.RelicGrabBag.Remove(targetRelic);
        player.RunState.SharedRelicGrabBag.Remove(targetRelic);

        McpMod.Logger.Info($"[RelicFactoryPatches] Injected shop relic '{targetRelic.Id}' into slot 2 (Shop)");
        return false;
    }
}