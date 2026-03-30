using System.Net;
using System.Text.Json;

namespace McpMod.McpShopManager;

/// <summary>
/// 商店管理API路由注册
/// 提供查询商店遗物的HTTP API端点
/// 
/// 注意：商店遗物注入现在通过 RewardPool 的 shop_relic 队列实现（与卡牌奖励一致）：
///   1. 进入商店前通过 POST /api/v1/reward/shop_relic/add 添加遗物 ID
///   2. 进入商店时自动注入到遗物槽位
/// 本模块只负责查询功能。
/// </summary>
public static class ShopRoutes
{
    public static void Initialize()
    {
        RegisterShopRelicRoutes();
    }

    private static void RegisterShopRelicRoutes()
    {
        // GET /api/v1/shop/relics - 查询当前商店中的遗物
        ApiRouter.Register("GET", "api/v1/shop/relics", context =>
        {
            var result = ShopRelicUtils.GetShopRelics();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // GET /api/v1/shop/relics/available - 列出所有可用的商店遗物（Shop rarity）
        ApiRouter.Register("GET", "api/v1/shop/relics/available", context =>
        {
            var result = ShopRelicUtils.ListAllShopRelics();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // GET /api/v1/shop/relics/all_relics - 列出所有遗物（所有稀有度）
        ApiRouter.Register("GET", "api/v1/shop/relics/all_relics", context =>
        {
            var result = ShopRelicUtils.ListAllRelics();
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }
}
