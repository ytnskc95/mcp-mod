using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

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

        var blacklistSet = (blacklist as RelicModel[]) ?? blacklist.ToArray();
        foreach (var item in blacklistSet)
            item.AssertCanonical();

        // 候选集 = 所有同稀有度遗物，排除黑名单，并且运行中可用
        var candidates = ModelDb.AllRelics
            .Where(r => r.Rarity == rarity)
            .Where(r => !blacklistSet.Contains(r))
            .Where(r => r.IsAllowed(player.RunState))
            .ToList();

        if (candidates.Count == 0)
            return true;

        var matched = RewardPool.ExtractAllMatchesForShopRelic(candidates).ToList();
        if (matched.Count == 0)
            return true;

        var chosen = matched[^1]; // 对齐 PullFromBack 语义：取末尾
        __result = chosen;

        // 与原逻辑一致：从玩家和共享 relic grab bag 中移除，避免后续再出
        player.RelicGrabBag.Remove(chosen);
        player.RunState.SharedRelicGrabBag.Remove(chosen);

        McpMod.Logger.Info($"[PullNextRelicFromBack_Prefix] forced relic: {chosen.Id}");
        return false;
    }
}
