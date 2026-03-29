using System.Net;
using System.Text.Json;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 奖励API路由注册类
/// 负责管理所有与奖励相关的HTTP API端点
/// </summary>
public static class RewardRoutes
{
    /// <summary>
    /// 初始化所有奖励相关的API路由
    /// </summary>
    public static void Initialize()
    {
        RegisterQueryRoutes();
        RegisterCombatRewardRoutes();
        RegisterShopRewardRoutes();
        RegisterShopRelicRewardRoutes();
        RegisterManagementRoutes();

        _ = new RewardModel(); // 预先加载RewardModel类型，避免首次使用时的反射性能问题
    }

    /// <summary>
    /// 注册查询相关的API端点
    /// </summary>
    private static void RegisterQueryRoutes()
    {
        // GET /api/v1/reward/list - 获取所有待处理的奖励
        ApiRouter.Register("GET", "api/v1/reward/list", context =>
        {
            var result = RewardUtils.GetPendingRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // GET /api/v1/reward/status - 获取奖励池的状态
        ApiRouter.Register("GET", "api/v1/reward/status", context =>
        {
            var result = RewardUtils.GetPoolStatus();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册战斗奖励相关的API端点
    /// </summary>
    private static void RegisterCombatRewardRoutes()
    {
        // POST /api/v1/reward/combat/add - 添加单个战斗奖励
        ApiRouter.Register("POST", "api/v1/reward/combat/add", context =>
        {
            var reward = ParseRequestBody<RewardModel>(context);
            if (reward == null)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.SubmitCombatReward(reward);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/combat/add_batch - 批量添加战斗奖励
        ApiRouter.Register("POST", "api/v1/reward/combat/add_batch", context =>
        {
            var rewards = ParseRequestBody<RewardModel[]>(context);
            if (rewards == null || rewards.Length == 0)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body or empty rewards array"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.SubmitCombatRewards(rewards);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/combat/remove - 移除单个战斗奖励
        ApiRouter.Register("POST", "api/v1/reward/combat/remove", context =>
        {
            var reward = ParseRequestBody<RewardModel>(context);
            if (reward == null)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.RemoveCombatReward(reward);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // DELETE /api/v1/reward/combat/clear - 清空战斗奖励池
        ApiRouter.Register("DELETE", "api/v1/reward/combat/clear", context =>
        {
            var result = RewardUtils.ClearCombatRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/combat/clear - 清空战斗奖励池（POST也支持）
        ApiRouter.Register("POST", "api/v1/reward/combat/clear", context =>
        {
            var result = RewardUtils.ClearCombatRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册商店卡牌奖励相关的API端点
    /// </summary>
    private static void RegisterShopRewardRoutes()
    {
        // POST /api/v1/reward/shop/add - 添加单个商店奖励
        ApiRouter.Register("POST", "api/v1/reward/shop/add", context =>
        {
            var reward = ParseRequestBody<RewardModel>(context);
            if (reward == null)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.SubmitShopReward(reward);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop/add_batch - 批量添加商店奖励
        ApiRouter.Register("POST", "api/v1/reward/shop/add_batch", context =>
        {
            var rewards = ParseRequestBody<RewardModel[]>(context);
            if (rewards == null || rewards.Length == 0)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body or empty rewards array"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.SubmitShopRewards(rewards);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop/remove - 移除单个商店奖励
        ApiRouter.Register("POST", "api/v1/reward/shop/remove", context =>
        {
            var reward = ParseRequestBody<RewardModel>(context);
            if (reward == null)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.RemoveShopReward(reward);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // DELETE /api/v1/reward/shop/clear - 清空商店奖励池
        ApiRouter.Register("DELETE", "api/v1/reward/shop/clear", context =>
        {
            var result = RewardUtils.ClearShopRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop/clear - 清空商店奖励池（POST也支持）
        ApiRouter.Register("POST", "api/v1/reward/shop/clear", context =>
        {
            var result = RewardUtils.ClearShopRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册商店遗物奖励相关的API端点
    /// </summary>
    private static void RegisterShopRelicRewardRoutes()
    {
        // POST /api/v1/reward/shop_relic/add - 添加单个商店遗物奖励
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/add", context =>
        {
            var reward = ParseRequestBody<RewardModel>(context);
            if (reward == null)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.SubmitShopRelicReward(reward);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop_relic/add_batch - 批量添加商店遗物奖励
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/add_batch", context =>
        {
            var rewards = ParseRequestBody<RewardModel[]>(context);
            if (rewards == null || rewards.Length == 0)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body or empty rewards array"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.SubmitShopRelicRewards(rewards);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop_relic/remove - 移除单个商店遗物奖励
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/remove", context =>
        {
            var reward = ParseRequestBody<RewardModel>(context);
            if (reward == null)
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid request body"
                });
                return Task.CompletedTask;
            }

            var result = RewardUtils.RemoveShopRelicReward(reward);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // DELETE /api/v1/reward/shop_relic/clear - 清空商店遗物奖励池
        ApiRouter.Register("DELETE", "api/v1/reward/shop_relic/clear", context =>
        {
            var result = RewardUtils.ClearShopRelicRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop_relic/clear - 清空商店遗物奖励池（POST也支持）
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/clear", context =>
        {
            var result = RewardUtils.ClearShopRelicRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册奖励池管理的API端点
    /// </summary>
    private static void RegisterManagementRoutes()
    {
        // DELETE /api/v1/reward/clear - 清空所有奖励池
        ApiRouter.Register("DELETE", "api/v1/reward/clear", context =>
        {
            var result = RewardUtils.ClearAllRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/clear - 清空所有奖励池（POST也支持，便于某些客户端）
        ApiRouter.Register("POST", "api/v1/reward/clear", context =>
        {
            var result = RewardUtils.ClearAllRewards();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 从请求体中解析JSON数据
    /// </summary>
    private static T? ParseRequestBody<T>(HttpListenerContext context) where T : class
    {
        using var reader = new StreamReader(context.Request.InputStream, leaveOpen: false);
        var json = reader.ReadToEnd();

        if (string.IsNullOrWhiteSpace(json))
            return null;

        return JsonSerializer.Deserialize<T>(json);
    }
}
