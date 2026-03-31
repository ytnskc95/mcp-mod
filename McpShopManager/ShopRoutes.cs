using McpMod.McpRewardInjector;

namespace McpMod.McpShopManager;

/// <summary>
/// 商店查询 + 遗物注入队列路由
/// </summary>
public static class ShopRoutes
{
    public static void Initialize()
    {
        // ─── 查询 ───

        // GET /api/v1/shop/relics — 查询当前商店中的遗物
        ApiRouter.Register("GET", "api/v1/shop/relics", context =>
        {
            McpMod.WriteJsonResponse(context.Response, ShopRelicUtils.GetShopRelics());
            return Task.CompletedTask;
        });

        // ─── 前两格遗物注入队列 ───

        // GET /api/v1/shop/relic_slot/queue — 查看注入队列
        ApiRouter.Register("GET", "api/v1/shop/relic_slot/queue", context =>
        {
            var queue = RewardPool.GetShopSlotRelicQueue();
            var items = queue.Select((id, i) =>
            {
                var relic = MegaCrit.Sts2.Core.Models.ModelDb.AllRelics
                    .FirstOrDefault(r => string.Equals(r.Id.Entry, id, StringComparison.OrdinalIgnoreCase));
                return new
                {
                    index = i,
                    entry = id,
                    name = relic?.Title?.GetRawText() ?? "(unknown)",
                    rarity = relic?.Rarity.ToString() ?? "?"
                };
            }).ToArray();

            McpMod.WriteJsonResponse(context.Response, new
            {
                status = "ok",
                count = items.Length,
                queue = items
            });
            return Task.CompletedTask;
        });

        // POST /api/v1/shop/relic_slot/add — 添加遗物到前两格队列
        // Body: { "Name": "UnceasingTop" } 或 { "Name": "不休陀螺" }
        ApiRouter.Register("POST", "api/v1/shop/relic_slot/add", context =>
        {
            var body = ParseBody(context);
            if (body == null || string.IsNullOrWhiteSpace(body))
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Missing body with 'Name'" });
                return Task.CompletedTask;
            }

            // Parse Name from JSON
            string name;
            try
            {
                var doc = System.Text.Json.JsonDocument.Parse(body);
                name = doc.RootElement.GetProperty("Name").GetString() ?? "";
            }
            catch
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Invalid JSON. Expected: {\"Name\": \"...\"}" });
                return Task.CompletedTask;
            }

            var (ok, error, resolved) = RewardPool.TryAddShopSlotRelic(name);
            if (!ok)
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = error });
                return Task.CompletedTask;
            }

            var relic = MegaCrit.Sts2.Core.Models.ModelDb.AllRelics
                .FirstOrDefault(r => string.Equals(r.Id.Entry, resolved, StringComparison.OrdinalIgnoreCase));

            McpMod.Logger.Info($"[ShopSlotQueue] Added '{resolved}' (input: '{name}')");
            McpMod.WriteJsonResponse(context.Response, new
            {
                status = "ok",
                message = $"Relic '{resolved}' added to slot queue",
                entry = resolved,
                name = relic?.Title?.GetRawText() ?? resolved,
                rarity = relic?.Rarity.ToString(),
                queue_size = RewardPool.GetShopSlotRelicQueue().Count
            });
            return Task.CompletedTask;
        });

        // POST /api/v1/shop/relic_slot/remove — 按index移除
        ApiRouter.Register("POST", "api/v1/shop/relic_slot/remove", context =>
        {
            var body = ParseBody(context);
            int index = 0;
            try
            {
                var doc = System.Text.Json.JsonDocument.Parse(body!);
                index = doc.RootElement.GetProperty("Index").GetInt32();
            }
            catch
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Expected: {\"Index\": 0}" });
                return Task.CompletedTask;
            }

            var (ok, error, removed) = RewardPool.RemoveShopSlotRelicAt(index);
            McpMod.WriteJsonResponse(context.Response, ok
                ? new { status = "ok", message = $"Removed '{removed}'", removed, queue_size = RewardPool.GetShopSlotRelicQueue().Count }
                : (object)new { status = "error", message = error });
            return Task.CompletedTask;
        });

        // POST /api/v1/shop/relic_slot/clear — 清空队列
        ApiRouter.Register("POST", "api/v1/shop/relic_slot/clear", context =>
        {
            RewardPool.ClearShopSlotRelics();
            McpMod.WriteJsonResponse(context.Response, new { status = "ok", message = "Queue cleared" });
            return Task.CompletedTask;
        });
    }

    private static string? ParseBody(System.Net.HttpListenerContext context)
    {
        using var reader = new System.IO.StreamReader(context.Request.InputStream);
        var text = reader.ReadToEnd();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
