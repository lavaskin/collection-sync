namespace CollectionSync.Core;

public readonly record struct DesignRule(bool Enabled, Guid DesignId, Guid CollectionId)
{
    /// <summary>Whether the switcher uses this rule: it's on, and has both a design and a collection.</summary>
    public bool IsActive => Enabled && DesignId != Guid.Empty && CollectionId != Guid.Empty;
}

public readonly record struct RaceRule(bool Enabled, RaceMatchTarget RaceTarget, GenderFilter Gender, Guid CollectionId);

/// <summary>The Auto-Switcher's settings that decide which collection a look leads to.</summary>
public sealed record SwitcherRules(
    IReadOnlyList<DesignRule> DesignRules,
    IReadOnlyList<RaceRule> RaceRules,
    Guid FallbackCollectionId,
    bool IgnoreHairAndMakeup)
{
    /// <summary>
    /// The index of the first active design rule matching <paramref name="look"/>, or null.
    /// <paramref name="getDesign"/> gives a design's look, or null when it can't be read.
    /// </summary>
    public int? FindDesignRule(DesignLook look, Func<Guid, DesignLook?> getDesign)
    {
        for (var i = 0; i < DesignRules.Count; i++)
        {
            if (DesignRules[i].IsActive && getDesign(DesignRules[i].DesignId)?.Matches(look, IgnoreHairAndMakeup) == true)
                return i;
        }

        return null;
    }

    /// <summary>
    /// The collection used when no design rule matches: the first matching race rule's (with its index),
    /// otherwise the fallback's, which is empty when none is set.
    /// </summary>
    public (int? RaceRuleIndex, Guid CollectionId) FindWithoutDesignRule(int? clan, int? gender)
        => FindRaceRule(clan, gender) is { } index
            ? (index, RaceRules[index].CollectionId)
            : (null, FallbackCollectionId);

    private int? FindRaceRule(int? clan, int? gender)
    {
        if (clan is null)
            return null;

        for (var i = 0; i < RaceRules.Count; i++)
        {
            var rule = RaceRules[i];
            if (rule.Enabled
                && rule.CollectionId != Guid.Empty
                && rule.RaceTarget.MatchesClan(clan.Value)
                && rule.Gender.MatchesGender(gender))
                return i;
        }

        return null;
    }

    public bool HasSameValues(SwitcherRules? other)
        => other is not null
            && FallbackCollectionId == other.FallbackCollectionId
            && IgnoreHairAndMakeup == other.IgnoreHairAndMakeup
            && DesignRules.SequenceEqual(other.DesignRules)
            && RaceRules.SequenceEqual(other.RaceRules);
}
