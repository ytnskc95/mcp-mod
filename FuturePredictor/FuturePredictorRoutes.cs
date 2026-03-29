using McpMod.McpPlayerManager;

namespace McpMod.FuturePredictor;

/// <summary>
/// FuturePredictor API路由注册
/// 提供预测功能的HTTP API端点
/// </summary>
public static class FuturePredictorRoutes
{
    public static void Initialize()
    {
        RegisterPotionPredictorRoutes();
        RegisterCardPredictorRoutes();
        RegisterEventPredictorRoutes();
        RegisterAncientPredictorRoutes();
    }

    /// <summary>
    /// 注册药水预测API路由
    /// </summary>
    private static void RegisterPotionPredictorRoutes()
    {
        // 预测Colorless药水
        ApiRouter.Register("GET", "api/v1/predict/potion/colorless", context =>
        {
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null 
                ? PotionPredictor.PredictColorlessPotion(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // 预测Power药水
        ApiRouter.Register("GET", "api/v1/predict/potion/power", context =>
        {
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null 
                ? PotionPredictor.PredictPowerPotion(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // 预测Skill药水
        ApiRouter.Register("GET", "api/v1/predict/potion/skill", context =>
        {
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null 
                ? PotionPredictor.PredictSkillPotion(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // 预测Attack药水
        ApiRouter.Register("GET", "api/v1/predict/potion/attack", context =>
        {
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null 
                ? PotionPredictor.PredictAttackPotion(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册卡牌预测API路由
    /// </summary>
    private static void RegisterCardPredictorRoutes()
    {
        // 预测HiddenGem会选择的卡牌
        ApiRouter.Register("GET", "api/v1/predict/card/hiddengem", context =>
        {
            var player = PlayerUtils.GetCombatPlayer();
            var result = player != null 
                ? HiddenGemPredictor.PredictHiddenGem(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册事件卡牌预测API路由
    /// </summary>
    private static void RegisterEventPredictorRoutes()
    {
        // 预测当前事件每个选项中可能给出的卡牌
        ApiRouter.Register("GET", "api/v1/predict/event/cards", context =>
        {
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null
                ? EventCardPredictor.PredictCurrentEventOptions(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// 注册先古之民预测API路由
    /// </summary>
    private static void RegisterAncientPredictorRoutes()
    {
        // GET /api/v1/predict/ancient/all - 预测所有幕（Act1起）的先古及其3个选项
        ApiRouter.Register("GET", "api/v1/predict/ancient/all", context =>
        {
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null
                ? AncientPredictor.PredictAllAncients(player)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        // GET /api/v1/predict/ancient/act?index=1 - 预测指定幕的先古及其3个选项
        ApiRouter.Register("GET", "api/v1/predict/ancient/act", context =>
        {
            var indexStr = context.Request.QueryString["index"] ?? "";
            if (!int.TryParse(indexStr, out var actIndex))
            {
                McpMod.WriteJsonResponse(context.Response, new { status = "error", message = "Missing or invalid 'index' query param" });
                return Task.CompletedTask;
            }
            var player = PlayerUtils.GetCurrentPlayer();
            var result = player != null
                ? AncientPredictor.PredictAncientForAct(player, actIndex)
                : new { status = "error", message = "Player not found" };
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }
}


