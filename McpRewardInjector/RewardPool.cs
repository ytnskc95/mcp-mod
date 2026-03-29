using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 管理战斗奖励和商店物品的奖励池
/// 分别管理三种类型的奖励：战斗卡牌、商店卡牌、商店遗物
/// </summary>
public static class RewardPool
{
    private static readonly HashSet<string> _combatRewards = new();
    private static readonly HashSet<string> _shopRewards = new();
    private static readonly HashSet<string> _shopRelicRewards = new();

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

    #region Shop Relic Rewards

    public static void AddShopRelicReward(string relicTitle)
    {
        if (!string.IsNullOrEmpty(relicTitle))
            _shopRelicRewards.Add(relicTitle);
    }

    public static void RemoveShopRelicReward(string relicTitle)
    {
        _shopRelicRewards.Remove(relicTitle);
    }

    public static IEnumerable<string> GetAllShopRelicRewards()
    {
        return _shopRelicRewards.ToList();
    }

    public static bool HasAnyShopRelicRewards()
    {
        return _shopRelicRewards.Count > 0;
    }

    public static void ClearShopRelicRewards()
    {
        _shopRelicRewards.Clear();
    }

    #endregion

    #region General Management

    public static void Clear()
    {
        _combatRewards.Clear();
        _shopRewards.Clear();
        _shopRelicRewards.Clear();
    }

    public static IEnumerable<string> GetAll()
    {
        return _combatRewards.Concat(_shopRewards).Concat(_shopRelicRewards).ToList();
    }

    public static bool HasAny()
    {
        return _combatRewards.Count > 0 || _shopRewards.Count > 0 || _shopRelicRewards.Count > 0;
    }

    #endregion

    #region Matching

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

    private static bool MatchesShopRelic(RelicModel relic)
    {
        var title = relic.Title?.GetRawText() ?? relic.Id.ToString();
        return _shopRelicRewards.Any(p => title.Contains(p, StringComparison.OrdinalIgnoreCase));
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

    public static IEnumerable<RelicModel> ExtractAllMatchesForShopRelic(IEnumerable<RelicModel> relics)
    {
        var matchedRelics = new List<RelicModel>();

        foreach (var relic in relics)
            if (MatchesShopRelic(relic))
                matchedRelics.Add(relic);

        foreach (var relic in matchedRelics)
        {
            var title = relic.Title?.GetRawText() ?? relic.Id.ToString();
            _shopRelicRewards.RemoveWhere(p => title.Contains(p, StringComparison.OrdinalIgnoreCase));
        }

        return matchedRelics;
    }

    #endregion
}
