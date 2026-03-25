using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Random;

namespace McpMod.FuturePredictor;

/// <summary>
/// HiddenGem卡牌预测器 - 预测HiddenGem会选择的卡牌
/// </summary>
public static class HiddenGemPredictor
{
    // 缓存相关字段
    private static uint _hiddenGemSeed;
    private static int _hiddenGemCounter;
    private static string? _hiddenGemDrawPileHash;
    private static object? _hiddenGemCache;

    /// <summary>
    /// 预测HiddenGem会选择的卡牌
    /// </summary>
    /// <returns>
    /// 返回预测的卡牌信息，包括：
    /// - allCandidates: 所有可选的卡牌列表
    /// - selectedCard: 被选中的卡牌
    /// - selectedIndex: 卡牌在抽牌堆中的索引
    /// </returns>
    public static object PredictHiddenGem(Player player)
    {
        try
        {
            var currentSeed = player.RunState.Rng.CombatCardSelection.Seed;
            var currentCounter = player.RunState.Rng.CombatCardSelection.Counter;

            // 获取抽牌堆
            var playerCombatState = player.PlayerCombatState!;
            var drawPile = playerCombatState.DrawPile;
            var drawPileCards = drawPile.Cards.ToList();
            
            // 计算抽牌堆的hash
            var currentDrawPileHash = string.Join(",", drawPileCards.Select(c => c.Title));
            // 检查缓存
            if (currentSeed == _hiddenGemSeed && currentCounter == _hiddenGemCounter && _hiddenGemCache != null)
            {
                if (currentDrawPileHash == _hiddenGemDrawPileHash) return _hiddenGemCache;
            }
            
            if (drawPileCards.Count == 0)
            {
                var emptyResult = new
                {
                    status = "ok",
                    message = "Draw pile is empty",
                    allCandidates = new List<object>(),
                    selectedCard = (object?)null,
                    selectedIndex = -1
                };
                _hiddenGemSeed = currentSeed;
                _hiddenGemCounter = currentCounter;
                _hiddenGemDrawPileHash = currentDrawPileHash;
                _hiddenGemCache = emptyResult;
                return emptyResult;
            }

            // 克隆RNG - 使用相同的Seed和Counter创建新实例
            var rng = new Rng(currentSeed, currentCounter);

            // 过滤出可以选择的卡牌
            // 1. 排除不可使用的卡牌 (Unplayable关键字)
            // 2. 排除Power和Status卡牌
            var playableCards = drawPileCards.Where(c =>
            {
                // 检查是否有Unplayable关键字
                bool isUnplayable = c.Keywords.Contains(CardKeyword.Unplayable);
                if (isUnplayable)
                    return false;

                // 检查是否是Power或Status类型（不能选择）
                bool isPowerOrStatus = (uint)(c.Type - 5) <= 1u; // CardType.Power = 5, CardType.Status = 6
                if (isPowerOrStatus)
                    return false;

                return true;
            }).ToList();

            // 优先选择Attack/Skill/Power类型的卡牌
            var preferredCards = playableCards.Where(c =>
            {
                CardType type = c.Type;
                // CardType.Attack = 1, CardType.Skill = 2, CardType.Power = 3
                return (uint)(type - 1) <= 2u;
            }).ToList();

            // 选择使用哪个集合（优先使用preferredCards）
            var candidateCards = preferredCards.Count == 0 ? playableCards : preferredCards;

            // 使用克隆的RNG选择卡牌
            var selectedCard = rng.NextItem(candidateCards);

            // 找到选中卡牌在原始抽牌堆中的索引
            int selectedIndex = -1;
            if (selectedCard != null)
            {
                selectedIndex = drawPileCards.IndexOf(selectedCard);
            }

            var result = new
            {
                status = "ok",
                allCandidates = candidateCards.Select(c => new
                {
                    index = drawPileCards.IndexOf(c),
                    name = c.Title,
                    cardType = c.Type.ToString(),
                    rarity = c.Rarity.ToString(),
                    description = c.Description.GetRawText(),
                    energyCost = c.EnergyCost.Canonical,
                    isUpgraded = c.IsUpgraded,
                    upgradeLevel = c.CurrentUpgradeLevel,
                    isPreferred = preferredCards.Contains(c)
                }).ToList(),
                selectedCard = selectedCard == null
                    ? null
                    : new
                    {
                        index = selectedIndex,
                        name = selectedCard.Title,
                        cardType = selectedCard.Type.ToString(),
                        rarity = selectedCard.Rarity.ToString(),
                        description = selectedCard.Description.GetRawText(),
                        energyCost = selectedCard.EnergyCost.Canonical,
                        isUpgraded = selectedCard.IsUpgraded,
                        upgradeLevel = selectedCard.CurrentUpgradeLevel
                    },
                selectedIndex,
                stats = new
                {
                    totalDrawPileCards = drawPileCards.Count,
                    playableCandidates = playableCards.Count,
                    preferredCandidates = preferredCards.Count,
                    selectedFromPreferred = selectedCard != null && preferredCards.Contains(selectedCard)
                }
            };

            // 更新缓存
            _hiddenGemSeed = currentSeed;
            _hiddenGemCounter = currentCounter;
            _hiddenGemDrawPileHash = currentDrawPileHash;
            _hiddenGemCache = result;

            return result;
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict HiddenGem: {ex.Message}"
            };
        }
    }
}