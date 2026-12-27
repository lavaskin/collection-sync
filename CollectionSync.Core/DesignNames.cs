namespace CollectionSync.Core;

public readonly record struct GlamourerDesignEntry(Guid Id, string DisplayName, string FullPath);

public static class DesignNames
{
    public static string BaseName(GlamourerDesignEntry design)
    {
        if (!string.IsNullOrWhiteSpace(design.DisplayName))
            return design.DisplayName;
        if (!string.IsNullOrWhiteSpace(design.FullPath))
            return design.FullPath;
        return ShortId(design.Id);
    }

    public static List<GlamourerDesignEntry> Sort(IEnumerable<GlamourerDesignEntry> designs)
        => designs
            .OrderBy(BaseName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.FullPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Id)
            .ToList();

    /// <summary>
    /// Builds display labels for each design, appending <see cref="GlamourerDesignEntry.FullPath"/>
    /// only when two or more designs share the same display name.
    /// </summary>
    public static Dictionary<Guid, string> BuildLabels(IReadOnlyList<GlamourerDesignEntry> designs)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var design in designs)
        {
            var name = BaseName(design);
            counts[name] = counts.GetValueOrDefault(name) + 1;
        }

        var labels = new Dictionary<Guid, string>(designs.Count);
        foreach (var design in designs)
        {
            var name = BaseName(design);
            labels[design.Id] = Format(design, name, counts[name] > 1);
        }

        return labels;
    }

    /// <summary>A design's display label, or <paramref name="savedName"/> or its short ID when it is no longer in Glamourer.</summary>
    public static string Resolve(IReadOnlyDictionary<Guid, string> labels, Guid id, string savedName = "")
    {
        if (labels.TryGetValue(id, out var label))
            return label;

        return FallbackName(id, savedName);
    }

    /// <summary>Resolves a single design's display label directly from the design list.</summary>
    public static string Resolve(IReadOnlyList<GlamourerDesignEntry> designs, Guid id, string savedName = "")
    {
        var foundIndex = -1;
        for (var i = 0; i < designs.Count; i++)
        {
            if (designs[i].Id == id)
            {
                foundIndex = i;
                break;
            }
        }

        if (foundIndex < 0)
            return FallbackName(id, savedName);

        var design = designs[foundIndex];
        var name = BaseName(design);
        var hasDuplicate = false;
        for (var i = 0; i < designs.Count; i++)
        {
            if (i != foundIndex && string.Equals(BaseName(designs[i]), name, StringComparison.OrdinalIgnoreCase))
            {
                hasDuplicate = true;
                break;
            }
        }

        return Format(design, name, hasDuplicate);
    }

    public static bool MatchesFilter(GlamourerDesignEntry design, string label, string query)
        => string.IsNullOrEmpty(query)
            || label.Contains(query, StringComparison.OrdinalIgnoreCase)
            || design.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || design.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string Format(GlamourerDesignEntry design, string baseName, bool hasDuplicate)
    {
        if (hasDuplicate
            && !string.IsNullOrWhiteSpace(design.FullPath)
            && !string.Equals(design.FullPath, baseName, StringComparison.OrdinalIgnoreCase))
        {
            return $"{baseName} ({design.FullPath})";
        }

        return baseName;
    }

    private static string FallbackName(Guid id, string savedName)
        => string.IsNullOrWhiteSpace(savedName) ? ShortId(id) : savedName;

    private static string ShortId(Guid id)
        => id.ToString()[..8];
}
