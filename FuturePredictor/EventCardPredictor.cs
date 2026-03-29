using System.Reflection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.FuturePredictor;

/// <summary>
/// 事件卡牌预测（源码级外部模拟）：
/// - 不依赖 CardHoverTip 获取卡牌
/// - 按事件源码中的“点击后生成卡牌”逻辑，使用独立 RNG/Odds 进行模拟
/// - 避免污染真实游戏 RNG 与 Odds
/// </summary>
public static class EventCardPredictor
{
    public static object PredictCurrentEventOptions(Player player)
    {
        try
        {
            var localEvent = RunManager.Instance.EventSynchronizer.GetLocalEvent();
            if (localEvent == null)
            {
                return new { status = "error", message = "No active local event" };
            }

            var options = localEvent.CurrentOptions;
            var result = new List<object>();

            for (var optionIndex = 0; optionIndex < options.Count; optionIndex++)
            {
                var option = options[optionIndex];
                var predicted = PredictForOption(player, localEvent, option, optionIndex);
                result.Add(new
                {
                    optionIndex,
                    textKey = option.TextKey,
                    title = option.Title.GetRawText(),
                    prediction = predicted
                });
            }

            return new
            {
                status = "ok",
                eventId = localEvent.Id.ToString(),
                eventType = localEvent.GetType().Name,
                optionCount = options.Count,
                options = result
            };
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict event cards: {ex.Message}"
            };
        }
    }

    private static object PredictForOption(Player player, EventModel ev, EventOption option, int optionIndex)
    {
        // 按事件类型分发（源码级）
        if (ev is BrainLeech)
            return PredictBrainLeech(player, ev, option, optionIndex);

        if (ev is TheFutureOfPotions)
            return PredictFutureOfPotions(player, (TheFutureOfPotions)ev, option, optionIndex);

        if (ev is ColorfulPhilosophers)
            return PredictColorfulPhilosophers(player, ev, option, optionIndex);

        if (ev is Trial)
            return PredictTrial(player, ev, option, optionIndex);

        return new
        {
            status = "unsupported",
            message = "Current event is not yet implemented for source-level card simulation"
        };
    }

    // ------------------------
    // BrainLeech
    // ------------------------
    private static object PredictBrainLeech(Player player, EventModel ev, EventOption option, int optionIndex)
    {
        // SHARE_KNOWLEDGE: CreateForReward(... FromCardChoiceCount, character pool default odds) -> 5选1
        if (option.TextKey.Contains("SHARE_KNOWLEDGE", StringComparison.OrdinalIgnoreCase))
        {
            var count = ev.DynamicVars["FromCardChoiceCount"].IntValue;
            var options = CardCreationOptions.ForNonCombatWithDefaultOdds(new[] { player.Character.CardPool });

            var bundle = SimulateSingleBundle(player, ev, optionIndex, options, count, "BrainLeech:ShareKnowledge");
            return new
            {
                status = "ok",
                mode = "grid_select_candidates",
                selectCount = 1,
                cards = bundle
            };
        }

        // RIP: 每次给1个 CardReward(3张，colorless，default odds)，循环 RewardCount 次
        if (option.TextKey.Contains("RIP", StringComparison.OrdinalIgnoreCase))
        {
            var rewardCount = ev.DynamicVars["RewardCount"].IntValue;
            var cardCount = 3;
            var options = CardCreationOptions.ForNonCombatWithDefaultOdds(new[] { ModelDb.CardPool<MegaCrit.Sts2.Core.Models.CardPools.ColorlessCardPool>() });

            var bundles = SimulateBundles(player, ev, optionIndex, options, rewardCount, cardCount, "BrainLeech:Rip");
            return new
            {
                status = "ok",
                mode = "card_reward",
                rewardCount,
                cardCountPerReward = cardCount,
                rewards = bundles
            };
        }

        return new { status = "ok", mode = "no_card_reward" };
    }

    // ------------------------
    // TheFutureOfPotions
    // ------------------------
    private static object PredictFutureOfPotions(Player player, TheFutureOfPotions ev, EventOption option, int optionIndex)
    {
        // INITIAL 里每个可点选项都是 POTION 交易，核心是：
        // rarity 由 potion 决定；type 来自事件内部 _cardTypes[potion]；给 1 个 CardReward(3张) 并全部升级
        if (!option.TextKey.Contains("POTION", StringComparison.OrdinalIgnoreCase))
            return new { status = "ok", mode = "no_card_reward" };

        var potion = ExtractPotionFromOption(option);
        if (potion == null)
            return new { status = "error", message = "Cannot resolve potion for this option" };

        var mappedType = GetFutureOfPotionsMappedType(ev, potion);
        if (mappedType == null)
            return new { status = "error", message = "Cannot resolve mapped card type for potion" };

        var targetRarity = potion.Rarity switch
        {
            PotionRarity.Rare or PotionRarity.Event => CardRarity.Rare,
            PotionRarity.Uncommon => CardRarity.Uncommon,
            PotionRarity.Common or PotionRarity.Token => CardRarity.Common,
            _ => CardRarity.Common
        };

        var options = CardCreationOptions
            .ForNonCombatWithUniformOdds(new[] { player.Character.CardPool }, c => c.Rarity == targetRarity && c.Type == mappedType.Value)
            .WithFlags(CardCreationFlags.NoRarityModification);

        var cards = SimulateSingleBundle(player, ev, optionIndex, options, 3, "TheFutureOfPotions:Trade", forceUpgradeAll: true);
        return new
        {
            status = "ok",
            mode = "card_reward",
            potion = potion.Title.GetRawText(),
            potionRarity = potion.Rarity.ToString(),
            targetRarity = targetRarity.ToString(),
            targetType = mappedType.Value.ToString(),
            reward = cards
        };
    }

    // ------------------------
    // ColorfulPhilosophers
    // ------------------------
    private static object PredictColorfulPhilosophers(Player player, EventModel ev, EventOption option, int optionIndex)
    {
        // 每个选项对应一个异色卡池；点击后给 3 组卡牌奖励：
        // common / uncommon / rare，每组 base.DynamicVars.Cards 张
        var suffix = option.TextKey.Split('.').LastOrDefault() ?? "";
        var pool = ModelDb.AllCharacterCardPools.FirstOrDefault(p =>
            string.Equals(p.EnergyColorName.ToUpperInvariant(), suffix, StringComparison.OrdinalIgnoreCase));

        if (pool == null)
            return new { status = "ok", mode = "no_card_reward" };

        var perRewardCount = ev.DynamicVars.Cards.IntValue;

        var commonOpts = new CardCreationOptions(new[] { pool }, CardCreationSource.Other, CardRarityOddsType.Uniform,
                c => c.Rarity == CardRarity.Common)
            .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoUpgradeRoll);

        var uncommonOpts = new CardCreationOptions(new[] { pool }, CardCreationSource.Other, CardRarityOddsType.Uniform,
                c => c.Rarity == CardRarity.Uncommon)
            .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoUpgradeRoll);

        var rareOpts = new CardCreationOptions(new[] { pool }, CardCreationSource.Other, CardRarityOddsType.Uniform,
                c => c.Rarity == CardRarity.Rare)
            .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoUpgradeRoll);

        // 每个选项独立模拟时，按真实执行顺序连续滚动同一套 detached rng/odds
        var rewardsRng = BuildDetachedRewardsRng(player, ev, optionIndex, "ColorfulPhilosophers".GetHashCode());
        var cardRarityOdds = CloneCardRarityOdds(player, rewardsRng);

        var common = CreateForRewardDetached(player, cardRarityOdds, rewardsRng, perRewardCount, CloneOptions(commonOpts))
            .Select(ToCardDto).ToList();
        var uncommon = CreateForRewardDetached(player, cardRarityOdds, rewardsRng, perRewardCount, CloneOptions(uncommonOpts))
            .Select(ToCardDto).ToList();
        var rare = CreateForRewardDetached(player, cardRarityOdds, rewardsRng, perRewardCount, CloneOptions(rareOpts))
            .Select(ToCardDto).ToList();

        return new
        {
            status = "ok",
            mode = "multi_card_reward",
            pool = pool.Id.ToString(),
            perRewardCount,
            rewards = new
            {
                common,
                uncommon,
                rare
            }
        };
    }

    // ------------------------
    // Trial
    // ------------------------
    private static object PredictTrial(Player player, EventModel ev, EventOption option, int optionIndex)
    {
        // 只有 NONDESCRIPT_GUILTY 分支会给 2 个默认卡牌奖励（每个3张）
        if (!option.TextKey.Contains("NONDESCRIPT.options.GUILTY", StringComparison.OrdinalIgnoreCase))
            return new { status = "ok", mode = "no_card_reward" };

        var options = CardCreationOptions.ForNonCombatWithDefaultOdds(new[] { player.Character.CardPool });
        var rewards = SimulateBundles(player, ev, optionIndex, options, rewardCount: 2, cardCountPerReward: 3,
            saltTag: "Trial:NondescriptGuilty");

        return new
        {
            status = "ok",
            mode = "card_reward",
            rewardCount = 2,
            cardCountPerReward = 3,
            rewards
        };
    }

    // ------------------------
    // Shared simulation helpers
    // ------------------------
    private static List<object> SimulateSingleBundle(
        Player player,
        EventModel ev,
        int optionIndex,
        CardCreationOptions options,
        int cardCount,
        string saltTag,
        bool forceUpgradeAll = false)
    {
        var rewardsRng = BuildDetachedRewardsRng(player, ev, optionIndex, saltTag.GetHashCode());
        var cardRarityOdds = CloneCardRarityOdds(player, rewardsRng);

        var cards = CreateForRewardDetached(player, cardRarityOdds, rewardsRng, cardCount, CloneOptions(options)).ToList();
        if (forceUpgradeAll)
        {
            foreach (var c in cards)
                if (c.IsUpgradable && !c.IsUpgraded)
                    CardCmd.Upgrade(c);
        }

        return cards.Select(ToCardDto).ToList();
    }

    private static List<List<object>> SimulateBundles(
        Player player,
        EventModel ev,
        int optionIndex,
        CardCreationOptions options,
        int rewardCount,
        int cardCountPerReward,
        string saltTag)
    {
        var rewardsRng = BuildDetachedRewardsRng(player, ev, optionIndex, saltTag.GetHashCode());
        var cardRarityOdds = CloneCardRarityOdds(player, rewardsRng);

        var bundles = new List<List<object>>();
        for (var i = 0; i < rewardCount; i++)
        {
            var cards = CreateForRewardDetached(player, cardRarityOdds, rewardsRng, cardCountPerReward, CloneOptions(options))
                .Select(ToCardDto)
                .ToList();
            bundles.Add(cards);
        }

        return bundles;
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
                RollForUpgradeDetached(player, card, rewardsRng, 0m);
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
                              (source == CardCreationSource.Encounter && (uint)(rollMethod - 1) <= 2u);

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
            return new CardCreationOptions(original.CustomCardPool, original.Source, original.RarityOdds).WithFlags(original.Flags);

        return new CardCreationOptions(original.CardPools, original.Source, original.RarityOdds, original.CardPoolFilter)
            .WithFlags(original.Flags);
    }

    private static Rng BuildDetachedRewardsRng(Player player, EventModel ev, int optionIndex, int salt)
    {
        var baseSeed = player.PlayerRng.Rewards.Seed;
        var eventHash = (uint)ev.Id.ToString().GetHashCode();
        var seed = baseSeed ^ eventHash ^ ((uint)optionIndex * 2654435761u) ^ (uint)salt;
        return new Rng(seed, player.PlayerRng.Rewards.Counter);
    }

    private static CardRarityOdds CloneCardRarityOdds(Player player, Rng detachedRewardsRng)
    {
        var current = player.PlayerOdds.CardRarity.CurrentValue;
        return new CardRarityOdds(current, detachedRewardsRng);
    }

    private static object ToCardDto(CardModel c)
    {
        return new
        {
            name = c.Title,
            id = c.Id.ToString(),
            rarity = c.Rarity.ToString(),
            cardType = c.Type.ToString(),
            isUpgraded = c.IsUpgraded,
            upgradeLevel = c.CurrentUpgradeLevel,
            description = c.Description.GetRawText()
        };
    }

    private static PotionModel? ExtractPotionFromOption(EventOption option)
    {
        if (option.HoverTips == null)
            return null;

        foreach (var tip in option.HoverTips)
            if (tip.CanonicalModel is PotionModel p)
                return p;

        return null;
    }

    private static CardType? GetFutureOfPotionsMappedType(TheFutureOfPotions ev, PotionModel potion)
    {
        var f = typeof(TheFutureOfPotions).GetField("_cardTypes", BindingFlags.NonPublic | BindingFlags.Instance);
        if (f?.GetValue(ev) is not Dictionary<PotionModel, CardType> dict)
            return null;

        foreach (var kv in dict)
            if (kv.Key.Id == potion.Id)
                return kv.Value;

        return null;
    }
}
