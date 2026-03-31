namespace McpMod.McpShopManager;

/// <summary>
/// 商店查询路由 — 查询商店遗物 + 替换商店遗物
/// </summary>
public static class ShopRoutes
{
    public static void Initialize()
    {
        // GET /api/v1/shop/relics - 查询当前商店中的遗物（需要在商店中）
        ApiRouter.Register("GET", "api/v1/shop/relics", context =>
        {
            McpMod.WriteJsonResponse(context.Response, ShopRelicUtils.GetShopRelics());
            return Task.CompletedTask;
        });

        // GET /api/v1/shop/relic/available?slot=0 — 查看某个槽位可替换的遗物列表
        ApiRouter.Register("GET", "api/v1/shop/relic/available", context =>
        {
            var slotStr = context.Request.QueryString["slot"] ?? "0";
            if (!int.TryParse(slotStr, out var slot))
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Invalid 'slot' parameter" });
                return Task.CompletedTask;
            }
            McpMod.WriteJsonResponse(context.Response, ShopRelicReplacer.ListAvailableForSlot(slot));
            return Task.CompletedTask;
        });

        // POST /api/v1/shop/relic/replace — 替换商店遗物
        // Body: { "slot": 0, "relic": "UnceasingTop" }
        ApiRouter.Register("POST", "api/v1/shop/relic/replace", context =>
        {
            using var reader = new System.IO.StreamReader(context.Request.InputStream);
            var json = reader.ReadToEnd();
            var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("slot", out var slotEl) || !slotEl.TryGetInt32(out var slot))
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Missing 'slot' (int)" });
                return Task.CompletedTask;
            }
            if (!root.TryGetProperty("relic", out var relicEl))
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Missing 'relic' (string)" });
                return Task.CompletedTask;
            }
            var relicName = relicEl.GetString() ?? "";

            McpMod.WriteJsonResponse(context.Response, ShopRelicReplacer.ReplaceSlot(slot, relicName));
            return Task.CompletedTask;
        });
    }
}
