using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;

namespace McpMod.McpRewardInjector;

[HarmonyPatch(typeof(CardFactory))]
public static class CardFactoryPatches
{
    private static decimal UpgradedCardOddScaling =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.Scarcity, 0.125m, 0.25m);

    private static IEnumerable<CardModel> FilterForPlayerCount(IRunState runState, IEnumerable<CardModel> options)
    {
        if (runState.Players.Count > 1)
            return options.Where(c =>
                c.MultiplayerConstraint != CardMultiplayerConstraint.SingleplayerOnly);

        return options.Where(c => c.MultiplayerConstraint != CardMultiplayerConstraint.MultiplayerOnly);
    }


    private static CardRarity RollForRarity(Player player, CardRarityOddsType rollMethod, CardCreationSource source,
        HashSet<CardRarity> allowedRarities, bool forceRarityOddsChange)
    {
        var flag = forceRarityOddsChange;
        var flag2 = flag;
        if (!flag2)
        {
            var flag3 = source == CardCreationSource.Encounter;
            var flag4 = flag3;
            if (flag4)
            {
                var flag5 = (uint)(rollMethod - 1) <= 2u;
                flag4 = flag5;
            }

            flag2 = flag4;
        }

        var cardRarity = !flag2
            ? player.PlayerOdds.CardRarity.RollWithBaseOdds(rollMethod)
            : player.PlayerOdds.CardRarity.Roll(rollMethod);
        while (!allowedRarities.Contains(cardRarity) && cardRarity != CardRarity.None)
            cardRarity = cardRarity.GetNextHighestRarity();

        return cardRarity;
    }

    // 拦截 CreateForReward
    [HarmonyPatch(nameof(CardFactory.CreateForReward))]
    [HarmonyPatch("CreateForReward", typeof(Player), typeof(IEnumerable<CardModel>), typeof(CardCreationOptions))]
    [HarmonyPrefix]
    public static bool CreateForReward_Prefix(ref CardModel __result, Player player,
        IEnumerable<CardModel> blacklist, CardCreationOptions options)
    {
        if (!RewardPool.HasAny()) return true;

        var blackList = blacklist.ToList();
        options = Hook.ModifyCardRewardCreationOptions(player.RunState, player, options);
        IEnumerable<CardModel> options2 = options.GetPossibleCards(player).Except(blackList).ToList();
        options2 = FilterForPlayerCount(player.RunState, options2).ToArray();

        CardRarity? selectedRarity = null;
        IEnumerable<CardModel> items;
        if (options.RarityOdds == CardRarityOddsType.Uniform)
        {
            items = options2.Where(c => c.Rarity != CardRarity.Basic && c.Rarity != CardRarity.Ancient);
        }
        else
        {
            var allowedRarities = options2.Select(c => c.Rarity).ToHashSet();
            selectedRarity = RollForRarity(player, options.RarityOdds, options.Source, allowedRarities,
                options.Flags.HasFlag(CardCreationFlags.ForceRarityOddsChange));
            if (selectedRarity == CardRarity.None)
                throw new InvalidOperationException(
                    $"Tried to create a card for a reward, but we couldn't generate a valid rarity! Odds: {options.RarityOdds} Card pool: {string.Join(",", options2)}, blacklist: {string.Join(",", blackList)}");

            items = options2.Where(card => card.Rarity == selectedRarity);
        }

        var itemList = items.ToList();
        var matchedRewards = RewardPool.ExtractAllMatches(itemList).ToList();
        if (matchedRewards.Count > 0)
        {
            itemList = matchedRewards;
            McpMod.Logger.Info($"[CreateForReward_Prefix] {matchedRewards.Count} match.");
        }

        var rng = options.RngOverride ?? player.PlayerRng.Rewards;
        var cardModel = rng.NextItem(itemList);
        if (cardModel == null)
            throw new InvalidOperationException(
                $"Tried to create a card for a reward, but we couldn't generate a valid card! Selected rarity: {selectedRarity}, card pool: {string.Join(",", options2)}, blacklist: {string.Join(",", blackList)}, odds: {options.RarityOdds}");

        __result = player.RunState.CreateCard(cardModel, player);
        return false;
    }

    [HarmonyPatch(nameof(CardFactory.GetForCombat))]
    [HarmonyPrefix]
    public static bool GetForCombat_Prefix(ref IEnumerable<CardModel> __result, Player player,
        IEnumerable<CardModel> cards, int count, Rng rng)
    {
        if (!RewardPool.HasAny()) return true;

        var options = CardFactory.FilterForCombat(cards).ToList();
        options = FilterForPlayerCount(player.RunState, options).ToList();
        var resultList = new List<CardModel>();
        for (var i = 0; i < count; i++)
        {
            var itemList = options.ToList();
            var matchedRewards = RewardPool.ExtractAllMatches(itemList).ToList();
            if (matchedRewards.Count > 0)
            {
                itemList = matchedRewards;
                McpMod.Logger.Info($"[GetForCombat_Prefix] {matchedRewards.Count} match.");
            }

            var canonicalCard = rng.NextItem(itemList)!;
            var item = player.Creature.CombatState!.CreateCard(canonicalCard, player);
            resultList.Add(item);
        }

        __result = resultList.ToList();
        return false;
    }

    [HarmonyPatch(nameof(CardFactory.CreateForMerchant))]
    [HarmonyPatch("CreateForMerchant", typeof(Player), typeof(IEnumerable<CardModel>), typeof(CardType))]
    [HarmonyPrefix]
    public static bool CreateForMerchant_CardType(ref CardCreationResult __result, Player player,
        IEnumerable<CardModel> options, CardType type)
    {
        if (!RewardPool.HasAny()) return true;

        if (player.Character is Deprived)
            throw new InvalidOperationException(
                "Merchant inventory can't be generated for the test character. Update your test to use Ironclad.");
        options = Hook.ModifyMerchantCardPool(player.RunState, player, options);
        options = options.Where(c => c.Rarity != CardRarity.Basic);
        options = FilterForPlayerCount(player.RunState, options);
        var source = options.ToArray();
        var rolledRarity = Hook.ModifyMerchantCardRarity(player.RunState, player,
            player.PlayerOdds.CardRarity.RollWithoutChangingFutureOdds(CardRarityOddsType.Shop));
        var list = source.Where(c => c.Rarity == rolledRarity && c.Type == type).ToList();
        while (list.Count == 0)
        {
            rolledRarity = rolledRarity.GetNextHighestRarity();
            if (rolledRarity == CardRarity.None)
                throw new InvalidOperationException(
                    "Can't generate a valid rarity for the merchant card options passed.");
            list = source.Where(c => c.Rarity == rolledRarity && c.Type == type).ToList();
        }

        var itemList = list;
        var matchedRewards = RewardPool.ExtractAllMatches(itemList).ToList();
        if (matchedRewards.Count > 0)
        {
            itemList = matchedRewards;
            McpMod.Logger.Info($"[CreateForMerchant_CardType] {matchedRewards.Count} match.");
        }

        var cardModel = player.RunState.CreateCard(player.PlayerRng.Shops.NextItem(itemList)!, player);
        RollForUpgrade(player, cardModel, -999999999m);
        __result = new CardCreationResult(cardModel);

        return false;
    }

    [HarmonyPatch(nameof(CardFactory.CreateForMerchant))]
    [HarmonyPatch("CreateForMerchant", typeof(Player), typeof(IEnumerable<CardModel>), typeof(CardRarity))]
    [HarmonyPrefix]
    public static bool CreateForMerchant_CardRarity(ref CardCreationResult __result, Player player,
        IEnumerable<CardModel> options, CardRarity rarity)
    {
        if (!RewardPool.HasAny()) return true;

        options = Hook.ModifyMerchantCardPool(player.RunState, player, options);
        options = options.Where(c => c.Rarity != CardRarity.Basic);
        options = FilterForPlayerCount(player.RunState, options);
        var source = options.ToArray();
        var modifiedRarity = Hook.ModifyMerchantCardRarity(player.RunState, player, rarity);
        var items = source.Where(c => c.Rarity == modifiedRarity);
        
        var itemList = items.ToList();
        var matchedRewards = RewardPool.ExtractAllMatches(itemList).ToList();
        if (matchedRewards.Count > 0)
        {
            itemList = matchedRewards;
            McpMod.Logger.Info($"[CreateForMerchant_CardRarity] {matchedRewards.Count} match.");
        }

        var cardModel = player.RunState.CreateCard(player.PlayerRng.Shops.NextItem(itemList)!, player);
        RollForUpgrade(player, cardModel, -999999999m);
        __result = new CardCreationResult(cardModel);
        return false;
    }

    private static void RollForUpgrade(Player player, CardModel card, decimal baseChance)
    {
        RollForUpgrade(player, card, baseChance, player.PlayerRng.Rewards);
    }

    private static void RollForUpgrade(Player player, CardModel card, decimal baseChance, Rng rng)
    {
        var num = (decimal)rng.NextFloat();
        if (card.IsUpgradable)
        {
            var originalOdds = baseChance;
            if (card.Rarity != CardRarity.Rare)
            {
                var currentActIndex = player.RunState.CurrentActIndex;
                originalOdds += currentActIndex * UpgradedCardOddScaling;
            }

            originalOdds = Hook.ModifyCardRewardUpgradeOdds(player.RunState, player, card, originalOdds);
            if (num <= originalOdds) CardCmd.Upgrade(card);
        }
    }
}

// bugfix
[HarmonyPatch(typeof(EventSynchronizer))]
public class EventSynchronizerPatch
{
    [HarmonyPatch(nameof(EventSynchronizer.BeginEvent))]
    [HarmonyPrefix]
    public static void BeginEvent_Prefix(EventModel canonicalEvent, bool isPrefinished = false,
        Action<EventModel>? debugOnStart = null)
    {
        McpMod.Logger.Info("Beginning event: clear Reward pool");
        RewardPool.Clear();
    }
}