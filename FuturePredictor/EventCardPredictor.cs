using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.FuturePredictor;

/// <summary>
/// 事件选项卡牌奖励预测器：
/// - 读取当前事件每个选项的 HoverTip
/// - 对「明确给出具体卡牌」的选项返回精确结果
/// - 对「可推导为卡池抽取」的选项，使用独立 RNG + 独立 Odds 副本模拟
///   （避免污染游戏原始 RNG / Odds）
/// </summary>
public static class EventCardPredictor
{
    private sealed record TipCardSpec(string Name, CardCreationOptions? Options, bool IsUpgradeForced, int Count);

    public static object PredictCurrentEventOptions(Player player)
    {
        try
        {
            var localEvent = RunManager.Instance.EventSynchronizer.GetLocalEvent();
            if (localEvent == null)
            {
                return new
                {
                    status = "error",
                    message = "No active local event"
                };
            }

            var options = localEvent.CurrentOptions;
            var result = new List<object>();

            for (var optionIndex = 0; optionIndex < options.Count; optionIndex++)
            {
                var option = options[optionIndex];
                var specs = ExtractCardSpecs(option, player);

                var predictedCards = new List<object>();
                foreach (var spec in specs)
                {
                    if (spec.Options == null)
                    {
                        predictedCards.Add(new
                        {
                            source = "hover_tip",
                            predicted = new
                            {
                                name = spec.Name,
                                exact = true,
                                note = "exact card from hover tip"
                            }
                        });
                        continue;
                    }

                    var simRng = BuildDetachedRewardsRng(player, localEvent, optionIndex, spec.Name.GetHashCode());
                    var simCardRarityOdds = CloneCardRarityOdds(player, simRng);
                    var preview = PredictFromOptions(player, simCardRarityOdds, simRng, spec.Options, spec.IsUpgradeForced, spec.Count);

                    predictedCards.Add(new
                    {
                        source = "simulated",
                        predicted = preview
                    });
                }

                result.Add(new
                {
                    optionIndex,
                    textKey = option.TextKey,
                    title = option.Title.GetRawText(),
                    cardHintCount = specs.Count,
                    predictedCards
                });
            }

            return new
            {
                status = "ok",
                eventId = localEvent.Id.ToString(),
                optionCount = options.Count,
                options = result
            };
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict event options: {ex.Message}"
            };
        }
    }

    private static List<TipCardSpec> ExtractCardSpecs(EventOption option, Player player)
    {
        var list = new List<TipCardSpec>();
        if (option.HoverTips == null)
            return list;

        foreach (var tip in option.HoverTips)
        {
            if (tip is not CardHoverTip cardTip || cardTip.Card == null)
                continue;

            var card = cardTip.Card;

            // 若 HoverTip 已经给出具体卡牌，则视为精确
            if (card.CanonicalInstance != null)
            {
                list.Add(new TipCardSpec(card.Title, null, card.IsUpgraded, 1));
                continue;
            }

            // 尝试从该卡池构建一份「非战斗默认卡牌生成」配置进行模拟
            var pool = card.Pool;
            var options = CardCreationOptions.ForNonCombatWithDefaultOdds(new[] { pool });
            list.Add(new TipCardSpec(card.Title, options, card.IsUpgraded, 3));
        }

        // 去重（按名称）
        return list
            .GroupBy(x => x.Name)
            .Select(g => g.First())
            .ToList();
    }

    private static object PredictFromOptions(
        Player player,
        CardRarityOdds cardRarityOdds,
        Rng detachedRewardsRng,
        CardCreationOptions options,
        bool forceUpgrade,
        int cardCount)
    {
        var generated = CreateForRewardDetached(player, cardRarityOdds, detachedRewardsRng, cardCount, CloneOptions(options)).ToList();

        if (forceUpgrade)
        {
            foreach (var c in generated)
            {
                if (c.IsUpgradable && !c.IsUpgraded)
                    CardCmd.Upgrade(c);
            }
        }

        return generated.Select(c => new
        {
            name = c.Title,
            id = c.Id.ToString(),
            rarity = c.Rarity.ToString(),
            cardType = c.Type.ToString(),
            isUpgraded = c.IsUpgraded,
            upgradeLevel = c.CurrentUpgradeLevel,
            description = c.Description.GetRawText()
        }).ToList();
    }

    private static IEnumerable<CardModel> CreateForRewardDetached(
        Player player,
        CardRarityOdds cardRarityOdds,
        Rng rewardsRng,
        int cardCount,
        CardCreationOptions options)
    {
        var blacklist = new List<CardModel>();
        var results = new List<CardModel>();

        for (var i = 0; i < cardCount; i++)
        {
            var card = CreateOneForRewardDetached(player, cardRarityOdds, rewardsRng, blacklist, options);
            blacklist.Add(card.CanonicalInstance);
            results.Add(card);

            if (!options.Flags.HasFlag(CardCreationFlags.NoUpgradeRoll))
            {
                RollForUpgradeDetached(player, card, rewardsRng, 0m);
            }
        }

        return results;
    }

    private static CardModel CreateOneForRewardDetached(
        Player player,
        CardRarityOdds cardRarityOdds,
        Rng rewardsRng,
        IEnumerable<CardModel> blacklist,
        CardCreationOptions options)
    {
        var pool = options.GetPossibleCards(player).Except(blacklist).ToList();

        pool = FilterForPlayerCount(player.RunState, pool).ToList();

        CardRarity? selectedRarity = null;
        IEnumerable<CardModel> candidates;

        if (options.RarityOdds == CardRarityOddsType.Uniform)
        {
            candidates = pool.Where(c => c.Rarity != CardRarity.Basic && c.Rarity != CardRarity.Ancient);
        }
        else
        {
            var allowed = pool.Select(c => c.Rarity).ToHashSet();
            selectedRarity = RollForRarityDetached(cardRarityOdds, options.RarityOdds, options.Source, allowed,
                options.Flags.HasFlag(CardCreationFlags.ForceRarityOddsChange));

            if (selectedRarity == CardRarity.None)
                throw new InvalidOperationException($"Could not roll a valid rarity. Odds={options.RarityOdds}");

            candidates = pool.Where(c => c.Rarity == selectedRarity);
        }

        var picked = rewardsRng.NextItem(candidates);
        if (picked == null)
            throw new InvalidOperationException($"Could not pick a card. SelectedRarity={selectedRarity}");

        return player.RunState.CreateCard(picked, player);
    }

    private static CardRarity RollForRarityDetached(
        CardRarityOdds cardRarityOdds,
        CardRarityOddsType rollMethod,
        CardCreationSource source,
        HashSet<CardRarity> allowedRarities,
        bool forceRarityOddsChange)
    {
        var useChangingOdds = forceRarityOddsChange ||
                              (source == CardCreationSource.Encounter &&
                               (uint)(rollMethod - 1) <= 2u);

        var rarity = useChangingOdds
            ? cardRarityOdds.Roll(rollMethod)
            : cardRarityOdds.RollWithBaseOdds(rollMethod);

        while (!allowedRarities.Contains(rarity) && rarity != CardRarity.None)
            rarity = rarity.GetNextHighestRarity();

        return rarity;
    }

    private static IEnumerable<CardModel> FilterForPlayerCount(IRunState runState, IEnumerable<CardModel> options)
    {
        if (runState.Players.Count > 1)
            return options.Where(c => c.MultiplayerConstraint != CardMultiplayerConstraint.SingleplayerOnly);

        return options.Where(c => c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly);
    }

    private static void RollForUpgradeDetached(Player player, CardModel card, Rng rng, decimal baseChance)
    {
        if (!card.IsUpgradable)
            return;

        // 对齐源码：非稀有在更高层数有提升概率
        decimal chance = baseChance;
        if (card.Rarity != CardRarity.Rare)
        {
            var currentActIndex = player.RunState.CurrentActIndex;
            var upgradedCardOddScaling = AscensionHelper.GetValueIfAscension(
                MegaCrit.Sts2.Core.Entities.Ascension.AscensionLevel.Scarcity,
                0.125m,
                0.25m);
            chance += currentActIndex * upgradedCardOddScaling;
        }

        if ((decimal)rng.NextFloat() <= chance)
            CardCmd.Upgrade(card);
    }

    private static CardCreationOptions CloneOptions(CardCreationOptions original)
    {
        if (original.CustomCardPool != null)
        {
            return new CardCreationOptions(original.CustomCardPool, original.Source, original.RarityOdds)
                .WithFlags(original.Flags);
        }

        return new CardCreationOptions(original.CardPools, original.Source, original.RarityOdds, original.CardPoolFilter)
            .WithFlags(original.Flags);
    }

    private static Rng BuildDetachedRewardsRng(Player player, EventModel localEvent, int optionIndex, int salt)
    {
        var baseSeed = player.PlayerRng.Rewards.Seed;
        var eventHash = (uint)localEvent.Id.ToString().GetHashCode();
        var seed = baseSeed ^ eventHash ^ ((uint)optionIndex * 2654435761u) ^ (uint)salt;
        return new Rng(seed, player.PlayerRng.Rewards.Counter);
    }

    private static CardRarityOdds CloneCardRarityOdds(Player player, Rng detachedRewardsRng)
    {
        var current = player.PlayerOdds.CardRarity.CurrentValue;
        return new CardRarityOdds(current, detachedRewardsRng);
    }
}
