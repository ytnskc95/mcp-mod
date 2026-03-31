using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 拦截 RelicFactory.PullNextRelicFromBack，在商店生成第三格遗物（Shop rarity）时注入预设遗物。
///
/// 兼容多版本：
///   - v0.99:  PullNextRelicFromBack(Player, RelicRarity, IEnumerable&lt;RelicModel&gt;)
///   - v0.101: PullNextRelicFromBack(Player, RelicRarity, Func&lt;RelicModel, bool&gt;)
///
/// 工作流程（与卡牌奖励注入一致）：
///   1. 进入商店前，通过 API 向 ShopRelicQueue 添加 Shop 遗物 ID
///   2. MerchantRoom.Enter → MerchantInventory.PopulateRelicEntries
///      → 3次 PullNextRelicFromBack: slot0(random), slot1(random), slot2(Shop)
///   3. 本 Patch 仅在 rarity == Shop 时拦截（第三格），从队列取出一个遗物
///   4. 每次进商店最多消耗一个，多余的留到下次
/// </summary>
public static class RelicFactoryPatches
{
    public static void Apply(Harmony harmony)
    {
        var type = typeof(RelicFactory);
        var methodName = nameof(RelicFactory.PullNextRelicFromBack);

        // v0.99: PullNextRelicFromBack(Player, RelicRarity, IEnumerable<RelicModel>)
        var blacklistOverload = AccessTools.Method(type, methodName,
            [typeof(Player), typeof(RelicRarity), typeof(IEnumerable<RelicModel>)]);

        if (blacklistOverload != null)
        {
            harmony.Patch(blacklistOverload,
                prefix: new HarmonyMethod(typeof(RelicFactoryPatches), nameof(PullNextRelic_Blacklist_Prefix)));
            McpMod.Logger.Info($"[Patch] RelicFactory.{methodName} (blacklist overload, v0.99)");
            return;
        }

        // v0.101: PullNextRelicFromBack(Player, RelicRarity, Func<RelicModel, bool>)
        var filterOverload = AccessTools.Method(type, methodName,
            [typeof(Player), typeof(RelicRarity), typeof(Func<RelicModel, bool>)]);

        if (filterOverload != null)
        {
            harmony.Patch(filterOverload,
                prefix: new HarmonyMethod(typeof(RelicFactoryPatches), nameof(PullNextRelic_Filter_Prefix)));
            McpMod.Logger.Info($"[Patch] RelicFactory.{methodName} (filter overload, v0.101)");
            return;
        }

        McpMod.Logger.Error($"[Patch] RelicFactory: no {methodName} overload found, shop relic injection won't work");
    }

    /// <summary>
    /// Prefix for v0.99: IEnumerable&lt;RelicModel&gt; blacklist overload
    /// </summary>
    public static bool PullNextRelic_Blacklist_Prefix(
        ref RelicModel __result,
        Player player,
        RelicRarity rarity,
        IEnumerable<RelicModel> blacklist)
    {
        var blacklistSet = blacklist as RelicModel[] ?? blacklist.ToArray();
        return TryInjectShopRelic(ref __result, player, rarity,
            relic => blacklistSet.Contains(relic));
    }

    /// <summary>
    /// Prefix for v0.101: Func&lt;RelicModel, bool&gt; filter overload.
    /// filter returns true for relics that pass (are allowed), so a relic is "blacklisted" when !filter(relic).
    /// </summary>
    public static bool PullNextRelic_Filter_Prefix(
        ref RelicModel __result,
        Player player,
        RelicRarity rarity,
        Func<RelicModel, bool> filter)
    {
        return TryInjectShopRelic(ref __result, player, rarity,
            relic => !filter(relic));
    }

    /// <summary>
    /// Shared injection logic. Returns false to skip original method, true to let it run.
    /// isBlacklisted: returns true if the given relic should be rejected (in blacklist / not passing filter).
    /// </summary>
    private static bool TryInjectShopRelic(
        ref RelicModel result,
        Player player,
        RelicRarity rarity,
        Func<RelicModel, bool> isBlacklisted)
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
        var targetRelic = ModelDb.AllRelics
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

        // 检查是否在黑名单中 / 未通过 filter
        if (isBlacklisted(targetRelic))
        {
            McpMod.Logger.Info(
                $"[RelicFactoryPatches] Relic '{nextRelicId}' is blacklisted/filtered, consuming and skipping");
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
        result = targetRelic;

        // 与原逻辑一致：从 GrabBag 中移除，避免后续重复出现
        player.RelicGrabBag.Remove(targetRelic);
        player.RunState.SharedRelicGrabBag.Remove(targetRelic);

        McpMod.Logger.Info($"[RelicFactoryPatches] Injected shop relic '{targetRelic.Id}' into slot 2 (Shop)");
        return false;
    }
}