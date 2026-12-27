namespace CollectionSync.Core;

public readonly record struct GlamourerDesignEntry(Guid Id, string DisplayName, string FullPath)
{
    /// <summary>The design's display name, or its path or short ID when that's blank.</summary>
    public string Name
        => !string.IsNullOrWhiteSpace(DisplayName) ? DisplayName
            : !string.IsNullOrWhiteSpace(FullPath) ? FullPath
            : ShortId(Id);

    internal static string ShortId(Guid id)
        => id.ToString()[..8];
}

/// <summary>Glamourer's designs sorted by name, each with the label it's shown as.</summary>
public sealed class DesignList
{
    public static readonly DesignList Empty = new([]);

    private readonly Dictionary<Guid, string> _labels;

    public DesignList(IEnumerable<GlamourerDesignEntry> designs)
    {
        Designs = designs
            .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.FullPath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Id)
            .ToList();
        Ids     = Designs.Select(d => d.Id).ToList();
        _labels = Designs
            .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .SelectMany(sameName =>
            {
                var isShared = sameName.Count() > 1;
                return sameName.Select(d => (d.Id, Label: isShared ? NameWithPath(d) : d.Name));
            })
            .ToDictionary(d => d.Id, d => d.Label);
    }

    public IReadOnlyList<GlamourerDesignEntry> Designs { get; }

    public IReadOnlyList<Guid> Ids { get; }

    /// <summary>
    /// A design's name, with its path when another design has the same name. When the design is no longer in
    /// Glamourer, it's <paramref name="savedName"/>, or its short ID if that's blank.
    /// </summary>
    public string Label(Guid id, string savedName = "")
    {
        if (_labels.TryGetValue(id, out var label))
            return label;

        return string.IsNullOrWhiteSpace(savedName) ? GlamourerDesignEntry.ShortId(id) : savedName;
    }

    /// <summary>Whether a search finds the design by its label, display name, or path.</summary>
    public bool Matches(GlamourerDesignEntry design, string query)
        => Label(design.Id).Contains(query, StringComparison.OrdinalIgnoreCase)
            || design.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
            || design.FullPath.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string NameWithPath(GlamourerDesignEntry design)
        => string.IsNullOrWhiteSpace(design.FullPath)
            || string.Equals(design.FullPath, design.Name, StringComparison.OrdinalIgnoreCase)
                ? design.Name
                : $"{design.Name} ({design.FullPath})";
}
