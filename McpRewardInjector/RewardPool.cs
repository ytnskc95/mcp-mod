using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

/// <summary>
/// 管理战斗奖励和商店物品的奖励池
///
/// 战斗卡牌 / 商店卡牌：HashSet（模糊标题匹配，去重）
/// 商店遗物（第三格）：有序队列（FIFO），每次进商店消耗一个
///   - 只接受 Shop rarity 的遗物 ID
///   - 按 Entry ID 精确匹配（如 "ChemicalX"、"DollysMirror"）
/// </summary>
public static class RewardPool
{
    private static readonly HashSet<string> _combatRewards = new();
    private static readonly HashSet<string> _shopRewards = new();

    /// <summary>
    /// 商店遗物注入队列（有序，FIFO）— 第三格 Shop rarity 专用
    /// 存储已验证的 Relic Entry ID（必须是 Shop rarity）
    /// 进入商店时从头部消耗一个，注入到第三格
    /// </summary>
    private static readonly List<string> _shopRelicQueue = new();

    /// <summary>
    /// 商店前两格遗物注入队列（有序，FIFO）
    /// 存储已验证的 Relic Entry ID（Common/Uncommon/Rare）
    /// 进入商店时依次替换第1、2格遗物（同稀有度不要求，直接替换）
    /// 验证条件：遗物必须在 grab bag 中存在
    /// </summary>
    private static readonly List<string> _shopRelicSlotQueue = new();

    public static bool IsCombatRewardEnabled { get; set; }
    public static bool IsShopRewardEnabled { get; set; }

    #region Combat Rewards

    public static void AddCombatReward(string cardTitle)
    {
        if (!string.IsNullOrEmpty(cardTitle))
            _combatRewards.Add(cardTitle);
    }

    public static void RemoveCombatReward(string cardTitle) => _combatRewards.Remove(cardTitle);

    public static IEnumerable<string> GetAllCombatRewards() => _combatRewards.ToList();

    public static bool HasAnyCombatRewards() => _combatRewards.Count > 0;

    public static void ClearCombatRewards() => _combatRewards.Clear();

    #endregion

    #region Shop Card Rewards

    public static void AddShopReward(string cardTitle)
    {
        if (!string.IsNullOrEmpty(cardTitle))
            _shopRewards.Add(cardTitle);
    }

    public static void RemoveShopReward(string cardTitle) => _shopRewards.Remove(cardTitle);

    public static IEnumerable<string> GetAllShopRewards() => _shopRewards.ToList();

    public static bool HasAnyShopRewards() => _shopRewards.Count > 0;

    public static void ClearShopRewards() => _shopRewards.Clear();

    #endregion

    #region Shop Relic Queue (第三格，FIFO)

