using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;

namespace McpMod.FuturePredictor;

/// <summary>
/// 预测当前幕（第2幕、第3幕）的先古之民身份，以及他们的3个选项。
/// 算法完全复制源码逻辑，使用与游戏相同的 RNG 种子公式：
///   eventRng = new Rng((uint)(RunState.Rng.Seed + Owner.NetId + GetDeterministicHashCode(Id.Entry)))
///
/// 重要：预测是基于调用时的玩家状态（牌库、遗物等），
///       而先古选项生成发生在到达先古房间时。若牌库/遗物在此期间变化，
///       条件性选项（如 ArchaicTooth、PaelsClaw 等）的有无可能与实际不同。
///       但 RNG 种子和消耗序列是确定性的。
/// </summary>
public static class AncientPredictor
{
    // ------------------------------------------------------------------
    // 缓存
    // ------------------------------------------------------------------
    private record CacheKey(uint RunSeed, ulong NetId, int ActIndex);
    private static readonly Dictionary<CacheKey, object> _cache = new();

    // ------------------------------------------------------------------
    // 公开入口
    // ------------------------------------------------------------------

    /// <summary>
    /// 预测玩家 Acts[actIndex] 中的先古之民及其选项。
    /// actIndex：1 = 第2幕, 2 = 第3幕
    /// </summary>
    public static object PredictAncientForAct(Player player, int actIndex)
    {
        try
        {
            var runState = player.RunState;
            if (actIndex < 0 || actIndex >= runState.Acts.Count)
                return new { status = "error", message = $"Act index {actIndex} out of range" };

            var key = new CacheKey(runState.Rng.Seed, player.NetId, actIndex);
            if (_cache.TryGetValue(key, out var cached))
                return cached;

            var act = runState.Acts[actIndex];
            var ancient = act.Ancient;
            var result = BuildResult(player, ancient, actIndex);
            _cache[key] = result;
            return result;
        }
        catch (Exception ex)
        {
            return new { status = "error", message = $"Failed to predict ancient: {ex.Message}" };
        }
    }

    /// <summary>
    /// 批量预测所有幕的先古之民（跳过第0幕/Neow，从 actIndex=1 开始）
    /// </summary>
    public static object PredictAllAncients(Player player)
    {
        try
        {
            var runState = player.RunState;
            var results = new List<object>();
            for (int i = 1; i < runState.Acts.Count; i++)
            {
                var act = runState.Acts[i];
                var ancient = act.Ancient;
                results.Add(new
                {
                    actIndex = i,
                    actId = act.Id.ToString(),
                    ancient = BuildResult(player, ancient, i)
                });
            }
            return new { status = "ok", acts = results };
        }
        catch (Exception ex)
        {
            return new { status = "error", message = $"Failed to predict ancients: {ex.Message}" };
        }
    }

    // ------------------------------------------------------------------
    // 核心：构建先古及其选项预测结果
    // ------------------------------------------------------------------
    private static object BuildResult(Player player, AncientEventModel ancient, int actIndex)
    {
        var rng = BuildAncientRng(player, ancient);
        var options = SimulateOptions(player, ancient, rng, actIndex);
        return new
        {
            status = "ok",
            ancientId = ancient.Id.ToString(),
            ancientType = ancient.GetType().Name,
            options
        };
    }

    /// <summary>
    /// 复原先古 RNG：
    ///   new Rng((uint)(RunState.Rng.Seed + NetId + (ulong)GetDeterministicHashCode(Id.Entry)))
    /// AncientEventModel 的 IsShared 为 false（均未 override），所以加上 NetId。
    /// </summary>
    private static Rng BuildAncientRng(Player player, AncientEventModel ancient)
    {
        var runSeed = player.RunState.Rng.Seed;
        var netId = player.NetId;
        var entryHash = (ulong)(uint)StringHelper.GetDeterministicHashCode(ancient.Id.Entry);
        var seed = (uint)(runSeed + netId + entryHash);
        return new Rng(seed);
    }

    // ------------------------------------------------------------------
    // 逐先古模拟 GenerateInitialOptions 逻辑
    // ------------------------------------------------------------------
    private static List<object> SimulateOptions(Player player, AncientEventModel ancient, Rng rng, int actIndex)
    {
        return ancient switch
        {
            Orobas    => SimulateOrobas(player, rng),
            Pael      => SimulatePael(player, rng),
            Tezcatara => SimulateTezcatara(rng),
            Nonupeipe => SimulateNonupeipe(player, rng),
            Tanx      => SimulateTanx(player, rng),
            Vakuu     => SimulateVakuu(rng),
            Darv      => SimulateDarv(player, rng, actIndex),
            _         => new List<object> { new { note = $"No simulator for {ancient.GetType().Name}" } }
        };
    }

