using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 管理战斗奖励和商店物品的奖励池
/// 分别管理三种类型的奖励：战斗卡牌、商店卡牌、商店遗物
///
/// 商店遗物使用有序队列（List），按 FIFO 顺序注入到商店的3个遗物槽位中。
/// 战斗卡牌和商店卡牌仍使用 HashSet（模糊匹配）。
/// </summary>
public static class RewardPool
{
    private static readonly HashSet<string> _combatRewards = new();
    private static readonly HashSet<string> _shopRewards = new();
    
    /// <summary>
    /// 商店遗物注入队列（有序，FIFO）
    /// 存储 Relic Entry ID（如 "ChemicalX", "DollysMirror"）
    /// 进入商店时按顺序依次注入到3个遗物槽位
    /// </summary>
    private static readonly List<string> _shopRelicQueue = new();

    /// <summary>
    /// 控制是否在战斗中应用奖励修改
    /// </summary>
    public static bool IsCombatRewardEnabled { get; set; }

    /// <summary>
    /// 控制是否在商店中应用奖励修改
    /// </summary>
    public static bool IsShopRewardEnabled { get; set; }

    #region Combat Rewards

    public static void AddCombatReward(string cardTitle)
    {
        if (!string.IsNullOrEmpty(cardTitle))
            _combatRewards.Add(cardTitle);
    }

    public static void RemoveCombatReward(string cardTitle)
    {
        _combatRewards.Remove(cardTitle);
    }

    public static IEnumerable<string> GetAllCombatRewards()
    {
        return _combatRewards.ToList();
    }

    public static bool HasAnyCombatRewards()
    {
        return _combatRewards.Count > 0;
    }

    public static void ClearCombatRewards()
    {
        _combatRewards.Clear();
    }

    #endregion

    #region Shop Card Rewards

    public static void AddShopReward(string cardTitle)
    {
        if (!string.IsNullOrEmpty(cardTitle))
            _shopRewards.Add(cardTitle);
    }

    public static void RemoveShopReward(string cardTitle)
    {
        _shopRewards.Remove(cardTitle);
    }

    public static IEnumerable<string> GetAllShopRewards()
    {
        return _shopRewards.ToList();
    }

    public static bool HasAnyShopRewards()
    {
        return _shopRewards.Count > 0;
    }

    public static void ClearShopRewards()
    {
        _shopRewards.Clear();
    }

    #endregion

    #region Shop Relic Rewards (FIFO Queue)

    /// <summary>
    /// 添加遗物 ID 到注入队列尾部
    /// </summary>
    public static void AddShopRelicReward(string relicId)
    {
        if (!string.IsNullOrEmpty(relicId))
            _shopRelicQueue.Add(relicId);
    }

    /// <summary>
    /// 从队列中移除指定遗物 ID（移除第一个匹配项）
    /// </summary>
    public static void RemoveShopRelicReward(string relicId)
    {
        _shopRelicQueue.Remove(relicId);
    }

    /// <summary>
    /// 获取队列中所有待注入的遗物 ID
    /// </summary>
    public static IEnumerable<string> GetAllShopRelicRewards()
    {
        return _shopRelicQueue.ToList();
    }

    public static bool HasAnyShopRelicRewards()
    {
        return _shopRelicQueue.Count > 0;
    }

    public static void ClearShopRelicRewards()
    {
        _shopRelicQueue.Clear();
    }

    /// <summary>
    /// 查看队列头部的遗物 ID（不移除）
    /// </summary>
    public static string? PeekNextShopRelicId()
    {
        return _shopRelicQueue.Count > 0 ? _shopRelicQueue[0] : null;
    }

    /// <summary>
    /// 消耗队列头部的遗物 ID（移除并返回）
    /// </summary>
    public static string? ConsumeNextShopRelicId()
    {
        if (_shopRelicQueue.Count == 0) return null;
        var id = _shopRelicQueue[0];
        _shopRelicQueue.RemoveAt(0);
        return id;
    }

    #endregion

    #region General Management

    public static void Clear()
    {
        _combatRewards.Clear();
        _shopRewards.Clear();
        _shopRelicQueue.Clear();
    }

    public static IEnumerable<string> GetAll()
    {
        return _combatRewards.Concat(_shopRewards).Concat(_shopRelicQueue).ToList();
    }

    public static bool HasAny()
    {
        return _combatRewards.Count > 0 || _shopRewards.Count > 0 || _shopRelicQueue.Count > 0;
    }

    #endregion

    #region Card Matching (战斗卡牌和商店卡牌)

    private static bool MatchesCombat(CardModel card)
    {
        var title = card.Title;
        return _combatRewards.Any(p => title.Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    private static bool MatchesShop(CardModel card)
    {
        var title = card.Title;
        return _shopRewards.Any(p => title.Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    public static CardModel? ExtractMatchForCombat(IEnumerable<CardModel> cards)
    {
        foreach (var card in cards)
            if (MatchesCombat(card))
            {
                _combatRewards.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));
                return card;
            }

        return null;
    }

    public static IEnumerable<CardModel> ExtractAllMatchesForCombat(IEnumerable<CardModel> cards)
    {
        var matchedCards = new List<CardModel>();

        foreach (var card in cards)
            if (MatchesCombat(card))
                matchedCards.Add(card);

        foreach (var card in matchedCards)
            _combatRewards.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));

        return matchedCards;
    }

    public static CardModel? ExtractMatchForShop(IEnumerable<CardModel> cards)
    {
        foreach (var card in cards)
            if (MatchesShop(card))
            {
                _shopRewards.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));
                return card;
            }

        return null;
    }

    public static IEnumerable<CardModel> ExtractAllMatchesForShop(IEnumerable<CardModel> cards)
    {
        var matchedCards = new List<CardModel>();

        foreach (var card in cards)
            if (MatchesShop(card))
                matchedCards.Add(card);

        foreach (var card in matchedCards)
            _shopRewards.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));

        return matchedCards;
    }

    #endregion
}
