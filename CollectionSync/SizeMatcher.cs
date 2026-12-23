using System.Text.RegularExpressions;
using Penumbra.Api.Enums;

namespace CollectionSync;

/// <summary>
/// Pure matching logic for mapping chest-size options (e.g. Large -> Medium) across Penumbra mod groups.
/// </summary>
public static partial class SizeMatcher
{
    private static readonly string[] NonChestGroupKeywords =
    [
        "bottom", "butt", "bumbum", "cheek", "leg", "legs", "pant", "pants", "trouser",
        "short", "shorts", "skirt", "panty", "panties", "thong", "underwear", "hip", "hips",
        "thigh", "shoe", "shoes", "boot", "boots", "heel", "heels", "feet", "foot",
        "glove", "gloves", "hand", "hands", "nail", "nails", "sock", "socks", "stocking",
        "tights", "pantyhose", "sleeve", "sleeves", "armlet", "choker", "collar", "earring",
        "hat", "hair", "tail", "pube", "penis", "bulge", "waist",
    ];

    private static readonly string[] ExplicitChestKeywords =
    [
        "chest", "boob", "bober", "bust", "breast", "top", "dress", "bodysuit", "bra",
        "shirt", "sweater", "hoodie", "jacket", "coat", "shawl", "cloak", "casaque",
        "corset", "bikini",
    ];