    // ======================== Orobas ========================
    // 源码 GenerateInitialOptions 顺序：
    //   1. rng.NextItem(otherChars)           — 选另一角色用于 SeaGlass
    //   2. rng.NextFloat()                    — 判断 PrismaticGem (< 0.3333333f)
    //   3. rng.NextItem(pool1, 4项)           — 从 3 基础 + 1 混合项 选 1
    //   4. rng.NextItem(OptionPool2, 3项)     — 选 pool2
    //   5. rng.NextItem(OptionPool3, 1~2项)   — 选 pool3（条件性）
    private static List<object> SimulateOrobas(Player player, Rng rng)
    {
        // 1. 选另一角色 (用于 SeaGlass)
        var otherChars = player.UnlockState.Characters
            .Where(c => c.Id != player.Character.Id)
            .ToList();
        var seaGlassChar = rng.NextItem(otherChars) ?? player.Character;

        // 2. PrismaticGem vs SeaGlass
        var pool1 = new List<string> { "ElectricShrymp", "GlassEye", "SandCastle" };
        string mixedItem;
        if (rng.NextFloat() < 0.3333333f)
            mixedItem = "PrismaticGem";
        else
            mixedItem = $"SeaGlass ({seaGlassChar.Id.Entry})";
        pool1.Add(mixedItem);

        // 3. 从 pool1(4项) 选 1
        var slot1 = rng.NextItem(pool1);

        // 4. Pool2: AlchemicalCoffer / Driftwood / RadiantPearl
        var pool2 = new List<string> { "AlchemicalCoffer", "Driftwood", "RadiantPearl" };
        var slot2 = rng.NextItem(pool2);

        // 5. Pool3: 条件性 TouchOfOrobas / ArchaicTooth
        // 源码用 TouchOfOrobas.SetupForPlayer 和 ArchaicTooth.SetupForPlayer
        // 这里使用源码中的实际检测逻辑
        var pool3 = BuildOrobasPool3(player);
        var slot3 = rng.NextItem(pool3);

        return 
        [
            RelicOptionDto(slot1!),
            RelicOptionDto(slot2!),
            RelicOptionDto(slot3!)
        ];
    }

    private static List<string> BuildOrobasPool3(Player player)
    {
        var pool3 = new List<string>();

        // TouchOfOrobas 条件：player.Relics 中有 Starter rarity 的遗物
        // 源码：TouchOfOrobas.SetupForPlayer → GetStarterRelic
        //       → Relics.FirstOrDefault(r => r.Rarity == Starter)
        var starterRelic = player.Relics.FirstOrDefault(r => r.Rarity == RelicRarity.Starter);
        if (starterRelic != null)
            pool3.Add($"TouchOfOrobas (transforms {starterRelic.Id.Entry})");

        // ArchaicTooth 条件：牌库中有 TranscendenceUpgrades 的 key 对应的卡
        // 源码：ArchaicTooth.SetupForPlayer → GetTranscendenceStarterCard
        //       → Deck.Cards.FirstOrDefault(c => TranscendenceUpgrades.ContainsKey(c.Id))
        // TranscendenceUpgrades keys: Bash, Neutralize, Unleash, FallingStar, Dualcast
        var transcendenceKeys = new HashSet<string> { "Bash", "Neutralize", "Unleash", "FallingStar", "Dualcast" };
        bool hasTranscendenceCard = player.Deck.Cards.Any(c => transcendenceKeys.Contains(c.Id.Entry));
        if (hasTranscendenceCard)
            pool3.Add("ArchaicTooth");

        if (pool3.Count == 0)
            pool3.Add("(locked - no valid options)");

        return pool3;
    }

