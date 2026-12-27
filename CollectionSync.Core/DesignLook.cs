namespace CollectionSync.Core;

/// <summary>
/// The parts of a Glamourer design or character state the switcher compares. For a design these are
/// only the fields it applies; for a character they're everything it currently has.
/// </summary>
public sealed record DesignLook(
    IReadOnlyDictionary<string, int> Customizations,
    IReadOnlyDictionary<string, ulong> ItemIds)
{
    private static readonly HashSet<string> AlwaysIgnoredCustomizations = new(StringComparer.OrdinalIgnoreCase)
    {
        "Wetness",
        "Race",     // Implied by Clan; Glamourer stores Apply=true on Clan, not Race.
        "BodyType", // Glamourer applies it on every design, outfits included, so it says nothing about the look.
    };

    private static readonly HashSet<string> HairAndMakeup = new(StringComparer.OrdinalIgnoreCase)
    {
        "Hairstyle",
        "Highlights",
        "HairColor",
        "HighlightsColor",
        "FacePaint",
        "FacePaintReversed",
        "FacePaintColor",
        "Lipstick",
        "LipColor",
    };

    public int? Clan   => Customizations.TryGetValue("Clan", out var clan) ? clan : null;
    public int? Gender => Customizations.TryGetValue("Gender", out var gender) ? gender : null;

    /// <summary>Whether a design is matched by its gear, because it applies no customization that counts.</summary>
    public bool IsMatchedByGear(bool ignoreHairAndMakeup)
        => !ComparedCustomizations(ignoreHairAndMakeup).Any();

    /// <summary>
    /// Whether this design's applied fields all have the same value in <paramref name="other"/>, which is
    /// a character's current state, or another design to ask whether applying it would match this one.
    /// Gear only counts when the design applies no customization that does.
    /// </summary>
    public bool Matches(DesignLook other, bool ignoreHairAndMakeup)
    {
        if (IsMatchedByGear(ignoreHairAndMakeup))
            return ItemIds.Count > 0 && AllIn(ItemIds, other.ItemIds);

        return AllIn(ComparedCustomizations(ignoreHairAndMakeup), other.Customizations);
    }

    private IEnumerable<KeyValuePair<string, int>> ComparedCustomizations(bool ignoreHairAndMakeup)
        => Customizations.Where(c =>
            !AlwaysIgnoredCustomizations.Contains(c.Key)
            && !(ignoreHairAndMakeup && HairAndMakeup.Contains(c.Key)));

    private static bool AllIn<T>(IEnumerable<KeyValuePair<string, T>> expected, IReadOnlyDictionary<string, T> actual)
        where T : struct, IEquatable<T>
        => expected.All(e => actual.TryGetValue(e.Key, out var value) && value.Equals(e.Value));
}