    /// <summary>
    /// 验证并添加遗物 ID 到队列尾部。
    /// 返回 (success, errorMessage, resolvedEntry)
    /// </summary>
    public static (bool ok, string? error, string? resolvedEntry) TryAddShopRelic(string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId))
            return (false, "Name cannot be empty", null);

        // 先尝试精确匹配 Entry ID
        var relic = ModelDb.AllRelics
            .FirstOrDefault(r => string.Equals(r.Id.Entry, nameOrId, StringComparison.OrdinalIgnoreCase));

        // 再尝试 Title 模糊匹配
        if (relic == null)
        {
            var matches = ModelDb.AllRelics
                .Where(r => r.Rarity == RelicRarity.Shop)
                .Where(r =>
                {
                    var title = r.Title.GetRawText();
                    return title.Contains(nameOrId, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            if (matches.Count == 1)
                relic = matches[0];
            else if (matches.Count > 1)
                return (false,
                    $"Ambiguous: '{nameOrId}' matches {matches.Count} relics: {string.Join(", ", matches.Select(r => $"{r.Id.Entry}({r.Title.GetRawText()})"))}. Use exact Entry ID.",
                    null);
        }

        if (relic == null)
            return (false, $"Relic '{nameOrId}' not found", null);

        if (relic.Rarity != RelicRarity.Shop)
            return (false,
                $"Relic '{relic.Id.Entry}' is {relic.Rarity} rarity, not Shop. Only Shop relics can be added.", null);

        _shopRelicQueue.Add(relic.Id.Entry);
        return (true, null, relic.Id.Entry);
    }

    /// <summary>
    /// 按索引从队列中移除
    /// </summary>
    public static (bool ok, string? error, string? removed) RemoveShopRelicAt(int index)
    {
        if (index < 0 || index >= _shopRelicQueue.Count)
            return (false, $"Invalid index {index}. Queue size: {_shopRelicQueue.Count}", null);

        var removed = _shopRelicQueue[index];
        _shopRelicQueue.RemoveAt(index);
        return (true, null, removed);
    }

    /// <summary>
    /// 按 Entry ID 从队列中移除第一个匹配项
    /// </summary>
    public static void RemoveShopRelicReward(string relicId) => _shopRelicQueue.Remove(relicId);

    public static IReadOnlyList<string> GetShopRelicQueue() => _shopRelicQueue.AsReadOnly();

    public static bool HasAnyShopRelicRewards() => _shopRelicQueue.Count > 0;

    public static void ClearShopRelicRewards() => _shopRelicQueue.Clear();

    public static string? PeekNextShopRelicId() =>
        _shopRelicQueue.Count > 0 ? _shopRelicQueue[0] : null;

    public static string? ConsumeNextShopRelicId()
    {
        if (_shopRelicQueue.Count == 0) return null;
        var id = _shopRelicQueue[0];
        _shopRelicQueue.RemoveAt(0);
        return id;
    }

    // 兼容旧接口
    public static IEnumerable<string> GetAllShopRelicRewards() => _shopRelicQueue.ToList();

    #endregion

    #region Shop Relic Slot Queue (第1、2格，FIFO)

    /// <summary>
    /// 添加遗物到前两格替换队列。
    /// 验证：遗物存在 且 不是 Shop rarity（Shop rarity 走第三格队列）。
    /// Grab bag 验证延迟到注入时执行（进商店时检查）。
    /// </summary>
    public static (bool ok, string? error, string? resolvedEntry) TryAddShopSlotRelic(string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId))
            return (false, "Name cannot be empty", null);

        // 精确匹配 Entry ID
        var relic = ModelDb.AllRelics
            .FirstOrDefault(r => string.Equals(r.Id.Entry, nameOrId, StringComparison.OrdinalIgnoreCase));

        // 模糊匹配 Title
        if (relic == null)
        {
            var matches = ModelDb.AllRelics
                .Where(r => r.Rarity != RelicRarity.Shop)
                .Where(r => r.Title.GetRawText().Contains(nameOrId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (matches.Count == 1) relic = matches[0];
            else if (matches.Count > 1)
                return (false,
                    $"Ambiguous: '{nameOrId}' matches {matches.Count} relics: {string.Join(", ", matches.Select(r => $"{r.Id.Entry}({r.Title.GetRawText()})"))}. Use exact Entry ID.",
                    null);
        }

        if (relic == null)
            return (false, $"Relic '{nameOrId}' not found", null);

        if (relic.Rarity == RelicRarity.Shop)
            return (false, $"'{relic.Id.Entry}' is Shop rarity. Use the shop_relic queue (third slot) for Shop relics.",
                null);

        _shopRelicSlotQueue.Add(relic.Id.Entry);
        return (true, null, relic.Id.Entry);
    }

    public static (bool ok, string? error, string? removed) RemoveShopSlotRelicAt(int index)
    {
        if (index < 0 || index >= _shopRelicSlotQueue.Count)
            return (false, $"Invalid index {index}. Queue size: {_shopRelicSlotQueue.Count}", null);
        var removed = _shopRelicSlotQueue[index];
        _shopRelicSlotQueue.RemoveAt(index);
        return (true, null, removed);
    }

    public static IReadOnlyList<string> GetShopSlotRelicQueue() => _shopRelicSlotQueue.AsReadOnly();
    public static bool HasAnyShopSlotRelics() => _shopRelicSlotQueue.Count > 0;
    public static void ClearShopSlotRelics() => _shopRelicSlotQueue.Clear();

    public static string? ConsumeNextShopSlotRelicId()
    {
        if (_shopRelicSlotQueue.Count == 0) return null;
        var id = _shopRelicSlotQueue[0];
        _shopRelicSlotQueue.RemoveAt(0);
        return id;
    }

    #endregion

    #region General

    public static void Clear()
    {
        _combatRewards.Clear();
        _shopRewards.Clear();
        _shopRelicQueue.Clear();
        _shopRelicSlotQueue.Clear();
    }

    public static IEnumerable<string> GetAll() =>
        _combatRewards.Concat(_shopRewards).Concat(_shopRelicQueue).ToList();

    public static bool HasAny() =>
        _combatRewards.Count > 0 || _shopRewards.Count > 0 || _shopRelicQueue.Count > 0;

    #endregion

    #region Card Matching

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

    public static IEnumerable<CardModel> ExtractAllMatchesForCombat(IEnumerable<CardModel> cards)
    {
        var matched = new List<CardModel>();
        foreach (var card in cards)
            if (MatchesCombat(card))
                matched.Add(card);

        foreach (var card in matched)
            _combatRewards.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));

        return matched;
    }

    public static IEnumerable<CardModel> ExtractAllMatchesForShop(IEnumerable<CardModel> cards)
    {
        var matched = new List<CardModel>();
        foreach (var card in cards)
            if (MatchesShop(card))
                matched.Add(card);

        foreach (var card in matched)
            _shopRewards.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));

        return matched;
    }

    #endregion
}