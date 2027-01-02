namespace ClimateExplorer.Core.DataPreparation;

/// <summary>
/// How a year of daily data is turned into one value, and when it has too many gaps to count. Shared by the climate
/// stripe and the calendar year tiles in recent observations, so that both show the same figures for a year.
/// </summary>
public static class YearlyBinningDefaults
{
    /// <summary>The number of days in each cup. Gaps are judged, and averages weighted, cup by cup.</summary>
    public const int CupSize = 14;

    /// <summary>The proportion of a cup's days that must have data.</summary>
    public const float RequiredCupDataProportion = 0.7f;

    public const float RequiredBucketDataProportion = 1.0f;

    public const float RequiredBinDataProportion = 1.0f;
}
