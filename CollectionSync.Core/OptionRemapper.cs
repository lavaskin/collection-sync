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

    public static bool IsCombinedSizeToken(string cleanedText)
        => CombinedSizeRegex().IsMatch(cleanedText);

    public static Regex GetTokenRegex(string rawToken)
    {
        var token = Clean(rawToken);
        return TokenRegexCache.GetOrAdd(token, static t =>
        {
            var escaped = Regex.Escape(t);
            return new Regex($@"(?<![a-zA-Z0-9]){escaped}(?![a-zA-Z0-9])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        });
    }

    public static List<CompiledRemapRule> CompileRules(IReadOnlyList<RemapRule> rules)
    {
        var compiled = new List<CompiledRemapRule>(rules.Count);
        foreach (var rule in rules)
        {
            if (!rule.Enabled)
                continue;

            var c = CompiledRemapRule.Compile(rule);
            if (c.HasTokens)
                compiled.Add(c);
        }

        return compiled;
    }

    public static bool GroupMatchesRule(string groupName, RemapRule rule)
        => CompiledRemapRule.Compile(rule).MatchesGroup(groupName);

    public static string? FindOptionEquivalent(string selectedOpt, IReadOnlyList<string> allOpts, RemapRule rule)
        => CompiledRemapRule.Compile(rule).FindOptionEquivalent(selectedOpt, allOpts);

    public static string? FindOptionEquivalentAcrossRules(
        string selectedOpt,
        IReadOnlyList<string> allOpts,
        IReadOnlyList<CompiledRemapRule> applicableRules,
        IReadOnlyDictionary<string, string>? byNorm = null)
    {
        var lookup = byNorm ?? BuildNormalizedLookup(allOpts);
        var current = selectedOpt;
        var changed = false;

        // Try each rule in order (allowing sequential chaining when intermediate options exist).
        foreach (var rule in applicableRules)
        {
            var next = rule.FindOptionEquivalent(current, allOpts, lookup);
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

            var candidates = new List<string> { cleanedSel };
            foreach (var rule in applicableRules)
            {
                var matched = rule.ExpandCompositionCandidates(cleanedSel, selectedOpt, lookup, candidates, out var expanded);
                if (matched is not null)
                    return matched;

                candidates = expanded;
            }
        }

        return null;
    }

    public static string? FindSiblingTargetGroup(string groupName, IEnumerable<string> allGroupNames, RemapRule rule)
        => CompiledRemapRule.Compile(rule).FindSiblingTargetGroup(groupName, BuildNormalizedLookup(allGroupNames));

    public static bool MatchesAnySourceRule(
        IReadOnlyList<string> options,
        string groupName,
        IReadOnlyList<RemapRule> rules)
        => MatchesAnySourceRule(options, groupName, CompileRules(rules));

    public static bool MatchesAnySourceRule(
        IReadOnlyList<string> options,
        string groupName,
        IReadOnlyList<CompiledRemapRule> compiledRules)
    {
        foreach (var rule in compiledRules)
        {
            if (rule.MatchesGroup(groupName) && rule.MatchesAnySourceOption(options))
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
        => ComputeOverrides(modDir, availableGroups, sourceSettings, CompileRules(rules), sourceEnabled);

    public static RemapResult ComputeOverrides(
        string modDir,
        IReadOnlyDictionary<string, ModGroupDefinition> availableGroups,
        IReadOnlyDictionary<string, List<string>> sourceSettings,
        IReadOnlyList<CompiledRemapRule> compiledRules,
        bool sourceEnabled)
    {
        var overrides = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var warnings = new List<RemapWarning>();

        if (compiledRules.Count == 0)
            return new RemapResult(overrides, warnings);

        var handledSiblingGroups = new HashSet<string>(StringComparer.Ordinal);
        var groupsByNorm = BuildNormalizedLookup(availableGroups.Keys);

        // 1. Check sibling groups (e.g. "Rue L" + "Rue M", or "Bibo+" + "TBSE").
        foreach (var (groupName, groupDef) in availableGroups)
        {
            if (handledSiblingGroups.Contains(groupName))
                continue;

            string? siblingName = null;
            foreach (var rule in compiledRules)
            {
                siblingName = rule.FindSiblingTargetGroup(groupName, groupsByNorm);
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

        // 2. Check within-group options across all compiled rules applicable to each group.
        foreach (var (groupName, groupDef) in availableGroups)
        {
            if (handledSiblingGroups.Contains(groupName) || groupDef.Options.Length == 0)
                continue;

            var applicableRules = compiledRules.Where(r => r.MatchesGroup(groupName)).ToList();
            if (applicableRules.Count == 0)
                continue;

            if (!sourceSettings.TryGetValue(groupName, out var srcSelected) || srcSelected.Count == 0)
                continue;

            var optionsByNorm = BuildNormalizedLookup(groupDef.Options);
            var newSelected = new List<string>(srcSelected.Count);
            var changed = false;

            foreach (var opt in srcSelected)
            {
                var equiv = FindOptionEquivalentAcrossRules(opt, groupDef.Options, applicableRules, optionsByNorm);
                if (equiv is not null)
                {
                    newSelected.Add(equiv);
                    changed = true;
                }
                else
                {
                    newSelected.Add(opt);
                    if (sourceEnabled && applicableRules.Any(r => r.LooksLikeUnmatchedSourceOption(opt)))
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

    internal static Dictionary<string, string> BuildNormalizedLookup(IEnumerable<string> values)
    {
        var byNorm = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in values)
            byNorm.TryAdd(Clean(value), value);
        return byNorm;
    }
}
