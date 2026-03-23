using MegaCrit.Sts2.Core.Entities.Players;

namespace McpMod.McpPlayerManager;

public static class CardUtils
{
    public static object MoveToTop(string cardName)
    {
        var player = PlayerUtils.GetCurrentPlayer();
        if (player == null)
        {
            return new
            {
                status = "error",
                message = "player not found or not in combat"
            };
        }

        var pile = player.PlayerCombatState!.DrawPile;
        var cardList = pile.Cards.Where(c => c.Title.Contains(cardName, StringComparison.InvariantCultureIgnoreCase))
            .ToList();
        if (cardList.Count == 0)
        {
            return new
            {
                status = "error",
                message = "card not found"
            };
        }

        foreach (var card in cardList)
        {
            pile.MoveToTopInternal(card);
        }

        return new
        {
            status = "ok",
            message = $"moved {cardList.Count} card(s) to top of draw pile"
        };
    }

    public static object MoveToBottom(string cardName)
    {
        var player = PlayerUtils.GetCurrentPlayer();
        if (player == null)
        {
            return new
            {
                status = "error",
                message = "player not found or not in combat"
            };
        }

        var pile = player.PlayerCombatState!.DrawPile;
        var cardList = pile.Cards.Where(c => c.Title.Contains(cardName, StringComparison.InvariantCultureIgnoreCase))
            .ToList();
        if (cardList.Count == 0)
        {
            return new
            {
                status = "error",
                message = "card not found"
            };
        }

        foreach (var card in cardList)
        {
            pile.MoveToBottomInternal(card);
        }

        return new
        {
            status = "ok",
            message = $"moved {cardList.Count} card(s) to bottom of draw pile"
        };
    }

    /// <summary>
    /// 根据索引将指定位置的卡牌移动到抽牌堆顶部
    /// </summary>
    /// <param name="index">卡牌在抽牌堆中的索引（从0开始）</param>
    /// <returns>操作结果</returns>
    public static object MoveToTopByIndex(int index)
    {
        var player = PlayerUtils.GetCurrentPlayer();
        if (player == null)
        {
            return new
            {
                status = "error",
                message = "player not found or not in combat"
            };
        }

        var pile = player.PlayerCombatState!.DrawPile;
        var cards = pile.Cards.ToList();

        if (index < 0 || index >= cards.Count)
        {
            return new
            {
                status = "error",
                message = $"invalid index {index}, must be between 0 and {cards.Count - 1}"
            };
        }

        var card = cards[index];
        pile.MoveToTopInternal(card);

        return new
        {
            status = "ok",
            message = $"moved card '{card.Title}' at index {index} to top of draw pile"
        };
    }

    /// <summary>
    /// 根据索引将指定位置的卡牌移动到抽牌堆底部
    /// </summary>
    /// <param name="index">卡牌在抽牌堆中的索引（从0开始）</param>
    /// <returns>操作结果</returns>
    public static object MoveToBottomByIndex(int index)
    {
        var player = PlayerUtils.GetCurrentPlayer();
        if (player == null)
        {
            return new
            {
                status = "error",
                message = "player not found or not in combat"
            };
        }

        var pile = player.PlayerCombatState!.DrawPile;
        var cards = pile.Cards.ToList();

        if (index < 0 || index >= cards.Count)
        {
            return new
            {
                status = "error",
                message = $"invalid index {index}, must be between 0 and {cards.Count - 1}"
            };
        }

        var card = cards[index];
        pile.MoveToBottomInternal(card);

        return new
        {
            status = "ok",
            message = $"moved card '{card.Title}' at index {index} to bottom of draw pile"
        };
    }
}