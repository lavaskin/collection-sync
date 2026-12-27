namespace CollectionSync.Core;

/// <summary>
/// Keeps each design rule's lookalikes up to date while they're shown. Reading every design is spread
/// over frames, and the last results stay up until the new ones are in.
/// </summary>
/// <param name="readDesign">Reads a design's current look, or gives null when it can't be read.</param>
public sealed class DesignLookalikeScanner(Func<Guid, DesignLook?> readDesign, TimeProvider time)
{
    public static readonly TimeSpan MaxAge      = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan FrameBudget = TimeSpan.FromMilliseconds(1);

    private readonly Dictionary<Guid, DesignLook> _looks = [];

    private Queue<Guid>                     _unread    = [];
    private List<Guid>                      _designIds = [];
    private long?                           _readAt;
    private bool                            _rereadRequested;
    private SwitcherRules?                  _rules;
    private (int? Clan, int? Gender)        _character;
    private Dictionary<int, RuleLookalikes> _results = [];

    /// <summary>Reads every design again from the next frame, rather than once the last read is too old.</summary>
    public void RequestReread()
        => _rereadRequested = true;

    /// <summary>Does this frame's share of the work, and returns the lookalikes by design rule index.</summary>
    public IReadOnlyDictionary<int, RuleLookalikes> Update(
        SwitcherRules rules,
        IReadOnlyList<Guid> designIds,
        int? clan,
        int? gender)
    {
        if (designIds.Count == 0)
        {
            _designIds = [];
            _unread.Clear();
            _looks.Clear();
            _readAt = null;
        }

        if (designIds.Count == 0 || !rules.DesignRules.Any(r => r.IsActive))
        {
            _rules = null;
            return _results = [];
        }

        var listChanged = !designIds.SequenceEqual(_designIds);
        if (listChanged)
        {
            _designIds = [.. designIds];
            foreach (var removed in _looks.Keys.Except(_designIds).ToList())
                _looks.Remove(removed);
        }

        if (listChanged || _rereadRequested || (_unread.Count == 0 && IsTooOld()))
        {
            _unread = new Queue<Guid>(_designIds);
            _rereadRequested = false;
        }

        var readFinished = _unread.Count > 0 && ReadDesigns();
        // Until every design has been read once, a rule or design still unread would give wrong results.
        if (_readAt is null)
            return _results;
        if (!readFinished && !listChanged && _character == (clan, gender) && rules.HasSameValues(_rules))
            return _results;

        _rules     = rules;
        _character = (clan, gender);
        return _results = DesignLookalikes.Find(rules, _designIds, _looks, clan, gender);
    }

    private bool IsTooOld()
        => _readAt is not { } readAt || time.GetElapsedTime(readAt) >= MaxAge;

    private bool ReadDesigns()
    {
        var started = time.GetTimestamp();
        do
        {
            var id = _unread.Dequeue();
            if (readDesign(id) is { } look)
                _looks[id] = look;
            else
                _looks.Remove(id);
        }
        while (_unread.Count > 0 && time.GetElapsedTime(started) < FrameBudget);

        if (_unread.Count > 0)
            return false;

        _readAt = time.GetTimestamp();
        return true;
    }
}
