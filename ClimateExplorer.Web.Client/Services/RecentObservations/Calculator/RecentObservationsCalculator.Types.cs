#pragma warning disable SA1201, SA1204
namespace ClimateExplorer.Web.Client.Services;

using ClimateExplorer.Core.Calculators;
using ClimateExplorer.Web.Client.UiModel.RecentObservations;

// The private records/enums shared across the RecentObservationsCalculator.*.cs files.
public sealed partial class RecentObservationsCalculator
{
    private sealed record DailyObservation(DateOnly Date, double? Max, double? Min, double? Mean, double? Precipitation, double? Co2 = null);

    private sealed record ReferenceDateResolution(
        DateOnly? ReferenceDate,
        DateOnly? MinimumReferenceDate,
        DateOnly? MaximumReferenceDate);

    private sealed record HistoricalDailySeries(List<DailyObservation> Records, int? StartYear);

    private sealed record PreparedDailySeries(List<DailyObservation> Daily, HistoricalDailySeries History);

    private readonly record struct HistoricalDistributionCacheKey(
        RecentObservationPeriodKind Kind,
        DateOnly StartDate,
        DateOnly EndDate,
        ComparisonEndMode ComparisonEndMode,
        int MinimumRankSampleSize);

    private readonly record struct EquivalentPeriodCacheKey(int StartMonth, int StartDay, int EndMonth, int EndDay);

    private sealed record EquivalentPeriodGroup(int Year, int RequiredDays, IReadOnlyList<DailyObservation> Records);

    private sealed record PeriodObservation(
        string Title,
        string ComparisonLabel,
        string ComparisonLabelPlural,
        DateOnly StartDate,
        DateOnly EndDate,
        ObservationCompleteness Completeness,
        RecentObservationPeriodKind Kind,
        PeriodComparisonMode ComparisonMode,
        int? PeriodOffset,
        string? Note,
        IReadOnlyDictionary<string, MetricObservationValue> MetricValues,
        MeteorologicalSeasonPeriod? SeasonPeriod = null);

    private sealed record ObservationCompleteness(int AvailableObservationCount, int ExpectedObservationCount)
    {
        public static ObservationCompleteness CompleteDay { get; } = new(1, 1);
    }

    private sealed record PreviousDayPeriod<TRecord>(TRecord Record, string Title, int Offset);

    /// <param name="OwnYearValue">The shown period's own value, where it counts towards the average. Only calendar
    /// years have one, because the climate stripe's average covers every year. A year is never ranked against itself.</param>
    private sealed record HistoricalValues(
        List<HistoricalPeriodValue> PeriodValues,
        int? StartYear,
        string? UnavailableReason,
        int MinimumRankSampleSize,
        HistoricalPeriodValue? OwnYearValue = null)
    {
        public List<double?> Values => [.. PeriodValues.Select(x => x.Value)];

        public List<double> FiniteValues => [.. PeriodValues
            .Where(x => x.Value.HasValue && double.IsFinite(x.Value.Value))
            .Select(x => x.Value!.Value)];

        /// <summary>The values behind the historical average and its typical variation.</summary>
        public List<double> ValuesInAverage => OwnYearValue?.Value is { } ownValue && double.IsFinite(ownValue)
            ? [.. FiniteValues, ownValue]
            : FiniteValues;

        public int ComparablePeriodCount => PeriodValues.Count(x => x.Value.HasValue && double.IsFinite(x.Value.Value));

        public bool CanShowHistoricalRecord => ComparablePeriodCount >= 1;

        public bool CanShowHistoricalRange => ComparablePeriodCount >= 2;

        public bool CanShowRank => ComparablePeriodCount >= MinimumRankSampleSize;

        public bool CanShowPercentile => CanShowRank;

        public HistoricalPeriodValue? MaxValue => PeriodValues
            .Where(x => x.Value.HasValue && double.IsFinite(x.Value.Value))
            .OrderByDescending(x => x.Value!.Value)
            .ThenBy(x => x.Year)
            .ThenBy(x => x.OccurredOn)
            .FirstOrDefault();

        public HistoricalPeriodValue? MinValue => PeriodValues
            .Where(x => x.Value.HasValue && double.IsFinite(x.Value.Value))
            .OrderBy(x => x.Value!.Value)
            .ThenBy(x => x.Year)
            .ThenBy(x => x.OccurredOn)
            .FirstOrDefault();
    }

    private sealed record HistoricalPeriodValue(double? Value, short? Year, DateOnly? OccurredOn);

    private sealed record MetricObservationValue(DateOnly? OccurredOn, double? Value);

    private enum PeriodComparisonMode
    {
        DailyDate,
        DailyRange,
    }
}
#pragma warning restore SA1201, SA1204
