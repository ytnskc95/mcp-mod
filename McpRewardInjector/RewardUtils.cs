namespace McpMod.McpRewardInjector;

/// <summary>
/// 奖励工具类，提供奖励池的查询和管理功能
/// </summary>
public static class RewardUtils
{
    public static object GetPendingRewards()
    {
        var combatRewards = RewardPool.GetAllCombatRewards().ToArray();
        var shopRewards = RewardPool.GetAllShopRewards().ToArray();
        var shopRelicQueue = RewardPool.GetShopRelicQueue();
        return new
        {
            status = "ok",
            combat = new { count = combatRewards.Length, rewards = combatRewards },
            shop = new { count = shopRewards.Length, rewards = shopRewards },
            shop_relic = new { count = shopRelicQueue.Count, queue = shopRelicQueue },
            total = combatRewards.Length + shopRewards.Length + shopRelicQueue.Count
        };
    }

    public static object GetPoolStatus()
    {
        var combatRewards = RewardPool.GetAllCombatRewards().ToArray();
        var shopRewards = RewardPool.GetAllShopRewards().ToArray();
        var shopRelicQueue = RewardPool.GetShopRelicQueue();
        return new
        {
            status = "ok",
            combat = new
            {
                count = combatRewards.Length,
                has_rewards = RewardPool.HasAnyCombatRewards(),
                rewards = combatRewards
            },
            shop = new
            {
                count = shopRewards.Length,
                has_rewards = RewardPool.HasAnyShopRewards(),
                rewards = shopRewards
            },
            shop_relic = new
            {
                count = shopRelicQueue.Count,
                has_rewards = RewardPool.HasAnyShopRelicRewards(),
                queue = shopRelicQueue
            },
            total = new
            {
                count = combatRewards.Length + shopRewards.Length + shopRelicQueue.Count,
                has_rewards = RewardPool.HasAny()
            }
        };
    }

    #region Combat Rewards

    public static object SubmitCombatReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
            return new { status = "error", message = "Reward name cannot be empty" };

        RewardPool.AddCombatReward(reward.Name);
        McpMod.Logger.Info($"Combat reward '{reward.Name}' added to pool via API.");
        return new { status = "ok", message = $"Combat reward '{reward.Name}' added", name = reward.Name, type = "combat" };
    }

    public static object SubmitCombatRewards(RewardModel[] rewards)
    {
        if (rewards.Length == 0)
            return new { status = "error", message = "Rewards array cannot be empty" };

        var added = new List<string>();
        var failed = new List<string>();
        foreach (var r in rewards)
        {
            if (string.IsNullOrWhiteSpace(r.Name)) { failed.Add("(empty)"); continue; }
            RewardPool.AddCombatReward(r.Name);
            added.Add(r.Name);
        }
        if (added.Count > 0)
            McpMod.Logger.Info($"Added {added.Count} combat reward(s): {string.Join(", ", added)}");

        return new { status = added.Count > 0 ? "ok" : "error", type = "combat", added, failed, total_added = added.Count };
    }

    public static object RemoveCombatReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
            return new { status = "error", message = "Reward name cannot be empty" };

        RewardPool.RemoveCombatReward(reward.Name);
        return new { status = "ok", message = $"Combat reward '{reward.Name}' removed", type = "combat" };
    }

    public static object ClearCombatRewards()
    {
        var count = RewardPool.GetAllCombatRewards().Count();
        RewardPool.ClearCombatRewards();
        return new { status = "ok", message = "Combat reward pool cleared", type = "combat", cleared_count = count };
    }

    #endregion

    #region Shop Card Rewards

    public static object SubmitShopReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
            return new { status = "error", message = "Reward name cannot be empty" };

        RewardPool.AddShopReward(reward.Name);
        McpMod.Logger.Info($"Shop reward '{reward.Name}' added to pool via API.");
        return new { status = "ok", message = $"Shop reward '{reward.Name}' added", name = reward.Name, type = "shop" };
    }

    public static object SubmitShopRewards(RewardModel[] rewards)
    {
        if (rewards.Length == 0)
            return new { status = "error", message = "Rewards array cannot be empty" };

        var added = new List<string>();
        var failed = new List<string>();
        foreach (var r in rewards)
        {
            if (string.IsNullOrWhiteSpace(r.Name)) { failed.Add("(empty)"); continue; }
            RewardPool.AddShopReward(r.Name);
            added.Add(r.Name);
        }
        if (added.Count > 0)
            McpMod.Logger.Info($"Added {added.Count} shop reward(s): {string.Join(", ", added)}");

        return new { status = added.Count > 0 ? "ok" : "error", type = "shop", added, failed, total_added = added.Count };
    }

    public static object RemoveShopReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
            return new { status = "error", message = "Reward name cannot be empty" };

        RewardPool.RemoveShopReward(reward.Name);
        return new { status = "ok", message = $"Shop reward '{reward.Name}' removed", type = "shop" };
    }

    public static object ClearShopRewards()
    {
        var count = RewardPool.GetAllShopRewards().Count();
        RewardPool.ClearShopRewards();
        return new { status = "ok", message = "Shop reward pool cleared", type = "shop", cleared_count = count };
    }

    #endregion

    #region Shop Relic Queue

    public static object ClearShopRelicRewards()
    {
        var count = RewardPool.GetShopRelicQueue().Count;
        RewardPool.ClearShopRelicRewards();
        McpMod.Logger.Info($"Shop relic queue cleared via API. ({count} item(s) removed)");
        return new { status = "ok", message = "Shop relic queue cleared", type = "shop_relic", cleared_count = count };
    }

    #endregion

    #region Global

    public static object ClearAllRewards()
    {
        var combatCount = RewardPool.GetAllCombatRewards().Count();
        var shopCount = RewardPool.GetAllShopRewards().Count();
        var relicCount = RewardPool.GetShopRelicQueue().Count;
        RewardPool.Clear();
        McpMod.Logger.Info($"All pools cleared via API. ({combatCount} combat + {shopCount} shop + {relicCount} shop_relic)");
        return new
        {
            status = "ok",
            message = "All reward pools cleared",
            combat_cleared = combatCount,
            shop_cleared = shopCount,
            shop_relic_cleared = relicCount,
            total_cleared = combatCount + shopCount + relicCount
        };
    }

    #endregion
}

public class RewardModel
{
    public string Name { get; init; } = "";
    public string? Description { get; init; }
    public string Type { get; init; } = "combat";
}
