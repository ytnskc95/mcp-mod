namespace McpMod.McpRewardInjector;

/// <summary>
/// 奖励工具类，提供奖励池的查询和管理功能
/// </summary>
public static class RewardUtils
{
    /// <summary>
    /// 获取当前奖励池中的所有奖励
    /// </summary>
    public static object GetPendingRewards()
    {
        var combatRewards = RewardPool.GetAllCombatRewards().ToArray();
        var shopRewards = RewardPool.GetAllShopRewards().ToArray();
        return new
        {
            status = "ok",
            combat = new
            {
                count = combatRewards.Length,
                rewards = combatRewards
            },
            shop = new
            {
                count = shopRewards.Length,
                rewards = shopRewards
            },
            total = combatRewards.Length + shopRewards.Length
        };
    }

    /// <summary>
    /// 添加单个战斗奖励到奖励池
    /// </summary>
    public static object SubmitCombatReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
        {
            return new
            {
                status = "error",
                message = "Reward name cannot be empty"
            };
        }

        RewardPool.AddCombatReward(reward.Name);
        McpMod.Logger.Info($"Combat reward '{reward.Name}' added to pool via API.");

        return new
        {
            status = "ok",
            message = $"Combat reward '{reward.Name}' successfully added",
            name = reward.Name,
            type = "combat"
        };
    }

    /// <summary>
    /// 批量添加战斗奖励到奖励池
    /// </summary>
    public static object SubmitCombatRewards(RewardModel[] rewards)
    {
        if (rewards.Length == 0)
        {
            return new
            {
                status = "error",
                message = "Rewards array cannot be empty"
            };
        }

        var addedRewards = new List<string>();
        var failedRewards = new List<string>();

        foreach (var reward in rewards!)
        {
            if (string.IsNullOrWhiteSpace(reward.Name))
            {
                failedRewards.Add("(empty)");
                continue;
            }

            RewardPool.AddCombatReward(reward.Name);
            addedRewards.Add(reward.Name);
        }

        if (addedRewards.Count > 0)
        {
            McpMod.Logger.Info($"Added {addedRewards.Count} combat reward(s) to pool: {string.Join(", ", addedRewards)}");
        }

        return new
        {
            status = addedRewards.Count > 0 ? "ok" : "error",
            type = "combat",
            added = addedRewards,
            failed = failedRewards,
            total_added = addedRewards.Count
        };
    }

    /// <summary>
    /// 添加单个商店奖励到奖励池
    /// </summary>
    public static object SubmitShopReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
        {
            return new
            {
                status = "error",
                message = "Reward name cannot be empty"
            };
        }

        RewardPool.AddShopReward(reward.Name);
        McpMod.Logger.Info($"Shop reward '{reward.Name}' added to pool via API.");

        return new
        {
            status = "ok",
            message = $"Shop reward '{reward.Name}' successfully added",
            name = reward.Name,
            type = "shop"
        };
    }

    /// <summary>
    /// 批量添加商店奖励到奖励池
    /// </summary>
    public static object SubmitShopRewards(RewardModel[] rewards)
    {
        if (rewards.Length == 0)
        {
            return new
            {
                status = "error",
                message = "Rewards array cannot be empty"
            };
        }

        var addedRewards = new List<string>();
        var failedRewards = new List<string>();

        foreach (var reward in rewards!)
        {
            if (string.IsNullOrWhiteSpace(reward.Name))
            {
                failedRewards.Add("(empty)");
                continue;
            }

            RewardPool.AddShopReward(reward.Name);
            addedRewards.Add(reward.Name);
        }

        if (addedRewards.Count > 0)
        {
            McpMod.Logger.Info($"Added {addedRewards.Count} shop reward(s) to pool: {string.Join(", ", addedRewards)}");
        }

        return new
        {
            status = addedRewards.Count > 0 ? "ok" : "error",
            type = "shop",
            added = addedRewards,
            failed = failedRewards,
            total_added = addedRewards.Count
        };
    }

    /// <summary>
    /// 从战斗奖励池中移除指定的奖励
    /// </summary>
    public static object RemoveCombatReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
        {
            return new
            {
                status = "error",
                message = "Reward name cannot be empty"
            };
        }

        RewardPool.RemoveCombatReward(reward.Name);
        McpMod.Logger.Info($"Combat reward '{reward.Name}' removed from pool via API.");

        return new
        {
            status = "ok",
            message = $"Combat reward '{reward.Name}' removed",
            type = "combat"
        };
    }

    /// <summary>
    /// 从商店奖励池中移除指定的奖励
    /// </summary>
    public static object RemoveShopReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
        {
            return new
            {
                status = "error",
                message = "Reward name cannot be empty"
            };
        }

        RewardPool.RemoveShopReward(reward.Name);
        McpMod.Logger.Info($"Shop reward '{reward.Name}' removed from pool via API.");

        return new
        {
            status = "ok",
            message = $"Shop reward '{reward.Name}' removed",
            type = "shop"
        };
    }

    /// <summary>
    /// 清空所有奖励池中的奖励
    /// </summary>
    public static object ClearAllRewards()
    {
        var combatCount = RewardPool.GetAllCombatRewards().Count();
        var shopCount = RewardPool.GetAllShopRewards().Count();
        RewardPool.Clear();
        McpMod.Logger.Info($"Reward pool cleared via API. ({combatCount} combat + {shopCount} shop = {combatCount + shopCount} total reward(s) removed)");

        return new
        {
            status = "ok",
            message = "All reward pools cleared",
            combat_cleared = combatCount,
            shop_cleared = shopCount,
            total_cleared = combatCount + shopCount
        };
    }

    /// <summary>
    /// 清空战斗奖励池
    /// </summary>
    public static object ClearCombatRewards()
    {
        var count = RewardPool.GetAllCombatRewards().Count();
        RewardPool.ClearCombatRewards();
        McpMod.Logger.Info($"Combat reward pool cleared via API. ({count} reward(s) removed)");

        return new
        {
            status = "ok",
            message = "Combat reward pool cleared",
            type = "combat",
            cleared_count = count
        };
    }

    /// <summary>
    /// 清空商店奖励池
    /// </summary>
    public static object ClearShopRewards()
    {
        var count = RewardPool.GetAllShopRewards().Count();
        RewardPool.ClearShopRewards();
        McpMod.Logger.Info($"Shop reward pool cleared via API. ({count} reward(s) removed)");

        return new
        {
            status = "ok",
            message = "Shop reward pool cleared",
            type = "shop",
            cleared_count = count
        };
    }

    /// <summary>
    /// 获取奖励池状态
    /// </summary>
    public static object GetPoolStatus()
    {
        var combatRewards = RewardPool.GetAllCombatRewards().ToArray();
        var shopRewards = RewardPool.GetAllShopRewards().ToArray();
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
            total = new
            {
                count = combatRewards.Length + shopRewards.Length,
                has_rewards = RewardPool.HasAny()
            }
        };
    }
}

/// <summary>
/// 奖励数据模型
/// </summary>
public class RewardModel
{
    /// <summary>
    /// 奖励卡牌的名称
    /// </summary>
    public string Name { get; init; } = "";

    /// <summary>
    /// 奖励的描述
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// 奖励类型（combat 或 shop）
    /// </summary>
    public string Type { get; init; } = "combat";
}


