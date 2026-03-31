using System.Net;
using System.Text.Json;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 奖励API路由注册类
/// </summary>
public static class RewardRoutes
{
    public static void Initialize()
    {
        RegisterQueryRoutes();
        RegisterCombatRewardRoutes();
        RegisterShopRewardRoutes();
        RegisterShopRelicRoutes();
        RegisterManagementRoutes();

        _ = new RewardModel();
    }

    // ═══════════════════════════════════════════
    // 查询
    // ═══════════════════════════════════════════
    private static void RegisterQueryRoutes()
    {
        ApiRouter.Register("GET", "api/v1/reward/list", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.GetPendingRewards());
            return Task.CompletedTask;
        });

        ApiRouter.Register("GET", "api/v1/reward/status", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.GetPoolStatus());
            return Task.CompletedTask;
        });

        _ = new RemoveByIndexModel();
    }

    // ═══════════════════════════════════════════
    // 战斗卡牌奖励
    // ═══════════════════════════════════════════
    private static void RegisterCombatRewardRoutes()
    {
        ApiRouter.Register("POST", "api/v1/reward/combat/add", context =>
        {
            var reward = ParseBody<RewardModel>(context);
            if (reward == null) { WriteError(context, "Invalid request body"); return Task.CompletedTask; }
            McpMod.WriteJsonResponse(context.Response, RewardUtils.SubmitCombatReward(reward));
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/combat/add_batch", context =>
        {
            var rewards = ParseBody<RewardModel[]>(context);
            if (rewards == null || rewards.Length == 0) { WriteError(context, "Invalid or empty array"); return Task.CompletedTask; }
            McpMod.WriteJsonResponse(context.Response, RewardUtils.SubmitCombatRewards(rewards));
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/combat/remove", context =>
        {
            var reward = ParseBody<RewardModel>(context);
            if (reward == null) { WriteError(context, "Invalid request body"); return Task.CompletedTask; }
            McpMod.WriteJsonResponse(context.Response, RewardUtils.RemoveCombatReward(reward));
            return Task.CompletedTask;
        });

        ApiRouter.Register("DELETE", "api/v1/reward/combat/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearCombatRewards());
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/combat/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearCombatRewards());
            return Task.CompletedTask;
        });
    }

    // ═══════════════════════════════════════════
    // 商店卡牌奖励
    // ═══════════════════════════════════════════
    private static void RegisterShopRewardRoutes()
    {
        ApiRouter.Register("POST", "api/v1/reward/shop/add", context =>
        {
            var reward = ParseBody<RewardModel>(context);
            if (reward == null) { WriteError(context, "Invalid request body"); return Task.CompletedTask; }
            McpMod.WriteJsonResponse(context.Response, RewardUtils.SubmitShopReward(reward));
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/shop/add_batch", context =>
        {
            var rewards = ParseBody<RewardModel[]>(context);
            if (rewards == null || rewards.Length == 0) { WriteError(context, "Invalid or empty array"); return Task.CompletedTask; }
            McpMod.WriteJsonResponse(context.Response, RewardUtils.SubmitShopRewards(rewards));
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/shop/remove", context =>
        {
            var reward = ParseBody<RewardModel>(context);
            if (reward == null) { WriteError(context, "Invalid request body"); return Task.CompletedTask; }
            McpMod.WriteJsonResponse(context.Response, RewardUtils.RemoveShopReward(reward));
            return Task.CompletedTask;
        });

        ApiRouter.Register("DELETE", "api/v1/reward/shop/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearShopRewards());
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/shop/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearShopRewards());
            return Task.CompletedTask;
        });
    }

    // ═══════════════════════════════════════════
    // 商店遗物（第三格 Shop rarity 专用）
    // ═══════════════════════════════════════════
    private static void RegisterShopRelicRoutes()
    {
        // GET /api/v1/reward/shop_relic/available — 列出所有可用的 Shop rarity 遗物
        ApiRouter.Register("GET", "api/v1/reward/shop_relic/available", context =>
        {
            try
            {
                var relics = ModelDb.AllRelics
                    .Where(r => r.Rarity == RelicRarity.Shop)
                    .Select(r => new
                    {
                        entry = r.Id.Entry,
                        name = r.Title.GetRawText(),
                        merchantCost = r.MerchantCost
                    })
                    .OrderBy(r => r.entry)
                    .ToList();

                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "ok",
                    count = relics.Count,
                    relics
                });
            }
            catch (Exception ex)
            {
                WriteError(context, $"Failed to list shop relics: {ex.Message}");
            }
            return Task.CompletedTask;
        });

        // GET /api/v1/reward/shop_relic/queue — 显示当前遗物注入队列
        ApiRouter.Register("GET", "api/v1/reward/shop_relic/queue", context =>
        {
            var queue = RewardPool.GetShopRelicQueue();
            var items = queue.Select((id, i) =>
            {
                var relic = ModelDb.AllRelics.FirstOrDefault(r =>
                    string.Equals(r.Id.Entry, id, StringComparison.OrdinalIgnoreCase));
                return new
                {
                    index = i,
                    entry = id,
                    name = relic?.Title.GetRawText() ?? "(unknown)",
                    merchantCost = relic?.MerchantCost ?? 0
                };
            }).ToList();

            McpMod.WriteJsonResponse(context.Response, new
            {
                status = "ok",
                count = items.Count,
                queue = items
            });
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop_relic/add — 添加遗物到队列（支持 title 模糊匹配和 entry ID）
        // Body: { "Name": "ChemicalX" } 或 { "Name": "化学物质X" }
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/add", context =>
        {
            var body = ParseBody<RewardModel>(context);
            if (body == null || string.IsNullOrWhiteSpace(body.Name))
            {
                WriteError(context, "Invalid request body. Expected: {\"Name\": \"<relic_id_or_title>\"}");
                return Task.CompletedTask;
            }

            var (ok, error, resolvedEntry) = RewardPool.TryAddShopRelic(body.Name);
            if (!ok)
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = error });
                return Task.CompletedTask;
            }

            var relic = ModelDb.AllRelics.FirstOrDefault(r =>
                string.Equals(r.Id.Entry, resolvedEntry, StringComparison.OrdinalIgnoreCase));

            McpMod.Logger.Info($"[ShopRelicQueue] Added '{resolvedEntry}' (input: '{body.Name}')");
            McpMod.WriteJsonResponse(context.Response, new
            {
                status = "ok",
                message = $"Shop relic '{resolvedEntry}' added to queue",
                entry = resolvedEntry,
                name = relic?.Title.GetRawText() ?? resolvedEntry,
                queue_size = RewardPool.GetShopRelicQueue().Count
            });
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop_relic/add_batch — 批量添加
        // Body: [{ "Name": "ChemicalX" }, { "Name": "DollysMirror" }]
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/add_batch", context =>
        {
            var items = ParseBody<RewardModel[]>(context);
            if (items == null || items.Length == 0)
            {
                WriteError(context, "Invalid or empty array");
                return Task.CompletedTask;
            }

            var added = new List<object>();
            var failed = new List<object>();

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Name))
                {
                    failed.Add(new { input = "(empty)", error = "Name cannot be empty" });
                    continue;
                }

                var (ok, error, resolvedEntry) = RewardPool.TryAddShopRelic(item.Name);
                if (ok)
                    added.Add(new { input = item.Name, entry = resolvedEntry });
                else
                    failed.Add(new { input = item.Name, error });
            }

            if (added.Count > 0)
                McpMod.Logger.Info($"[ShopRelicQueue] Batch added {added.Count} relic(s)");

            McpMod.WriteJsonResponse(context.Response, new
            {
                status = added.Count > 0 ? "ok" : "error",
                added,
                failed,
                queue_size = RewardPool.GetShopRelicQueue().Count
            });
            return Task.CompletedTask;
        });

        // POST /api/v1/reward/shop_relic/remove — 按 index 从队列中移除
        // Body: { "Index": 0 }
        ApiRouter.Register("POST", "api/v1/reward/shop_relic/remove", context =>
        {
            var body = ParseBody<RemoveByIndexModel>(context);
            if (body == null)
            {
                WriteError(context, "Invalid request body. Expected: {\"Index\": 0}");
                return Task.CompletedTask;
            }

            var (ok, error, removed) = RewardPool.RemoveShopRelicAt(body.Index);
            if (!ok)
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = error });
                return Task.CompletedTask;
            }

            McpMod.Logger.Info($"[ShopRelicQueue] Removed '{removed}' at index {body.Index}");
            McpMod.WriteJsonResponse(context.Response, new
            {
                status = "ok",
                message = $"Removed '{removed}' from queue at index {body.Index}",
                removed,
                queue_size = RewardPool.GetShopRelicQueue().Count
            });
            return Task.CompletedTask;
        });

        // DELETE/POST /api/v1/reward/shop_relic/clear — 清空队列
        ApiRouter.Register("DELETE", "api/v1/reward/shop_relic/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearShopRelicRewards());
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/shop_relic/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearShopRelicRewards());
            return Task.CompletedTask;
        });
    }

    // ═══════════════════════════════════════════
    // 全局管理
    // ═══════════════════════════════════════════
    private static void RegisterManagementRoutes()
    {
        ApiRouter.Register("DELETE", "api/v1/reward/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearAllRewards());
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/reward/clear", context =>
        {
            McpMod.WriteJsonResponse(context.Response, RewardUtils.ClearAllRewards());
            return Task.CompletedTask;
        });
    }

    // ═══════════════════════════════════════════
    // Helpers
    // ═══════════════════════════════════════════
    private static T? ParseBody<T>(HttpListenerContext context) where T : class
    {
        using var reader = new StreamReader(context.Request.InputStream, leaveOpen: false);
        var json = reader.ReadToEnd();
        if (string.IsNullOrWhiteSpace(json)) return null;
        return JsonSerializer.Deserialize<T>(json);
    }

    private static void WriteError(HttpListenerContext context, string message)
    {
        McpMod.WriteJsonResponse(context.Response, new { status = "error", message });
    }
}

/// <summary>
/// 按索引移除的请求模型
/// </summary>
public class RemoveByIndexModel
{
    public int Index { get; init; }
}
