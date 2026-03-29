using MegaCrit.Sts2.Core.Entities.Players;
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
    /// 预测玩家当前 Acts[actIndex] 中的先古之民及其选项。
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
            var ancient = act.Ancient; // 已在游戏开始时确定
            var result = BuildResult(player, ancient);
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
                    ancient = BuildResult(player, ancient)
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
    private static object BuildResult(Player player, AncientEventModel ancient)
    {
        // 复原与游戏相同的先古专属 RNG（源码：EventModel.BeginEvent）
        var rng = BuildAncientRng(player, ancient);
        var options = SimulateOptions(player, ancient, rng);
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
    /// AncientEventModel 的 IsShared 为 false（均未 override）。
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
    private static List<object> SimulateOptions(Player player, AncientEventModel ancient, Rng rng)
    {
        return ancient switch
        {
            Orobas  => SimulateOrobas(player, rng),
            Pael    => SimulatePael(player, rng),
            Tezcatara => SimulateTezcatara(rng),
            Nonupeipe => SimulateNonupeipe(player, rng),
            Tanx    => SimulateTanx(player, rng),
            Vakuu   => SimulateVakuu(rng),
            Darv    => SimulateDarv(player, rng),
            _       => new List<object> { new { note = $"No simulator for {ancient.GetType().Name}" } }
        };
    }
    // ------------------------ Orobas ------------------------
    // Pool1: ElectricShrymp / GlassEye / SandCastle (各选1)
    // Pool2: AlchemicalCoffer / Driftwood / RadiantPearl (各选1)
    // Pool3: TouchOfOrobas? / ArchaicTooth? (条件，各1)
    // 特殊：30% 概率 PrismaticGem，否则 SeaGlass(另一角色)
    private static List<object> SimulateOrobas(Player player, Rng rng)
    {
        // 1. 选另一角色 (用于 SeaGlass)
        var otherChars = player.UnlockState.Characters
            .Where(c => c.Id != player.Character.Id)
            .ToList();
        var seaGlassChar = rng.NextItem(otherChars) ?? player.Character;
        // 2. Pool1 候选 + 30% PrismaticGem 或 SeaGlass
        var pool1 = new List<string> { "ElectricShrymp", "GlassEye", "SandCastle" };
        string mixedItem;
        if (rng.NextFloat() < 0.3333333f)
            mixedItem = "PrismaticGem";
        else
            mixedItem = $"SeaGlass ({seaGlassChar.Id.Entry})";
        pool1.Add(mixedItem);
        var slot1 = rng.NextItem(pool1);
        // 3. Pool2
        var pool2 = new List<string> { "AlchemicalCoffer", "Driftwood", "RadiantPearl" };
        var slot2 = rng.NextItem(pool2);
        // 4. Pool3 (条件)
        var pool3 = BuildOrobasPool3(player);
        var slot3 = rng.NextItem(pool3);
        return new List<object>
        {
            RelicOptionDto(slot1),
            RelicOptionDto(slot2),
            RelicOptionDto(slot3)
        };
    }
    private static List<string> BuildOrobasPool3(Player player)
    {
        var pool3 = new List<string>();
        // TouchOfOrobas: 需要有 Starter relic（总是满足）
        var starterRelic = player.Relics.FirstOrDefault(r => r.Rarity == RelicRarity.Starter);
        if (starterRelic != null)
            pool3.Add($"TouchOfOrobas (transforms {starterRelic.Id.Entry})");
        // ArchaicTooth: 需要牌库里有 Bash/Neutralize/Unleash/FallingStar/Dualcast
        var transcendenceCards = new HashSet<string> { "Bash", "Neutralize", "Unleash", "FallingStar", "Dualcast" };
        bool hasTranscendenceCard = player.Deck.Cards.Any(c => transcendenceCards.Contains(c.Id.Entry));
        if (hasTranscendenceCard)
            pool3.Add("ArchaicTooth");
        if (pool3.Count == 0)
            pool3.Add("(locked - no valid options)");
        return pool3;
    }
    // ------------------------ Pael ------------------------
    // Pool1: PaelsFlesh / PaelsHorn / PaelsTears
    // Pool2 扩展: PaelsWing (base) + PaelsClaw(条件) + PaelsTooth(条件) * 2 + PaelsGrowth
    // Pool3: PaelsEye / PaelsBlood + PaelsLegion(条件)
    private static List<object> SimulatePael(Player player, Rng rng)
    {
        // Pool1: 选1
        var pool1 = new List<string> { "PaelsFlesh", "PaelsHorn", "PaelsTears" };
        var slot1 = rng.NextItem(pool1);
        // Pool2 构建
        var pool2 = new List<string> { "PaelsWing" };
        var cards = player.Deck.Cards;
        bool hasGoopy = cards.Count(c => ModelDb.Enchantment<Goopy>().CanEnchant(c)) >= 3;
        bool hasRemovable5 = cards.Count(c => c.IsRemovable) >= 5;
        if (hasGoopy)    pool2.Add("PaelsClaw");
        if (hasRemovable5) pool2.Add("PaelsTooth");
        // 源码：list.AddRange(list) -- 把现有列表再追加一遍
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
    // ------------------------ Tezcatara ------------------------
    // Pool1(3): NutritiousSoup / VeryHotCocoa / YummyCookie
    // Pool2(4): BiiigHug / Storybook / SealOfGold / ToastyMittens
    // Pool3(3): GoldenCompass / PumpkinCandle / ToyBox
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
    // ------------------------ Nonupeipe ------------------------
    // 基础池(9) + 条件 BeautifulBracelet(>=4 Swift附魔)
    // 打乱，取前3
    private static List<object> SimulateNonupeipe(Player player, Rng rng)
    {
        var pool = new List<string>
        {
            "BlessedAntler","BrilliantScarf","DelicateFrond",
            "DiamondDiadem","FurCoat","Glitter",
            "JewelryBox","LoomingFruit","SignetRing"
        };
        int swiftCount = player.Deck.Cards.Count(c => ModelDb.Enchantment<Swift>().CanEnchant(c));
        bool canBracelet = swiftCount >= 4;
        if (canBracelet) pool.Add("BeautifulBracelet");
        pool.UnstableShuffle(rng);
        var chosen = pool.Take(3).ToList();
        return chosen.Select(r => RelicOptionDto(r, r == "BeautifulBracelet"
            ? (object)new { note = "apex unlock condition met (Swift x4)" }
            : null)).ToList();
    }
    // ------------------------ Tanx ------------------------
    // 基础池(9) + 条件 TriBoomerang(>=3 Instinct附魔)
    // 打乱，取前3
    private static List<object> SimulateTanx(Player player, Rng rng)
    {
        var pool = new List<string>
        {
            "Claws","Crossbow","IronClub","MeatCleaver","Sai",
            "SpikedGauntlets","TanxsWhistle","ThrowingAxe","WarHammer"
        };
        int instinctCount = player.Deck.Cards.Count(c => ModelDb.Enchantment<Instinct>().CanEnchant(c));
        bool canApex = instinctCount >= 3;
        if (canApex) pool.Add("TriBoomerang");
        pool.UnstableShuffle(rng);
        var chosen = pool.Take(3).ToList();
        return chosen.Select(r => RelicOptionDto(r, r == "TriBoomerang"
            ? (object)new { note = "apex unlock condition met (Instinct x3)" }
            : null)).ToList();
    }
    // ------------------------ Vakuu ------------------------
    // Pool1(3): BloodSoakedRose / WhisperingEarring / Fiddle → 打乱取第1
    // Pool2(3): PreservedFog / SereTalon / DistinguishedCape → 打乱取第1
    // Pool3(4): ChoicesParadox / MusicBox / LordsParasol / JeweledMask → 打乱取第1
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
    // ------------------------ Darv ------------------------
    // 9 个 ValidRelicSet（有些有 filter），满足条件的各取1，打乱
    // 50%：取前2 + DustyTome；50%：取前3
    private static List<object> SimulateDarv(Player player, Rng rng)
    {
        // 复现 Darv._validRelicSets 过滤逻辑
        var eligibleSets = new List<(List<string> relics, string? note)>
        {
            (new List<string>{"Astrolabe"}, null),
            (new List<string>{"BlackStar"}, null),
            (new List<string>{"CallingBell"}, null),
            (new List<string>{"EmptyCage"}, null),
        };
        // PandorasBox: 需要 modifier 不 ClearsPlayerDeck
        bool noClearDeck = !player.RunState.Modifiers.Any(m => m.ClearsPlayerDeck);
        if (noClearDeck)
            eligibleSets.Add((new List<string> { "PandorasBox" }, null));
        eligibleSets.Add((new List<string> { "RunicPyramid" }, null));
        eligibleSets.Add((new List<string> { "SneckoEye" }, null));
        // Act1(idx=1): Ectoplasm / Sozu
        if (player.RunState.CurrentActIndex == 1)
            eligibleSets.Add((new List<string> { "Ectoplasm", "Sozu" }, "act2 only"));
        // Act2(idx=2): PhilosophersStone / VelvetChoker
        if (player.RunState.CurrentActIndex == 2)
            eligibleSets.Add((new List<string> { "PhilosophersStone", "VelvetChoker" }, "act3 only"));
        // 每个 set 用 rng 选1个
        var pickedOptions = eligibleSets
            .Select(s => rng.NextItem(s.relics)!)
            .ToList();
        // 打乱
        pickedOptions.UnstableShuffle(rng);
        // 50% DustyTome 出现
        bool hasDustyTome = rng.NextBool();
        List<object> result;
        if (hasDustyTome)
        {
            result = pickedOptions.Take(2)
                .Select(r => RelicOptionDto(r))
                .ToList<object>();
            result.Add(RelicOptionDto("DustyTome", new { note = "DustyTome from 50% branch" }));
        }
        else
        {
            result = pickedOptions.Take(3)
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
        return extra == null
            ? new { relic = relicName }
            : new { relic = relicName, extra };
    }
    /// <summary>
    /// 清除缓存（在进入新 run 或存档读取后调用）
    /// </summary>
    public static void ClearCache() => _cache.Clear();
}
