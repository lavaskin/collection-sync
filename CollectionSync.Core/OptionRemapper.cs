using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace CollectionSync.Core;

public readonly record struct ModGroupDefinition(string[] Options, bool IsSingle);

public readonly record struct RemapWarning(string ModDir, string GroupName, string Message);

public readonly record struct RemapResult(
    Dictionary<string, List<string>> Overrides,
    List<RemapWarning> Warnings);

public static partial class OptionRemapper
{
    private static readonly HashSet<string> NoneOptionNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "-none-", "--", "---", "off", "nothing", "not install", "do not install",
        "don't install", "disabled", "disable", "empty",
    };

    private static readonly ConcurrentDictionary<string, Regex> TokenRegexCache = new(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\b(?:xs|s|m)\s*/\s*(?:m|l)(?:\s*/\s*(?:l|xl))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex CombinedSizeRegex();

    public static string Clean(string text)
        => text.Replace("\0", string.Empty).Trim();

    public static bool IsNoneOption(string optName)
        => NoneOptionNames.Contains(Clean(optName));

    public static string? FindNoneOption(IReadOnlyList<string> options)
        => options.FirstOrDefault(IsNoneOption);

    public static Regex GetTokenRegex(string rawToken)
    {
        var token = Clean(rawToken);
        return TokenRegexCache.GetOrAdd(token, static t =>
        {
            var escaped = Regex.Escape(t);
            return new Regex($@"(?<![a-zA-Z0-9]){escaped}(?![a-zA-Z0-9])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        });
    }

    public static bool GroupMatchesRule(string groupName, RemapRule rule)
    {
        var gl = Clean(groupName).ToLowerInvariant();
        if (gl.Length == 0)
            return false;

        if (rule.GroupIncludeKeywords.Count > 0 && !MatchesAnyKeyword(gl, rule.GroupIncludeKeywords))
            return false;

        if (rule.GroupExcludeKeywords.Count > 0 && MatchesAnyKeyword(gl, rule.GroupExcludeKeywords))
        {
            if (rule.GroupExcludeOverrideKeywords.Count == 0 || !MatchesAnyKeyword(gl, rule.GroupExcludeOverrideKeywords))
                return false;
        }

        return true;
    }

    private static bool MatchesAnyKeyword(string lowerText, IReadOnlyList<string> keywords)
    {
        foreach (var raw in keywords)
        {
            var kw = Clean(raw).ToLowerInvariant();
            if (kw.Length == 0)
                continue;

            if (kw.Length <= 3)
            {
                if (GetTokenRegex(kw).IsMatch(lowerText))
                    return true;
            }
            else if (lowerText.Contains(kw, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static string? FindOptionEquivalent(string selectedOpt, IReadOnlyList<string> allOpts, RemapRule rule)
    {
        var sourceTokens = CleanTokens(rule.SourceTokens);
        var targetTokens = CleanTokens(rule.TargetTokens);
        if (sourceTokens.Count == 0 || targetTokens.Count == 0)
            return null;

        var cleanedSel = Clean(selectedOpt);
        if (cleanedSel.Length == 0)
            return null;

        if (rule.SkipCombinedSizeTokens && CombinedSizeRegex().IsMatch(cleanedSel))
            return null;

        var byNorm = BuildNormalizedLookup(allOpts);

        // Pass 1: exact token substitution preserving surrounding qualifiers.
        foreach (var srcTok in sourceTokens)
        {
            var re = GetTokenRegex(srcTok);
            if (!re.IsMatch(cleanedSel))
                continue;

            foreach (var tgtTok in targetTokens)
            {
                var cand = re.Replace(cleanedSel, tgtTok);
                if (byNorm.TryGetValue(cand, out var matched) && matched != selectedOpt)
                    return matched;
            }
        }

        // Pass 2: compound option fallback (e.g. "Large & Omoi" -> "Medium & Sayonara").
        if (rule.AllowCompoundFallback)
        {
            var wordSources = sourceTokens.Where(t => t.Length >= 2).ToList();
            var wordTargets = targetTokens.Where(t => t.Length >= 2).ToList();

            if (wordSources.Count > 0 && wordTargets.Count > 0 && wordSources.Any(s => GetTokenRegex(s).IsMatch(cleanedSel)))
            {
                var presentQualifiers = CleanTokens(rule.PreservedQualifiers)
                    .Where(q => GetTokenRegex(q).IsMatch(cleanedSel))
                    .ToList();
                var absentExclusives = CleanTokens(rule.ExclusiveQualifiers)
                    .Where(q => !GetTokenRegex(q).IsMatch(cleanedSel))
                    .ToList();

                var candidates = new List<string>();
                foreach (var opt in allOpts)
                {
                    var co = Clean(opt);
                    if (opt == selectedOpt || co.Length == 0)
                        continue;
                    if (rule.SkipCombinedSizeTokens && CombinedSizeRegex().IsMatch(co))
                        continue;
                    if (!wordTargets.Any(t => GetTokenRegex(t).IsMatch(co)))
                        continue;
                    if (!presentQualifiers.All(q => GetTokenRegex(q).IsMatch(co)))
                        continue;
                    if (absentExclusives.Any(q => GetTokenRegex(q).IsMatch(co)))
                        continue;

                    candidates.Add(opt);
                }

                if (candidates.Count == 1)
                    return candidates[0];
            }
        }

        return null;
    }

    public static string? FindOptionEquivalentAcrossRules(
        string selectedOpt,
        IReadOnlyList<string> allOpts,
        IReadOnlyList<RemapRule> applicableRules)
    {
        var current = selectedOpt;
        var changed = false;

        // Try each rule in order (allowing sequential chaining when intermediate options exist).
        foreach (var rule in applicableRules)
        {
            var next = FindOptionEquivalent(current, allOpts, rule);
            if (next is not null)
            {
                current = next;
                changed = true;
            }
        }

        if (changed)
            return current;

        // When multiple rules apply to the same group, also try composing their token
        // substitutions simultaneously (e.g. "Miqo'te Large" -> "Au Ra Medium" with no intermediate option).
        if (applicableRules.Count > 1)
        {
            var cleanedSel = Clean(selectedOpt);
            if (cleanedSel.Length == 0)
                return null;

            var byNorm = BuildNormalizedLookup(allOpts);
            var candidates = new List<string> { cleanedSel };

            foreach (var rule in applicableRules)
            {
                if (rule.SkipCombinedSizeTokens && CombinedSizeRegex().IsMatch(cleanedSel))
                    continue;

                var srcTokens = CleanTokens(rule.SourceTokens);
                var tgtTokens = CleanTokens(rule.TargetTokens);
                if (srcTokens.Count == 0 || tgtTokens.Count == 0)
                    continue;

                var expanded = new List<string>(candidates);
                foreach (var text in candidates)
                {
                    foreach (var srcTok in srcTokens)
                    {
                        var re = GetTokenRegex(srcTok);
                        if (!re.IsMatch(text))
                            continue;

                        foreach (var tgtTok in tgtTokens)
                        {
                            var replaced = re.Replace(text, tgtTok);
                            if (byNorm.TryGetValue(replaced, out var matched) && matched != selectedOpt)
                                return matched;

                            if (expanded.Count < 64 && !expanded.Contains(replaced, StringComparer.OrdinalIgnoreCase))
                                expanded.Add(replaced);
                        }
                    }
                }

                candidates = expanded;
            }
        }

        return null;
    }

    public static string? FindSiblingTargetGroup(string groupName, IEnumerable<string> allGroupNames, RemapRule rule)
    {
        if (!rule.MatchSiblingGroups || !GroupMatchesRule(groupName, rule))
            return null;

        var sourceTokens = CleanTokens(rule.SourceTokens);
        var targetTokens = CleanTokens(rule.TargetTokens);
        if (sourceTokens.Count == 0 || targetTokens.Count == 0)
            return null;

        var cleaned = Clean(groupName);
        if (cleaned.Length == 0)
            return null;

        var byNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in allGroupNames)
            byNorm.TryAdd(Clean(g), g);

        foreach (var srcTok in sourceTokens)
        {
            var re = GetTokenRegex(srcTok);
            if (!re.IsMatch(cleaned))
                continue;

            foreach (var tgtTok in targetTokens)
            {
                var cand = re.Replace(cleaned, tgtTok);
                if (byNorm.TryGetValue(cand, out var matched) && matched != groupName)
                    return matched;
            }
        }

        return null;
    }

    public static bool MatchesAnySourceRule(
        IReadOnlyList<string> options,
        string groupName,
        IReadOnlyList<RemapRule> rules)
    {
        foreach (var rule in rules)
        {
            if (!rule.Enabled || !GroupMatchesRule(groupName, rule))
                continue;

            var srcTokens = CleanTokens(rule.SourceTokens);
            foreach (var opt in options)
            {
                var cleaned = Clean(opt);
                if (cleaned.Length == 0)
                    continue;
                if (rule.SkipCombinedSizeTokens && CombinedSizeRegex().IsMatch(cleaned))
                    continue;
                if (srcTokens.Any(tok => GetTokenRegex(tok).IsMatch(cleaned)))
                    return true;
            }
        }

        return false;
    }

    public static bool LooksLikeUnmatchedSourceOption(string selectedOpt, RemapRule rule)
    {
        if (!rule.WarnOnUnmatchedSource)
            return false;

        var cleaned = Clean(selectedOpt);
        if (cleaned.Length == 0)
            return false;
        if (rule.SkipCombinedSizeTokens && CombinedSizeRegex().IsMatch(cleaned))
            return false;

        // Avoid noisy false warnings on standalone single-letter tokens unless a multi-character
        // source token matches (or a qualifier + single-letter token appears together).
        var srcTokens = CleanTokens(rule.SourceTokens);
        foreach (var tok in srcTokens)
        {
            if (tok.Length >= 2 && GetTokenRegex(tok).IsMatch(cleaned))
                return true;
        }

        var qualifiers = CleanTokens(rule.PreservedQualifiers);
        if (qualifiers.Count > 0 && qualifiers.Any(q => GetTokenRegex(q).IsMatch(cleaned)))
        {
            if (srcTokens.Any(tok => tok.Length == 1 && GetTokenRegex(tok).IsMatch(cleaned)))
                return true;
        }

        return false;
    }

    public static RemapResult ComputeOverrides(
        string modDir,
        IReadOnlyDictionary<string, ModGroupDefinition> availableGroups,
        IReadOnlyDictionary<string, List<string>> sourceSettings,
        IReadOnlyList<RemapRule> rules,
        bool sourceEnabled)
    {
        var overrides = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var warnings = new List<RemapWarning>();

        var enabledRules = rules.Where(r => r.Enabled && r.SourceTokens.Count > 0 && r.TargetTokens.Count > 0).ToList();
        if (enabledRules.Count == 0)
            return new RemapResult(overrides, warnings);

        var handledSiblingGroups = new HashSet<string>(StringComparer.Ordinal);
        var allGroupNames = availableGroups.Keys.ToList();

        // 1. Check sibling groups (e.g. "Rue L" + "Rue M", or "Bibo+" + "TBSE").
        foreach (var (groupName, groupDef) in availableGroups)
        {
            if (handledSiblingGroups.Contains(groupName))
                continue;

            string? siblingName = null;
            foreach (var rule in enabledRules)
            {
                siblingName = FindSiblingTargetGroup(groupName, allGroupNames, rule);
                if (siblingName is not null)
                    break;
            }

            if (siblingName is null || !availableGroups.TryGetValue(siblingName, out var siblingDef))
                continue;

            var srcPrimary = sourceSettings.TryGetValue(groupName, out var p) ? p : [];
            var srcSibling = sourceSettings.TryGetValue(siblingName, out var s) ? s : [];
            var primaryActive = srcPrimary.Where(o => !IsNoneOption(o)).ToList();
            var siblingActive = srcSibling.Where(o => !IsNoneOption(o)).ToList();

            if (primaryActive.Count > 0 && siblingActive.Count == 0)
            {
                var noneOpt = FindNoneOption(groupDef.Options);
                if (groupDef.IsSingle && noneOpt is null)
                {
                    warnings.Add(new RemapWarning(
                        modDir,
                        groupName,
                        $"{modDir} :: sibling groups '{groupName}'/'{siblingName}' (no None option in '{groupName}')"));
                    continue;
                }

                var sibByNorm = BuildNormalizedLookup(siblingDef.Options);
                var mapped = new List<string>();
                foreach (var act in primaryActive)
                {
                    if (sibByNorm.TryGetValue(Clean(act), out var matched))
                        mapped.Add(matched);
                }

                if (mapped.Count > 0)
                {
                    overrides[groupName] = groupDef.IsSingle && noneOpt is not null ? [noneOpt] : [];
                    overrides[siblingName] = mapped;
                    handledSiblingGroups.Add(groupName);
                    handledSiblingGroups.Add(siblingName);
                }
            }
        }

        // 2. Check within-group options across all enabled rules applicable to each group.
        foreach (var (groupName, groupDef) in availableGroups)
        {
            if (handledSiblingGroups.Contains(groupName) || groupDef.Options.Length == 0)
                continue;

            var applicableRules = enabledRules.Where(r => GroupMatchesRule(groupName, r)).ToList();
            if (applicableRules.Count == 0)
                continue;

            if (!sourceSettings.TryGetValue(groupName, out var srcSelected) || srcSelected.Count == 0)
                continue;

            var newSelected = new List<string>(srcSelected.Count);
            var changed = false;

            foreach (var opt in srcSelected)
            {
                var equiv = FindOptionEquivalentAcrossRules(opt, groupDef.Options, applicableRules);
                if (equiv is not null)
                {
                    newSelected.Add(equiv);
                    changed = true;
                }
                else
                {
                    newSelected.Add(opt);
                    if (sourceEnabled && applicableRules.Any(r => LooksLikeUnmatchedSourceOption(opt, r)))
                    {
                        warnings.Add(new RemapWarning(
                            modDir,
                            groupName,
                            $"{modDir} :: '{groupName}' has '{Clean(opt)}' with no automatic remap match"));
                    }
                }
            }

            if (changed)
                overrides[groupName] = newSelected;
        }

        return new RemapResult(overrides, warnings);
    }

    private static List<string> CleanTokens(IReadOnlyList<string> tokens)
    {
        var result = new List<string>(tokens.Count);
        foreach (var t in tokens)
        {
            var c = Clean(t);
            if (c.Length > 0)
                result.Add(c);
        }

        return result;
    }

    private static Dictionary<string, string> BuildNormalizedLookup(IReadOnlyList<string> options)
    {
        var byNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var opt in options)
            byNorm.TryAdd(Clean(opt), opt);
        return byNorm;
    }
}
