namespace CollectionSync.Core;

public enum GenderFilter
{
    Any    = 0,
    Female = 1,
    Male   = 2,
}

/// <summary>
/// Matches either a whole race (negative values) or a specific subrace/clan ID (1..16, matching FFXIV Customize Clan values).
/// </summary>
public enum RaceMatchTarget
{
    AnyRace       = 0,

    // Whole races
    AllHyur       = -1,
    AllElezen     = -2,
    AllLalafell   = -3,
    AllMiqote     = -4,
    AllRoegadyn   = -5,
    AllAuRa       = -6,
    AllHrothgar   = -7,
    AllViera      = -8,

    // Subraces (matching FFXIV Customize Clan byte values)
    Midlander     = 1,
    Highlander    = 2,
    Wildwood      = 3,
    Duskwight     = 4,
    Plainsfolk    = 5,
    Dunesfolk     = 6,
    SeekerOfSun   = 7,
    KeeperOfMoon  = 8,
    SeaWolf       = 9,
    Hellsguard    = 10,
    Raen          = 11,
    Xaela         = 12,
    Helions       = 13,
    TheLost       = 14,
    Rava          = 15,
    Veena         = 16,
}

public static class RaceMatchExtensions
{
    /// <summary>Gender as FFXIV's Customize data has it: 0 is male and 1 is female.</summary>
    public static bool MatchesGender(this GenderFilter filter, int? gender)
        => filter switch
        {
            GenderFilter.Male   => gender == 0,
            GenderFilter.Female => gender == 1,
            _                   => true,
        };

    public static readonly RaceMatchTarget[] AllChoices =
    [
        RaceMatchTarget.AllHyur,
        RaceMatchTarget.Midlander,
        RaceMatchTarget.Highlander,
        RaceMatchTarget.AllElezen,
        RaceMatchTarget.Wildwood,
        RaceMatchTarget.Duskwight,
        RaceMatchTarget.AllLalafell,
        RaceMatchTarget.Plainsfolk,
        RaceMatchTarget.Dunesfolk,
        RaceMatchTarget.AllMiqote,
        RaceMatchTarget.SeekerOfSun,
        RaceMatchTarget.KeeperOfMoon,
        RaceMatchTarget.AllRoegadyn,
        RaceMatchTarget.SeaWolf,
        RaceMatchTarget.Hellsguard,
        RaceMatchTarget.AllAuRa,
        RaceMatchTarget.Raen,
        RaceMatchTarget.Xaela,
        RaceMatchTarget.AllHrothgar,
        RaceMatchTarget.Helions,
        RaceMatchTarget.TheLost,
        RaceMatchTarget.AllViera,
        RaceMatchTarget.Rava,
        RaceMatchTarget.Veena,
    ];

    public static bool MatchesClan(this RaceMatchTarget target, int clanId)
        => target switch
        {
            RaceMatchTarget.AnyRace     => true,
            RaceMatchTarget.AllHyur     => clanId is 1 or 2,
            RaceMatchTarget.AllElezen   => clanId is 3 or 4,
            RaceMatchTarget.AllLalafell => clanId is 5 or 6,
            RaceMatchTarget.AllMiqote   => clanId is 7 or 8,
            RaceMatchTarget.AllRoegadyn => clanId is 9 or 10,
            RaceMatchTarget.AllAuRa     => clanId is 11 or 12,
            RaceMatchTarget.AllHrothgar => clanId is 13 or 14,
            RaceMatchTarget.AllViera    => clanId is 15 or 16,
            _                           => (int)target == clanId,
        };

    public static string DisplayName(this RaceMatchTarget target)
        => target switch
        {
            RaceMatchTarget.AnyRace      => "Any Race",
            RaceMatchTarget.AllHyur      => "Hyur (All)",
            RaceMatchTarget.Midlander    => "  Hyur - Midlander",
            RaceMatchTarget.Highlander   => "  Hyur - Highlander",
            RaceMatchTarget.AllElezen    => "Elezen (All)",
            RaceMatchTarget.Wildwood     => "  Elezen - Wildwood",
            RaceMatchTarget.Duskwight    => "  Elezen - Duskwight",
            RaceMatchTarget.AllLalafell  => "Lalafell (All)",
            RaceMatchTarget.Plainsfolk   => "  Lalafell - Plainsfolk",
            RaceMatchTarget.Dunesfolk    => "  Lalafell - Dunesfolk",
            RaceMatchTarget.AllMiqote    => "Miqo'te (All)",
            RaceMatchTarget.SeekerOfSun  => "  Miqo'te - Seeker of the Sun",
            RaceMatchTarget.KeeperOfMoon => "  Miqo'te - Keeper of the Moon",
            RaceMatchTarget.AllRoegadyn  => "Roegadyn (All)",
            RaceMatchTarget.SeaWolf      => "  Roegadyn - Sea Wolf",
            RaceMatchTarget.Hellsguard   => "  Roegadyn - Hellsguard",
            RaceMatchTarget.AllAuRa      => "Au Ra (All)",
            RaceMatchTarget.Raen         => "  Au Ra - Raen",
            RaceMatchTarget.Xaela        => "  Au Ra - Xaela",
            RaceMatchTarget.AllHrothgar  => "Hrothgar (All)",
            RaceMatchTarget.Helions      => "  Hrothgar - Helions",
            RaceMatchTarget.TheLost      => "  Hrothgar - The Lost",
            RaceMatchTarget.AllViera     => "Viera (All)",
            RaceMatchTarget.Rava         => "  Viera - Rava",
            RaceMatchTarget.Veena        => "  Viera - Veena",
            _                            => $"Clan {(int)target}",
        };

    public static string ClanDisplayName(int clanId)
        => clanId switch
        {
            1  => "Hyur - Midlander",
            2  => "Hyur - Highlander",
            3  => "Elezen - Wildwood",
            4  => "Elezen - Duskwight",
            5  => "Lalafell - Plainsfolk",
            6  => "Lalafell - Dunesfolk",
            7  => "Miqo'te - Seeker of the Sun",
            8  => "Miqo'te - Keeper of the Moon",
            9  => "Roegadyn - Sea Wolf",
            10 => "Roegadyn - Hellsguard",
            11 => "Au Ra - Raen",
            12 => "Au Ra - Xaela",
            13 => "Hrothgar - Helions",
            14 => "Hrothgar - The Lost",
            15 => "Viera - Rava",
            16 => "Viera - Veena",
            _  => $"Unknown ({clanId})",
        };
}
