using System.Diagnostics;
using CollectionSync.Core;

namespace CollectionSync;

/// <summary>
/// Keeps each design rule's lookalikes up to date while the Auto-Switcher tab is shown. Reading every
/// design from Glamourer is spread over frames, and the last results stay up until the new ones are in.
/// </summary>
internal sealed class DesignLookalikeScanner
{
    private static readonly TimeSpan MaxAge      = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FrameBudget = TimeSpan.FromMilliseconds(1);

    private readonly Func<Guid, DesignLook?>      _readDesign;
    private readonly Dictionary<Guid, DesignLook> _looks = [];

    private Queue<Guid>                     _unread    = [];
    private List<Guid>                      _designIds = [];
    private DateTime                        _readUtc   = DateTime.MinValue;
    private SwitcherRules?                  _rules;
    private (int? Clan, int? Gender)        _character;
    private Dictionary<int, RuleLookalikes> _results = [];

    public DesignLookalikeScanner(Func<Guid, DesignLook?> readDesign)
        => _readDesign = readDesign;

    /// <summary>Does this frame's share of the work.</summary>
    public void Update(SwitcherRules rules, IReadOnlyList<GlamourerDesignEntry> designs, int? clan, int? gender)
    {
        if (!rules.DesignRules.Any(r => r.IsActive))
        {
            _rules = null;
            _results = [];
            return;
        }

        var listChanged = !designs.Select(d => d.Id).SequenceEqual(_designIds);
        if (listChanged)
        {
            _designIds = designs.Select(d => d.Id).ToList();
            foreach (var removed in _looks.Keys.Except(_designIds).ToList())
                _looks.Remove(removed);
        }

        if (listChanged || (_unread.Count == 0 && DateTime.UtcNow - _readUtc >= MaxAge))
            _unread = new Queue<Guid>(_designIds);

        var readFinished = _unread.Count > 0 && ReadDesigns();
        // Until every design has been read once, a rule or design still unread would give wrong results.
        if (_readUtc == DateTime.MinValue)
            return;
        if (!readFinished && !listChanged && _character == (clan, gender) && rules.HasSameValues(_rules))
            return;

        _rules     = rules;
        _character = (clan, gender);
        _results   = DesignLookalikes.Find(rules, _designIds, _looks, clan, gender);
    }

    public RuleLookalikes? Get(int ruleIndex)
        => _results.GetValueOrDefault(ruleIndex);

    private bool ReadDesigns()
    {
        var started = Stopwatch.GetTimestamp();
        do
        {
            var id = _unread.Dequeue();
            if (_readDesign(id) is { } look)
                _looks[id] = look;
            else
                _looks.Remove(id);
        }
        while (_unread.Count > 0 && Stopwatch.GetElapsedTime(started) < FrameBudget);

        if (_unread.Count > 0)
            return false;

        _readUtc = DateTime.UtcNow;
        return true;
    }
}
