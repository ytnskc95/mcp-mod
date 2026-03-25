using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace McpMod.FuturePredictor;

/// <summary>
/// 药水预测器 - 预测药水使用后会获得的卡牌
/// </summary>
public static class PotionPredictor
{
    // 缓存相关字段
    private static uint _colorlessSeed;
    private static int _colorlessCounter;
    private static object? _colorlessCache;

    private static uint _powerSeed;
    private static int _powerCounter;
    private static object? _powerCache;

    private static uint _skillSeed;
    private static int _skillCounter;
    private static object? _skillCache;

    private static uint _attackSeed;
    private static int _attackCounter;
    private static object? _attackCache;

    /// <summary>
    /// 预测Colorless药水会生成的3张卡牌
    /// </summary>
    public static object PredictColorlessPotion(Player player)
    {
        try
        {
            var currentSeed = player.RunState.Rng.CombatCardGeneration.Seed;
            var currentCounter = player.RunState.Rng.CombatCardGeneration.Counter;

            // 检查缓存
            if (currentSeed == _colorlessSeed && currentCounter == _colorlessCounter && _colorlessCache != null)
            {
                return _colorlessCache;
            }

            var colorlessCards = ModelDb.CardPool<ColorlessCardPool>()
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .ToList();

            // 克隆RNG - 使用相同的Seed和Counter创建新实例
            var rng = new Rng(currentSeed, currentCounter);

            // 使用克隆的RNG获取卡牌
            var predictedCards = CardFactory.GetDistinctForCombat(
                player,
                colorlessCards,
                3,
                rng
            ).ToList();

            var result = new
            {
                status = "ok",
                type = "ColorlessPotion",
                predictedCards = predictedCards.Select(c => new
                {
                    name = c.Title,
                    cardType = c.Type.ToString(),
                    rarity = c.Rarity.ToString(),
                    description = c.Description.GetRawText(),
                    energyCost = c.EnergyCost.Canonical,
                    isUpgraded = c.IsUpgraded,
                    upgradeLevel = c.CurrentUpgradeLevel
                }).ToList()
            };

            // 更新缓存
            _colorlessSeed = currentSeed;
            _colorlessCounter = currentCounter;
            _colorlessCache = result;

            return result;
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict colorless potion: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// 预测Power药水会生成的3张卡牌
    /// </summary>
    public static object PredictPowerPotion(Player player)
    {
        try
        {
            var currentSeed = player.RunState.Rng.CombatCardGeneration.Seed;
            var currentCounter = player.RunState.Rng.CombatCardGeneration.Counter;

            // 检查缓存
            if (currentSeed == _powerSeed && currentCounter == _powerCounter && _powerCache != null)
            {
                return _powerCache;
            }

            var powerCards = player.Character.CardPool
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(c => c.Type == CardType.Power)
                .ToList();

            // 克隆RNG - 使用相同的Seed和Counter创建新实例
            var rng = new Rng(currentSeed, currentCounter);

            // 使用克隆的RNG获取卡牌
            var predictedCards = CardFactory.GetDistinctForCombat(
                player,
                powerCards,
                3,
                rng
            ).ToList();

            var result = new
            {
                status = "ok",
                type = "PowerPotion",
                predictedCards = predictedCards.Select(c => new
                {
                    name = c.Title,
                    cardType = c.Type.ToString(),
                    rarity = c.Rarity.ToString(),
                    description = c.Description.GetRawText(),
                    energyCost = c.EnergyCost.Canonical,
                    isUpgraded = c.IsUpgraded,
                    upgradeLevel = c.CurrentUpgradeLevel
                }).ToList()
            };

            // 更新缓存
            _powerSeed = currentSeed;
            _powerCounter = currentCounter;
            _powerCache = result;

            return result;
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict power potion: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// 预测Skill药水会生成的3张卡牌
    /// </summary>
    public static object PredictSkillPotion(Player player)
    {
        try
        {
            var currentSeed = player.RunState.Rng.CombatCardGeneration.Seed;
            var currentCounter = player.RunState.Rng.CombatCardGeneration.Counter;

            // 检查缓存
            if (currentSeed == _skillSeed && currentCounter == _skillCounter && _skillCache != null)
            {
                return _skillCache;
            }

            var skillCards = player.Character.CardPool
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(c => c.Type == CardType.Skill)
                .ToList();

            // 克隆RNG - 使用相同的Seed和Counter创建新实例
            var rng = new Rng(currentSeed, currentCounter);

            // 使用克隆的RNG获取卡牌
            var predictedCards = CardFactory.GetDistinctForCombat(
                player,
                skillCards,
                3,
                rng
            ).ToList();

            var result = new
            {
                status = "ok",
                type = "SkillPotion",
                predictedCards = predictedCards.Select(c => new
                {
                    name = c.Title,
                    cardType = c.Type.ToString(),
                    rarity = c.Rarity.ToString(),
                    description = c.Description.GetRawText(),
                    energyCost = c.EnergyCost.Canonical,
                    isUpgraded = c.IsUpgraded,
                    upgradeLevel = c.CurrentUpgradeLevel
                }).ToList()
            };

            // 更新缓存
            _skillSeed = currentSeed;
            _skillCounter = currentCounter;
            _skillCache = result;

            return result;
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict skill potion: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// 预测Attack药水会生成的3张卡牌
    /// </summary>
    public static object PredictAttackPotion(Player player)
    {
        try
        {
            var currentSeed = player.RunState.Rng.CombatCardGeneration.Seed;
            var currentCounter = player.RunState.Rng.CombatCardGeneration.Counter;

            // 检查缓存
            if (currentSeed == _attackSeed && currentCounter == _attackCounter && _attackCache != null)
            {
                return _attackCache;
            }

            var attackCards = player.Character.CardPool
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(c => c.Type == CardType.Attack)
                .ToList();

            // 克隆RNG - 使用相同的Seed和Counter创建新实例
            var rng = new Rng(currentSeed, currentCounter);

            // 使用克隆的RNG获取卡牌
            var predictedCards = CardFactory.GetDistinctForCombat(
                player,
                attackCards,
                3,
                rng
            ).ToList();

            var result = new
            {
                status = "ok",
                type = "AttackPotion",
                predictedCards = predictedCards.Select(c => new
                {
                    name = c.Title,
                    cardType = c.Type.ToString(),
                    rarity = c.Rarity.ToString(),
                    description = c.Description.GetRawText(),
                    energyCost = c.EnergyCost.Canonical,
                    isUpgraded = c.IsUpgraded,
                    upgradeLevel = c.CurrentUpgradeLevel
                }).ToList()
            };

            // 更新缓存
            _attackSeed = currentSeed;
            _attackCounter = currentCounter;
            _attackCache = result;

            return result;
        }
        catch (Exception ex)
        {
            return new
            {
                status = "error",
                message = $"Failed to predict attack potion: {ex.Message}"
            };
        }
    }
}
