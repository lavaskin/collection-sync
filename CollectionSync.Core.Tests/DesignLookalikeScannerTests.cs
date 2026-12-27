using CollectionSync.Core;
using Xunit;

namespace CollectionSync.Core.Tests;

public sealed class DesignLookalikeScannerTests
{
    private static readonly Guid DesignA = Guid.NewGuid();
    private static readonly Guid DesignB = Guid.NewGuid();
    private static readonly Guid Col1    = Guid.NewGuid();
    private static readonly Guid Col2    = Guid.NewGuid();

    private readonly ManualTime                   _time  = new();
    private readonly Dictionary<Guid, DesignLook> _looks = new() { [DesignA] = Look(50), [DesignB] = Look(50) };
    private readonly DesignLookalikeScanner       _scanner;

    private SwitcherRules _rules    = Rules(Col1);
    private TimeSpan      _readTime = TimeSpan.Zero;
    private int           _reads;

    public DesignLookalikeScannerTests()
        => _scanner = new DesignLookalikeScanner(
            id =>
            {
                _reads++;
                _time.Advance(_readTime);
                return _looks.GetValueOrDefault(id);
            },
            _time);

    private static DesignLook Look(int height)
        => new(new Dictionary<string, int> { ["Height"] = height }, new Dictionary<string, ulong>());

    private static SwitcherRules Rules(Guid collection, Guid fallback = default)
        => new([new DesignRule(true, DesignA, collection)], [], fallback, IgnoreHairAndMakeup: true);

    private IReadOnlyDictionary<int, RuleLookalikes> Update(params Guid[] designIds)
        => _scanner.Update(_rules, designIds, clan: null, gender: null);

    [Fact]
    public void Update_SlowReads_AreSpreadOverFramesAndReportedOnceAllAreIn()
    {
        _readTime = DesignLookalikeScanner.FrameBudget;

        Assert.Empty(Update(DesignA, DesignB));
        Assert.Equal(1, _reads);
        Assert.Single(Update(DesignA, DesignB));
        Assert.Equal(2, _reads);
    }

    [Fact]
    public void Update_NothingChanged_DoesNotReadAgainUntilTooOld()
    {
        Update(DesignA, DesignB);
        _looks[DesignB] = Look(51);

        _time.Advance(DesignLookalikeScanner.MaxAge - TimeSpan.FromSeconds(1));
        Assert.Single(Update(DesignA, DesignB));
        Assert.Equal(2, _reads);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(Update(DesignA, DesignB));
    }

    [Fact]
    public void RequestReread_ReadsAgainBeforeTooOld()
    {
        Update(DesignA, DesignB);
        _looks[DesignB] = Look(51);

        _scanner.RequestReread();

        Assert.Empty(Update(DesignA, DesignB));
        Update(DesignA, DesignB);
        Assert.Equal(4, _reads);
    }

    [Fact]
    public void Update_RulesChanged_UsesThemWithoutReadingAgain()
    {
        Assert.Single(Update(DesignA, DesignB));

        _rules = Rules(Col1, fallback: Col1);

        Assert.Empty(Update(DesignA, DesignB));
        Assert.Equal(2, _reads);
    }

    [Fact]
    public void Update_CharacterChanged_UsesItsRaceWithoutReadingAgain()
    {
        _rules = _rules with { RaceRules = [new RaceRule(true, RaceMatchTarget.AllViera, GenderFilter.Any, Col1)] };

        Assert.Single(_scanner.Update(_rules, [DesignA, DesignB], clan: 11, gender: 1));
        Assert.Empty(_scanner.Update(_rules, [DesignA, DesignB], clan: 15, gender: 1));
        Assert.Equal(2, _reads);
    }

    [Fact]
    public void Update_DesignAddedOrRemoved_IsNoticed()
    {
        Assert.Empty(Update(DesignA));
        Assert.Single(Update(DesignA, DesignB));
        Assert.Empty(Update(DesignA));
    }

    [Fact]
    public void Update_ListBackAfterBeingEmpty_WaitsForEveryDesign()
    {
        var other = Guid.NewGuid();
        _looks[other] = Look(50);
        _rules = _rules with { DesignRules = [new DesignRule(true, DesignA, Col1), new DesignRule(true, other, Col2)] };
        Assert.NotEmpty(Update(DesignA, DesignB, other));

        Assert.Empty(Update());
        _readTime = DesignLookalikeScanner.FrameBudget;

        Assert.Empty(Update(DesignA, DesignB, other));
        Assert.Empty(Update(DesignA, DesignB, other));
        Assert.NotEmpty(Update(DesignA, DesignB, other));
    }

    [Fact]
    public void Update_NoActiveRules_ReadsNothing()
    {
        _rules = Rules(Guid.Empty);

        Assert.Empty(Update(DesignA, DesignB));
        Assert.Equal(0, _reads);
    }

    private sealed class ManualTime : TimeProvider
    {
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _ticks;

        public void Advance(TimeSpan by) => _ticks += by.Ticks;
    }
}
