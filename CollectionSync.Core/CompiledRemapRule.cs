using System.Text.RegularExpressions;

namespace CollectionSync.Core;

public sealed class CompiledRemapRule
{
    private readonly record struct TokenMatcher(string Token, Regex Regex);
    private readonly record struct KeywordMatcher(string LowerKeyword, Regex? ShortRegex);

    private readonly TokenMatcher[]   _sourceTokens;
    private readonly string[]         _targetTokens;
    private readonly TokenMatcher[]   _wordSources;
    private readonly TokenMatcher[]   _wordTargets;
    private readonly TokenMatcher[]   _singleLetterSources;
    private readonly KeywordMatcher[] _includeKeywords;
    private readonly KeywordMatcher[] _excludeKeywords;
    private readonly KeywordMatcher[] _excludeOverrideKeywords;
    private readonly TokenMatcher[]   _preservedQualifiers;
    private readonly TokenMatcher[]   _exclusiveQualifiers;

    public RemapRule Rule { get; }

    public bool HasTokens => _sourceTokens.Length > 0 && _targetTokens.Length > 0;

    private CompiledRemapRule(RemapRule rule)
    {
        Rule = rule;
        _sourceTokens = CompileTokens(rule.SourceTokens);
        _targetTokens = CleanTokens(rule.TargetTokens);
        _wordSources = _sourceTokens.Where(t => t.Token.Length >= 2).ToArray();
        _wordTargets = _targetTokens
            .Where(t => t.Length >= 2)
            .Select(t => new TokenMatcher(t, OptionRemapper.GetTokenRegex(t)))
            .ToArray();
        _singleLetterSources = _sourceTokens.Where(t => t.Token.Length == 1).ToArray();
        _includeKeywords = CompileKeywords(rule.GroupIncludeKeywords);
        _excludeKeywords = CompileKeywords(rule.GroupExcludeKeywords);
        _excludeOverrideKeywords = CompileKeywords(rule.GroupExcludeOverrideKeywords);
        _preservedQualifiers = CompileTokens(rule.PreservedQualifiers);
        _exclusiveQualifiers = CompileTokens(rule.ExclusiveQualifiers);
    }

    public static CompiledRemapRule Compile(RemapRule rule)
        => new(rule);

    public bool MatchesGroup(string groupName)
    {
        var gl = OptionRemapper.Clean(groupName).ToLowerInvariant();
        if (gl.Length == 0)
            return false;

        if (_includeKeywords.Length > 0 && !MatchesAnyKeyword(gl, _includeKeywords))
            return false;

        if (_excludeKeywords.Length > 0 && MatchesAnyKeyword(gl, _excludeKeywords))
        {
            if (_excludeOverrideKeywords.Length == 0 || !MatchesAnyKeyword(gl, _excludeOverrideKeywords))
                return false;
        }

        return true;
    }

    public string? TrySubstituteExact(
        string cleanedInput,
        string originalInput,
        IReadOnlyDictionary<string, string> byNorm)
    {
        if (!HasTokens || cleanedInput.Length == 0)
            return null;

        foreach (var src in _sourceTokens)
        {
            if (!src.Regex.IsMatch(cleanedInput))
                continue;

            foreach (var tgtTok in _targetTokens)
            {
                var candidate = src.Regex.Replace(cleanedInput, _ => tgtTok);
                if (byNorm.TryGetValue(candidate, out var matched) && matched != originalInput)
                    return matched;
            }
        }

        return null;
    }

    public string? FindOptionEquivalent(
        string selectedOpt,
        IReadOnlyList<string> allOpts,
        IReadOnlyDictionary<string, string>? byNorm = null)
    {
        if (!HasTokens)
            return null;

        var cleanedSel = OptionRemapper.Clean(selectedOpt);
        if (cleanedSel.Length == 0)
            return null;

        if (Rule.SkipCombinedSizeTokens && OptionRemapper.IsCombinedSizeToken(cleanedSel))
            return null;

        var lookup = byNorm ?? OptionRemapper.BuildNormalizedLookup(allOpts);

        // Pass 1: exact token substitution preserving surrounding qualifiers.
        var exact = TrySubstituteExact(cleanedSel, selectedOpt, lookup);
        if (exact is not null)
            return exact;

        // Pass 2: compound option fallback (e.g. "Large & Omoi" -> "Medium & Sayonara").
        if (Rule.AllowCompoundFallback
            && _wordSources.Length > 0
            && _wordTargets.Length > 0
            && MatchesAny(_wordSources, cleanedSel))
        {
            var presentQualifiers = _preservedQualifiers.Where(q => q.Regex.IsMatch(cleanedSel)).ToArray();
            var absentExclusives = _exclusiveQualifiers.Where(q => !q.Regex.IsMatch(cleanedSel)).ToArray();

            string? uniqueCandidate = null;
            foreach (var opt in allOpts)
            {
                var co = OptionRemapper.Clean(opt);
                if (opt == selectedOpt || co.Length == 0)
                    continue;
                if (Rule.SkipCombinedSizeTokens && OptionRemapper.IsCombinedSizeToken(co))
                    continue;
                if (!MatchesAny(_wordTargets, co))
                    continue;
                if (!MatchesAll(presentQualifiers, co))
                    continue;
                if (MatchesAny(absentExclusives, co))
                    continue;

                if (uniqueCandidate is not null)
                    return null; // Ambiguous: more than one candidate matched.

                uniqueCandidate = opt;
            }

            if (uniqueCandidate is not null)
                return uniqueCandidate;
        }

        return null;
    }