    private static readonly HashSet<string> NoneOptionNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "-none-", "--", "---", "off", "nothing", "not install", "do not install",
        "don't install", "disabled", "disable", "empty",
    };

    [GeneratedRegex(@"\b(?:xs|s|m)\s*/\s*(?:m|l)(?:\s*/\s*(?:l|xl))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex CombinedSizeRegex();

    [GeneratedRegex(@"\blarge\b", RegexOptions.IgnoreCase)]
    private static partial Regex LargeWordRegex();

    [GeneratedRegex(@"\blrg\b", RegexOptions.IgnoreCase)]
    private static partial Regex LrgWordRegex();

    [GeneratedRegex(@"\blg\b", RegexOptions.IgnoreCase)]
    private static partial Regex LgWordRegex();

    [GeneratedRegex(@"(?<![a-z0-9])l(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex SingleLRegex();

    [GeneratedRegex(@"\bmedium\b", RegexOptions.IgnoreCase)]
    private static partial Regex MediumWordRegex();

    [GeneratedRegex(@"\bmed\b", RegexOptions.IgnoreCase)]
    private static partial Regex MedWordRegex();

    [GeneratedRegex(@"\bmd\b", RegexOptions.IgnoreCase)]
    private static partial Regex MdWordRegex();

    [GeneratedRegex(@"(?<![a-z0-9])m(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex SingleMRegex();

    [GeneratedRegex(@"\b(?:medium|med)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MediumOrMedWordRegex();

    [GeneratedRegex(@"\b(?:small|sm)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SmallOrSmWordRegex();

    [GeneratedRegex(@"(?:\blarge\b|\blrg\b|\blg\b|(?<![a-z0-9])l(?![a-z0-9]))", RegexOptions.IgnoreCase)]
    private static partial Regex AnyLargeTokenRegex();

    [GeneratedRegex(@"(?:\bmedium\b|\bmed\b|\bmd\b|(?<![a-z0-9])m(?![a-z0-9]))", RegexOptions.IgnoreCase)]
    private static partial Regex AnyMediumTokenRegex();

    [GeneratedRegex(@"\blarge\b|\brue\s*[-|_ ]*\s*l\b", RegexOptions.IgnoreCase)]
    private static partial Regex SuspiciousLargeRegex();

    [GeneratedRegex(@"\bbot\b", RegexOptions.IgnoreCase)]
    private static partial Regex BotWordRegex();

    public static string Clean(string text)
        => text.Replace("\0", string.Empty).Trim();

    public static bool IsNonChestGroup(string groupName)
    {
        var gl = Clean(groupName).ToLowerInvariant();
        var hasNonChest = NonChestGroupKeywords.Any(gl.Contains) || BotWordRegex().IsMatch(gl);
        var hasExplicitChest = ExplicitChestKeywords.Any(gl.Contains);
        return hasNonChest && !hasExplicitChest;
    }

    public static bool IsNoneOption(string optName)
        => NoneOptionNames.Contains(Clean(optName));

    public static string? FindNoneOption(IReadOnlyList<string> options)
        => options.FirstOrDefault(IsNoneOption);

    private static (Regex Pattern, string[] Replacements)[] GetSubstitutions(ChestSizeMode mode)
        => mode switch
        {
            ChestSizeMode.LargeToMedium =>
            [
                (LargeWordRegex(), ["medium", "med", "m"]),
                (LrgWordRegex(),   ["med", "medium", "m"]),
                (LgWordRegex(),    ["md", "med", "m"]),
                (SingleLRegex(),   ["m", "medium", "med"]),
            ],
            ChestSizeMode.MediumToLarge =>
            [
                (MediumWordRegex(), ["large", "lrg", "l"]),
                (MedWordRegex(),    ["large", "lrg", "l"]),
                (MdWordRegex(),     ["lg", "large", "l"]),
                (SingleMRegex(),    ["l", "large", "lrg"]),
            ],
            ChestSizeMode.LargeToSmall =>
            [
                (LargeWordRegex(), ["small", "sm", "s"]),
                (LrgWordRegex(),   ["sm", "small", "s"]),
                (LgWordRegex(),    ["sm", "small", "s"]),
                (SingleLRegex(),   ["s", "small", "sm"]),
            ],
            _ => [],
        };

    public static string? FindSizeEquivalent(string selectedOpt, IReadOnlyList<string> allOpts, ChestSizeMode mode)
    {
        if (mode is ChestSizeMode.MirrorOnly)
            return null;

        var cleanedSel = Clean(selectedOpt);
        if (cleanedSel.Length == 0 || CombinedSizeRegex().IsMatch(cleanedSel))
            return null;

        var byNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var opt in allOpts)
        {
            var norm = Clean(opt);
            byNorm.TryAdd(norm, opt);
        }

        // Pass 1: exact token substitution preserving all surrounding qualifiers
        foreach (var (pattern, replacements) in GetSubstitutions(mode))
        {
            if (!pattern.IsMatch(cleanedSel))
                continue;

            foreach (var repl in replacements)
            {
                var cand = pattern.Replace(cleanedSel, repl);
                if (byNorm.TryGetValue(cand, out var matched) && matched != selectedOpt)
                    return matched;
            }
        }

        // Pass 2: compound options (e.g. "Large & Omoi" -> "Medium & Sayonara")
        var (sourceWordRe, targetWordRe) = mode switch
        {
            ChestSizeMode.LargeToMedium => (LargeWordRegex(), MediumOrMedWordRegex()),
            ChestSizeMode.MediumToLarge => (MediumOrMedWordRegex(), LargeWordRegex()),
            ChestSizeMode.LargeToSmall  => (LargeWordRegex(), SmallOrSmWordRegex()),
            _                           => (null, null),
        };

        if (sourceWordRe is not null && targetWordRe is not null && sourceWordRe.IsMatch(cleanedSel))
        {
            string[] qualifierWords = ["rue", "yab", "bibo", "yiggle", "buff"];
            var presentQualifiers = qualifierWords
                .Where(q => Regex.IsMatch(cleanedSel, $@"\b{q}\b", RegexOptions.IgnoreCase))
                .ToList();

            var candidates = new List<string>();
            foreach (var opt in allOpts)
            {
                var co = Clean(opt);
                if (opt == selectedOpt || CombinedSizeRegex().IsMatch(co))
                    continue;
                if (!targetWordRe.IsMatch(co))
                    continue;
                if (!presentQualifiers.All(q => Regex.IsMatch(co, $@"\b{q}\b", RegexOptions.IgnoreCase)))
                    continue;
                if (!presentQualifiers.Contains("buff") && Regex.IsMatch(co, @"\bbuff\b", RegexOptions.IgnoreCase))
                    continue;
                if (!presentQualifiers.Contains("yiggle") && Regex.IsMatch(co, @"\byiggle\b", RegexOptions.IgnoreCase))
                    continue;
                candidates.Add(opt);
            }

            if (candidates.Count == 1)
                return candidates[0];
        }

        return null;
    }

    public static string? FindSiblingTargetGroup(string groupName, IEnumerable<string> allGroupNames, ChestSizeMode mode)
    {
        if (mode is ChestSizeMode.MirrorOnly)
            return null;

        var cleaned = Clean(groupName);
        if (cleaned.Length == 0 || IsNonChestGroup(cleaned))
            return null;

        var byNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in allGroupNames)
            byNorm.TryAdd(Clean(g), g);

        foreach (var (pattern, replacements) in GetSubstitutions(mode))
        {
            if (!pattern.IsMatch(cleaned))
                continue;

            foreach (var repl in replacements)
            {
                var cand = pattern.Replace(cleaned, repl);
                if (byNorm.TryGetValue(cand, out var matched) && matched != groupName)
                    return matched;
            }
        }

        return null;
    }

    public static bool HasSourceSizeToken(IReadOnlyList<string> options, ChestSizeMode mode)
    {
        var re = mode switch
        {
            ChestSizeMode.LargeToMedium or ChestSizeMode.LargeToSmall => AnyLargeTokenRegex(),
            ChestSizeMode.MediumToLarge                               => AnyMediumTokenRegex(),
            _                                                         => null,
        };
        return re is not null && options.Any(o => re.IsMatch(Clean(o)));
    }

    public static bool LooksLikeUnmatchedSourceChest(string selectedOpt, ChestSizeMode mode)
    {
        if (mode is not (ChestSizeMode.LargeToMedium or ChestSizeMode.LargeToSmall))
            return false;
        var c = Clean(selectedOpt);
        return c.Length > 0 && !CombinedSizeRegex().IsMatch(c) && SuspiciousLargeRegex().IsMatch(c);
    }

    /// <summary>
    /// Computes which option groups need chest-size remapping for a mod given its available groups and source selections.
    /// </summary>
    public static (Dictionary<string, List<string>> SizeOverrides, List<string> Warnings) ComputeSizeOverrides(
        string modDir,
        IReadOnlyDictionary<string, (string[] Options, GroupType Type)> availableGroups,
        IReadOnlyDictionary<string, List<string>> sourceSettings,
        ChestSizeMode mode,
        bool sourceEnabled)
    {
        var overrides = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var warnings = new List<string>();
        if (mode is ChestSizeMode.MirrorOnly)
            return (overrides, warnings);

        var handledSiblingGroups = new HashSet<string>(StringComparer.Ordinal);
        var allGroupNames = availableGroups.Keys.ToList();

        // 1. Check sibling groups (e.g. group "Rue L" + group "Rue M")
        foreach (var (groupName, (options, groupType)) in availableGroups)
        {
            if (handledSiblingGroups.Contains(groupName))
                continue;

            var siblingName = FindSiblingTargetGroup(groupName, allGroupNames, mode);
            if (siblingName is null || !availableGroups.TryGetValue(siblingName, out var siblingInfo))
                continue;

            var srcPrimary = sourceSettings.TryGetValue(groupName, out var p) ? p : [];
            var srcSibling = sourceSettings.TryGetValue(siblingName, out var s) ? s : [];
            var primaryActive = srcPrimary.Where(o => !IsNoneOption(o)).ToList();
            var siblingActive = srcSibling.Where(o => !IsNoneOption(o)).ToList();

            if (primaryActive.Count > 0 && siblingActive.Count == 0)
            {
                var noneOpt = FindNoneOption(options);
                if (groupType is GroupType.Single && noneOpt is null)
                {
                    warnings.Add($"{modDir} :: sibling groups '{groupName}'/'{siblingName}' (no None option in '{groupName}')");
                    continue;
                }

                var sibByNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var o in siblingInfo.Options)
                    sibByNorm.TryAdd(Clean(o), o);

                var mapped = new List<string>();
                foreach (var act in primaryActive)
                {
                    if (sibByNorm.TryGetValue(Clean(act), out var matched))
                        mapped.Add(matched);
                }

                if (mapped.Count > 0)
                {
                    overrides[groupName] = groupType is GroupType.Single && noneOpt is not null ? [noneOpt] : [];
                    overrides[siblingName] = mapped;
                    handledSiblingGroups.Add(groupName);
                    handledSiblingGroups.Add(siblingName);
                }
            }
        }

        // 2. Check within-group options (e.g. "Rue L" -> "Rue M", "Yiggle - Large" -> "Yiggle - Medium")
        foreach (var (groupName, (options, _)) in availableGroups)
        {
            if (handledSiblingGroups.Contains(groupName) || options.Length == 0 || IsNonChestGroup(groupName))
                continue;

            if (!sourceSettings.TryGetValue(groupName, out var srcSelected) || srcSelected.Count == 0)
                continue;

            var newSelected = new List<string>(srcSelected.Count);
            var changed = false;

            foreach (var opt in srcSelected)
            {
                var equiv = FindSizeEquivalent(opt, options, mode);
                if (equiv is not null)
                {
                    newSelected.Add(equiv);
                    changed = true;
                }
                else
                {
                    newSelected.Add(opt);
                    if (sourceEnabled && LooksLikeUnmatchedSourceChest(opt, mode))
                        warnings.Add($"{modDir} :: '{groupName}' has '{Clean(opt)}' with no automatic target-size match");
                }
            }

            if (changed)
                overrides[groupName] = newSelected;
        }

        return (overrides, warnings);
    }
}