    // ======================== Pael ========================
    // 源码 GenerateInitialOptions 顺序：
    //   1. rng.NextItem(OptionPool1, 3项)
    //   2. 构建 pool2: [PaelsWing] + 条件 PaelsClaw/PaelsTooth → AddRange(self) → + PaelsGrowth
    //      rng.NextItem(pool2)
    //   3. 构建 pool3: [PaelsEye, PaelsBlood] + 条件 PaelsLegion
    //      rng.NextItem(pool3)
    private static List<object> SimulatePael(Player player, Rng rng)
    {
        // Pool1
        var pool1 = new List<string> { "PaelsFlesh", "PaelsHorn", "PaelsTears" };
        var slot1 = rng.NextItem(pool1);

        // Pool2
        var pool2 = new List<string> { "PaelsWing" };
        var cards = player.Deck.Cards;
        bool hasGoopy = cards.Count(c => ModelDb.Enchantment<Goopy>().CanEnchant(c)) >= 3;
        bool hasRemovable5 = cards.Count(c => c.IsRemovable) >= 5;
        if (hasGoopy) pool2.Add("PaelsClaw");
        if (hasRemovable5) pool2.Add("PaelsTooth");
        // 源码：list.AddRange(list) — 把现有列表复制追加一遍，然后加 PaelsGrowth
        pool2.AddRange(pool2.ToList());
        pool2.Add("PaelsGrowth");
        var slot2 = rng.NextItem(pool2);

        // Pool3
        var pool3 = new List<string> { "PaelsEye", "PaelsBlood" };
        bool hasPet = player.HasEventPet();
        if (!hasPet) pool3.Add("PaelsLegion");
        var slot3 = rng.NextItem(pool3);

        return new List<object>
        {
            RelicOptionDto(slot1, new { pool = pool1 }),
            RelicOptionDto(slot2, new { pool = pool2, hasGoopy, hasRemovable5 }),
            RelicOptionDto(slot3, new { pool = pool3, hasPet })
        };
    }

    // ======================== Tezcatara ========================
    // 源码：rng.NextItem × 3 池，最简单
    private static List<object> SimulateTezcatara(Rng rng)
    {
        var pool1 = new List<string> { "NutritiousSoup", "VeryHotCocoa", "YummyCookie" };
        var pool2 = new List<string> { "BiiigHug", "Storybook", "SealOfGold", "ToastyMittens" };
        var pool3 = new List<string> { "GoldenCompass", "PumpkinCandle", "ToyBox" };
        return new List<object>
        {
            RelicOptionDto(rng.NextItem(pool1)),
            RelicOptionDto(rng.NextItem(pool2)),
            RelicOptionDto(rng.NextItem(pool3))
        };
    }

    // ======================== Nonupeipe ========================
    // 源码：基础池(9) + 条件 BeautifulBracelet → UnstableShuffle → Take(3)
    private static List<object> SimulateNonupeipe(Player player, Rng rng)
    {
        var pool = new List<string>
        {
            "BlessedAntler", "BrilliantScarf", "DelicateFrond",
            "DiamondDiadem", "FurCoat", "Glitter",
            "JewelryBox", "LoomingFruit", "SignetRing"
        };
        // 条件：Swift 附魔卡 >= 4
        int swiftCount = player.Deck.Cards.Count(c => ModelDb.Enchantment<Swift>().CanEnchant(c));
        bool canBracelet = swiftCount >= 4;
        if (canBracelet) pool.Add("BeautifulBracelet");

        pool.UnstableShuffle(rng);
        var chosen = pool.Take(3).ToList();

        return chosen.Select(r => RelicOptionDto(r, r == "BeautifulBracelet"
            ? (object)new { note = "apex unlock condition met (Swift x4)" }
            : null)).ToList();
    }

    // ======================== Tanx ========================
    // 源码：基础池(9) + 条件 TriBoomerang → UnstableShuffle → Take(3)
    private static List<object> SimulateTanx(Player player, Rng rng)
    {
        var pool = new List<string>
        {
            "Claws", "Crossbow", "IronClub", "MeatCleaver", "Sai",
            "SpikedGauntlets", "TanxsWhistle", "ThrowingAxe", "WarHammer"
        };
        // 条件：Instinct 附魔卡 >= 3
        int instinctCount = player.Deck.Cards.Count(c => ModelDb.Enchantment<Instinct>().CanEnchant(c));
        bool canApex = instinctCount >= 3;
        if (canApex) pool.Add("TriBoomerang");

        pool.UnstableShuffle(rng);
        var chosen = pool.Take(3).ToList();

        return chosen.Select(r => RelicOptionDto(r, r == "TriBoomerang"
            ? (object)new { note = "apex unlock condition met (Instinct x3)" }
            : null)).ToList();
    }

