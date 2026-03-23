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
        var rewards = RewardPool.GetAll().ToArray();
        return new
        {
            status = "ok",
            count = rewards.Length,
            rewards
        };
    }

    /// <summary>
    /// 添加单个奖励到奖励池
    /// </summary>
    public static object SubmitReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
        {
            return new
            {
                status = "error",
                message = "Reward name cannot be empty"
            };
        }

        RewardPool.Add(reward.Name);
        McpMod.Logger.Info($"Reward '{reward.Name}' added to pool via API.");

        return new
        {
            status = "ok",
            message = $"Reward '{reward.Name}' successfully added",
            name = reward.Name
        };
    }

    /// <summary>
    /// 批量添加奖励到奖励池
    /// </summary>
    public static object SubmitRewards(RewardModel[] rewards)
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

            RewardPool.Add(reward.Name);
            addedRewards.Add(reward.Name);
        }

        if (addedRewards.Count > 0)
        {
            McpMod.Logger.Info($"Added {addedRewards.Count} reward(s) to pool: {string.Join(", ", addedRewards)}");
        }

        return new
        {
            status = addedRewards.Count > 0 ? "ok" : "error",
            added = addedRewards,
            failed = failedRewards,
            total_added = addedRewards.Count
        };
    }

    /// <summary>
    /// 从奖励池中移除指定的奖励
    /// </summary>
    public static object RemoveReward(RewardModel reward)
    {
        if (string.IsNullOrWhiteSpace(reward.Name))
        {
            return new
            {
                status = "error",
                message = "Reward name cannot be empty"
            };
        }

        RewardPool.Remove(reward.Name);
        McpMod.Logger.Info($"Reward '{reward.Name}' removed from pool via API.");

        return new
        {
            status = "ok",
            message = $"Reward '{reward.Name}' removed"
        };
    }

    /// <summary>
    /// 清空奖励池中的所有奖励
    /// </summary>
    public static object ClearAllRewards()
    {
        var beforeCount = RewardPool.GetAll().Count();
        RewardPool.Clear();
        McpMod.Logger.Info($"Reward pool cleared via API. ({beforeCount} reward(s) removed)");

        return new
        {
            status = "ok",
            message = "Reward pool cleared",
            cleared_count = beforeCount
        };
    }

    /// <summary>
    /// 检查奖励池是否有待处理的奖励
    /// </summary>
    public static object GetPoolStatus()
    {
        var rewards = RewardPool.GetAll().ToArray();
        return new
        {
            status = "ok",
            has_rewards = RewardPool.HasAny(),
            count = rewards.Length,
            rewards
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
}


