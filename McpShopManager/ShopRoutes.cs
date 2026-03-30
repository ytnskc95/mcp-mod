namespace McpMod.McpShopManager;

/// <summary>
/// 商店查询路由 — 仅查询当前商店中的遗物状态
/// 遗物注入通过 /api/v1/reward/shop_relic/* 系列路由完成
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
    }
}
