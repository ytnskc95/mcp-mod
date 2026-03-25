using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.McpPlayerManager;

public static class PlayerUtils
{
    public static void Initialize()
    {
        RegisterPlayerRoutes();
        RegisterCardRoutes();
    }

    private static void RegisterPlayerRoutes()
    {
        ApiRouter.Register("GET", "api/v1/player/get_all_pile", context =>
        {
            McpMod.WriteJsonResponse(context.Response, GetPlayerAllCardPile());
            return Task.CompletedTask;
        });
    }

    private static void RegisterCardRoutes()
    {
        ApiRouter.Register("POST", "api/v1/card/move_to_top", context =>
        {
            string cardName = context.Request.QueryString["card_name"] ?? "";
            var result = CardUtils.MoveToTop(cardName);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/card/move_to_bottom", context =>
        {
            string cardName = context.Request.QueryString["card_name"] ?? "";
            var result = CardUtils.MoveToBottom(cardName);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/card/move_to_top_by_index", context =>
        {
            string indexStr = context.Request.QueryString["index"] ?? "";
            if (!int.TryParse(indexStr, out int index))
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid index parameter"
                });
                return Task.CompletedTask;
            }

            var result = CardUtils.MoveToTopByIndex(index);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });

        ApiRouter.Register("POST", "api/v1/card/move_to_bottom_by_index", context =>
        {
            string indexStr = context.Request.QueryString["index"] ?? "";
            if (!int.TryParse(indexStr, out int index))
            {
                McpMod.WriteJsonResponse(context.Response, new
                {
                    status = "error",
                    message = "Invalid index parameter"
                });
                return Task.CompletedTask;
            }

            var result = CardUtils.MoveToBottomByIndex(index);
            McpMod.WriteJsonResponse(context.Response, result);
            return Task.CompletedTask;
        });
    }

    public static Player? GetCombatPlayer()
    {
        var instance = CombatManager.Instance;
        var state = instance.DebugOnlyGetState();
        return LocalContext.GetMe(state);
    }
    
    public static Player? GetCurrentPlayer()
    {
        var instance  = RunManager.Instance;
        var state = instance.DebugOnlyGetState();
        return LocalContext.GetMe(state);
    }


    private static object GetPlayerAllCardPile()
    {
        object EmptyDeck()
        {
            return new
            {
                status = "error",
                message = "player not found or not in combat",
                hand = Array.Empty<string>(),
                drawPile = Array.Empty<string>(),
                discardPile = Array.Empty<string>(),
                exhaustPile = Array.Empty<string>()
            };
        }

        var player = GetCombatPlayer();
        if (player == null) return EmptyDeck();
        var combatState = player.PlayerCombatState!;
        
        string[] GetCardTitles(CardPile pile)
        {
            return pile.Cards.Select(c => c.Title).ToArray();
        }

        return new
        {
            status = "ok",
            hand = GetCardTitles(combatState.Hand),
            drawPile = GetCardTitles(combatState.DrawPile),
            discardPile = GetCardTitles(combatState.DiscardPile),
            exhaustPile = GetCardTitles(combatState.ExhaustPile)
        };
    }
}