    // ======================== Vakuu ========================
    // 源码：3个池分别 UnstableShuffle → 取 [0]
    private static List<object> SimulateVakuu(Rng rng)
    {
        var pool1 = new List<string> { "BloodSoakedRose", "WhisperingEarring", "Fiddle" };
        var pool2 = new List<string> { "PreservedFog", "SereTalon", "DistinguishedCape" };
        var pool3 = new List<string> { "ChoicesParadox", "MusicBox", "LordsParasol", "JeweledMask" };

        pool1.UnstableShuffle(rng);
        pool2.UnstableShuffle(rng);
        pool3.UnstableShuffle(rng);

        return new List<object>
        {
            RelicOptionDto(pool1[0]),
            RelicOptionDto(pool2[0]),
            RelicOptionDto(pool3[0])
        };
    }

    // ======================== Darv ========================
    // 源码 _validRelicSets（静态，9组）：
    //   0: [Astrolabe]                   — always
    //   1: [BlackStar]                   — always
    //   2: [CallingBell]                 — always
    //   3: [EmptyCage]                   — always
    //   4: [PandorasBox]                 — filter: !Modifiers.Any(m => m.ClearsPlayerDeck)
    //   5: [RunicPyramid]                — always
    //   6: [SneckoEye]                   — always
    //   7: [Ectoplasm, Sozu]             — filter: CurrentActIndex == 1
    //   8: [PhilosophersStone, VelvetChoker] — filter: CurrentActIndex == 2
    //
    // GenerateInitialOptions 顺序：
    //   1. 对每个通过 filter 的 set: rng.NextItem(set.relics) → 收集到 list
    //   2. list.UnstableShuffle(rng)
    //   3. rng.NextBool() → 50% DustyTome
    //   4. 若 DustyTome: 取前2 + DustyTome; 否则取前3
    //
    // 【修复】使用 actIndex 代替 player.RunState.CurrentActIndex
    //         因为预测时玩家可能还没到那个幕
    private static List<object> SimulateDarv(Player player, Rng rng, int actIndex)
    {
        // 按源码 static Darv() 中 _validRelicSets 的顺序构建
        var allSets = new List<(Func<bool> filter, List<string> relics, string? note)>
        {
            (() => true, new List<string> { "Astrolabe" }, null),
            (() => true, new List<string> { "BlackStar" }, null),
            (() => true, new List<string> { "CallingBell" }, null),
            (() => true, new List<string> { "EmptyCage" }, null),
            (() => !player.RunState.Modifiers.Any(m => m.ClearsPlayerDeck),
                new List<string> { "PandorasBox" }, "requires no ClearsPlayerDeck modifier"),
            (() => true, new List<string> { "RunicPyramid" }, null),
            (() => true, new List<string> { "SneckoEye" }, null),
            // 【关键修复】使用传入的 actIndex 而非 player.RunState.CurrentActIndex
            (() => actIndex == 1, new List<string> { "Ectoplasm", "Sozu" }, "act2 only"),
            (() => actIndex == 2, new List<string> { "PhilosophersStone", "VelvetChoker" }, "act3 only"),
        };

        // 源码：(from rs in _validRelicSets where rs.filter(Owner) select ...).ToList()
        // 每个通过 filter 的 set，用 rng.NextItem 选一个遗物
        var pickedRelics = new List<string>();
        var debugInfo = new List<string>();
        foreach (var set in allSets)
        {
            if (set.filter())
            {
                var picked = rng.NextItem(set.relics)!;
                pickedRelics.Add(picked);
                debugInfo.Add(picked);
            }
        }

        // 打乱
        pickedRelics.UnstableShuffle(rng);

        // 50% DustyTome
        bool hasDustyTome = rng.NextBool();

        List<object> result;
        if (hasDustyTome)
        {
            result = pickedRelics.Take(2)
                .Select(r => RelicOptionDto(r))
                .ToList<object>();
            result.Add(RelicOptionDto("DustyTome", new { note = "DustyTome (50% branch)" }));
        }
        else
        {
            result = pickedRelics.Take(3)
                .Select(r => RelicOptionDto(r))
                .ToList<object>();
        }

        return result;
    }

    // ------------------------------------------------------------------
    // 工具方法
    // ------------------------------------------------------------------
    private static object RelicOptionDto(string relicName, object? extra = null)
    {
        // 查找遗物模型获取本地化名称
        var relic = ModelDb.AllRelics
            .FirstOrDefault(r => string.Equals(r.Id.Entry, relicName, StringComparison.OrdinalIgnoreCase));
        var localizedName = relic?.Title?.GetFormattedText() ?? relicName;

        return extra == null
            ? new { relic = relicName, name = localizedName }
            : new { relic = relicName, name = localizedName, extra };
    }

    /// <summary>
    /// 清除缓存（在进入新 run 或存档读取后调用）
    /// </summary>
    public static void ClearCache() => _cache.Clear();
}