    public string? ExpandCompositionCandidates(
        string cleanedSelected,
        string originalSelected,
        IReadOnlyDictionary<string, string> byNorm,
        List<string> candidates,
        out List<string> expanded)
    {
        expanded = new List<string>(candidates);
        if (!HasTokens || (Rule.SkipCombinedSizeTokens && OptionRemapper.IsCombinedSizeToken(cleanedSelected)))
            return null;

        foreach (var text in candidates)
        {
            foreach (var src in _sourceTokens)
            {
                if (!src.Regex.IsMatch(text))
                    continue;

                foreach (var tgtTok in _targetTokens)
                {
                    var replaced = src.Regex.Replace(text, _ => tgtTok);
                    if (byNorm.TryGetValue(replaced, out var matched) && matched != originalSelected)
                        return matched;

                    if (expanded.Count < 64 && !expanded.Contains(replaced, StringComparer.OrdinalIgnoreCase))
                        expanded.Add(replaced);
                }
            }
        }

        return null;
    }

    public string? FindSiblingTargetGroup(string groupName, IReadOnlyDictionary<string, string> groupsByNorm)
    {
        if (!Rule.MatchSiblingGroups || !HasTokens || !MatchesGroup(groupName))
            return null;

        var cleaned = OptionRemapper.Clean(groupName);
        return TrySubstituteExact(cleaned, groupName, groupsByNorm);
    }

    public bool MatchesAnySourceOption(IReadOnlyList<string> options)
    {
        if (!HasTokens)
            return false;

        foreach (var opt in options)
        {
            var cleaned = OptionRemapper.Clean(opt);
            if (cleaned.Length == 0)
                continue;
            if (Rule.SkipCombinedSizeTokens && OptionRemapper.IsCombinedSizeToken(cleaned))
                continue;
            if (MatchesAny(_sourceTokens, cleaned))
                return true;
        }

        return false;
    }

    public bool LooksLikeUnmatchedSourceOption(string selectedOpt)
    {
        if (!Rule.WarnOnUnmatchedSource || !HasTokens)
            return false;

        var cleaned = OptionRemapper.Clean(selectedOpt);
        if (cleaned.Length == 0)
            return false;
        if (Rule.SkipCombinedSizeTokens && OptionRemapper.IsCombinedSizeToken(cleaned))
            return false;

        // Avoid noisy false warnings on standalone single-letter tokens unless a multi-character
        // source token matches (or a qualifier + single-letter token appears together).
        if (MatchesAny(_wordSources, cleaned))
            return true;

        if (_preservedQualifiers.Length > 0
            && _singleLetterSources.Length > 0
            && MatchesAny(_preservedQualifiers, cleaned)
            && MatchesAny(_singleLetterSources, cleaned))
        {
            return true;
        }

        return false;
    }

    private static string[] CleanTokens(IReadOnlyList<string> tokens)
    {
        var result = new List<string>(tokens.Count);
        foreach (var t in tokens)
        {
            var c = OptionRemapper.Clean(t);
            if (c.Length > 0)
                result.Add(c);
        }

        return [.. result];
    }

    private static TokenMatcher[] CompileTokens(IReadOnlyList<string> tokens)
    {
        var result = new List<TokenMatcher>(tokens.Count);
        foreach (var t in tokens)
        {
            var c = OptionRemapper.Clean(t);
            if (c.Length > 0)
                result.Add(new TokenMatcher(c, OptionRemapper.GetTokenRegex(c)));
        }

        return [.. result];
    }

    private static KeywordMatcher[] CompileKeywords(IReadOnlyList<string> keywords)
    {
        var result = new List<KeywordMatcher>(keywords.Count);
        foreach (var raw in keywords)
        {
            var kw = OptionRemapper.Clean(raw).ToLowerInvariant();
            if (kw.Length == 0)
                continue;

            var shortRegex = kw.Length <= 3 ? OptionRemapper.GetTokenRegex(kw) : null;
            result.Add(new KeywordMatcher(kw, shortRegex));
        }

        return [.. result];
    }

    private static bool MatchesAnyKeyword(string lowerText, KeywordMatcher[] keywords)
    {
        foreach (var kw in keywords)
        {
            if (kw.ShortRegex is not null)
            {
                if (kw.ShortRegex.IsMatch(lowerText))
                    return true;
            }
            else if (lowerText.Contains(kw.LowerKeyword, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool MatchesAny(TokenMatcher[] matchers, string text)
    {
        foreach (var m in matchers)
        {
            if (m.Regex.IsMatch(text))
                return true;
        }

        return false;
    }

    private static bool MatchesAll(TokenMatcher[] matchers, string text)
    {
        foreach (var m in matchers)
        {
            if (!m.Regex.IsMatch(text))
                return false;
        }

        return true;
    }
}
