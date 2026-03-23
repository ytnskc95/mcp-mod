using MegaCrit.Sts2.Core.Models;

namespace McpMod.McpRewardInjector;

public static class RewardPool
{
    private static readonly HashSet<string> _pool = new();

    public static void Add(string cardTitle)
    {
        if (!string.IsNullOrEmpty(cardTitle))
            _pool.Add(cardTitle);
    }

    public static void Remove(string cardTitle)
    {
        _pool.Remove(cardTitle);
    }

    public static void Clear()
    {
        _pool.Clear();
    }

    public static IEnumerable<string> GetAll()
    {
        return _pool.ToList();
    }

    public static bool HasAny()
    {
        return _pool.Count > 0;
    }

    private static bool Matches(CardModel card)
    {
        var title = card.Title;
        return _pool.Any(p => title.Contains(p, StringComparison.OrdinalIgnoreCase));
    }

    public static CardModel? ExtractMatch(IEnumerable<CardModel> cards)
    {
        foreach (var card in cards)
            if (Matches(card))
            {
                _pool.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));
                return card;
            }

        return null;
    }

    public static IEnumerable<CardModel> ExtractAllMatches(IEnumerable<CardModel> cards)
    {
        var matchedCards = new List<CardModel>();

        foreach (var card in cards)
            if (Matches(card))
                matchedCards.Add(card);

        foreach (var card in matchedCards)
            _pool.RemoveWhere(p => card.Title.Contains(p, StringComparison.OrdinalIgnoreCase));

        return matchedCards;
    }
}