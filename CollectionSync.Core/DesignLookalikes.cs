namespace CollectionSync.Core;

/// <summary>The designs the switcher can't tell apart from a rule's own design.</summary>
/// <param name="DesignIds">The other designs that end up on the same rule as this rule's own design, in the order they were given.</param>
/// <param name="EarlierRuleWins">Whether this rule's own design ends up on a rule above this one.</param>
/// <param name="CaughtDesignIds">The other designs that end up on this rule although its own design is on a rule above, in the order they were given.</param>
/// <param name="MatchedByGear">Whether gear is what's compared, rather than the character's appearance.</param>
public sealed record RuleLookalikes(
    IReadOnlyList<Guid> DesignIds,
    bool EarlierRuleWins,
    IReadOnlyList<Guid> CaughtDesignIds,
    bool MatchedByGear);

public static class DesignLookalikes
{
    /// <summary>
    /// Finds, for each active design rule, the other designs it matches that should lead to a different
    /// collection, and end up on this rule or on the same one as its own design. Rules with none are left
    /// out of the result.
    /// </summary>
    /// <param name="designIds">Every design to check, in the order lookalikes are listed.</param>
    /// <param name="looks">The looks of the designs that could be read.</param>
    /// <param name="currentClan">The character's clan, for designs that don't change it (such as outfits).</param>
    /// <param name="currentGender">The character's gender, for designs that don't change it.</param>
    public static Dictionary<int, RuleLookalikes> Find(
        SwitcherRules rules,
        IReadOnlyList<Guid> designIds,
        IReadOnlyDictionary<Guid, DesignLook> looks,
        int? currentClan,
        int? currentGender)
    {
        var designs = new List<(Guid Id, DesignLook Look, int? UsedRule, Guid IntendedCollection)>();
        foreach (var id in designIds)
        {
            if (looks.TryGetValue(id, out var look))
                designs.Add((id, look, rules.FindDesignRule(look, GetLook), IntendedCollection(id, look)));
        }

        var found = new Dictionary<int, RuleLookalikes>();
        for (var i = 0; i < rules.DesignRules.Count; i++)
        {
            var rule = rules.DesignRules[i];
            if (!rule.IsActive || !looks.TryGetValue(rule.DesignId, out var ruleLook))
                continue;

            var usedRule = rules.FindDesignRule(ruleLook, GetLook);
            var matched = designs
                .Where(d => d.Id != rule.DesignId
                    && d.IntendedCollection != rule.CollectionId
                    && ruleLook.Matches(d.Look, rules.IgnoreHairAndMakeup))
                .ToList();
            // A design on any other rule has already been told apart by it.
            var lookalikes = matched.Where(d => d.UsedRule == usedRule).Select(d => d.Id).ToList();
            var caught     = matched.Where(d => d.UsedRule == i && usedRule != i).Select(d => d.Id).ToList();

            if (lookalikes.Count > 0 || caught.Count > 0)
                found[i] = new RuleLookalikes(lookalikes, usedRule < i, caught, ruleLook.IsMatchedByGear(rules.IgnoreHairAndMakeup));
        }

        return found;

        DesignLook? GetLook(Guid id)
            => looks.GetValueOrDefault(id);

        // Empty when nothing says which collection the design should use, which differs from any rule's.
        Guid IntendedCollection(Guid id, DesignLook look)
        {
            foreach (var rule in rules.DesignRules)
            {
                if (rule.IsActive && rule.DesignId == id)
                    return rule.CollectionId;
            }

            return rules.FindWithoutDesignRule(look.Clan ?? currentClan, look.Gender ?? currentGender).CollectionId;
        }
    }

    /// <summary>Joins names as "A", "A and B" or "A, B and C", and past three as "A, B, C and 2 more".</summary>
    public static string JoinNames(IReadOnlyList<string> names)
    {
        const int maxNames = 3;
        if (names.Count > maxNames)
            return $"{string.Join(", ", names.Take(maxNames))} and {names.Count - maxNames} more";

        return names.Count < 2
            ? string.Concat(names)
            : $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}";
    }
}
