namespace ClimateExplorer.Web.Client.Services;

using ClimateExplorer.Web.Client.UiModel.RecentObservations;

// Builds, for a given tile period, the population of historical values each metric is
// ranked against - either every prior occurrence of the same calendar date, or every prior
// occurrence of the same date range (a "month", "season", etc.), matched year by year.
public sealed partial class RecentObservationsCalculator
{
    private static IReadOnlyDictionary<string, HistoricalValues> GetHistoricalDailyDateDistributions(
        HistoricalDailySeries history,
        PeriodObservation period,
        IReadOnlyList<Metric> metrics,
        ComparisonEndMode comparisonEndMode,
        int minimumRankSampleSize)
    {
        var sameDate = history.Records
            .Where(x => x.Date.Month == period.StartDate.Month &&
                        x.Date.Day == period.StartDate.Day &&
                        IsEquivalentComparisonYearAllowed(x.Date.Year, period.StartDate.Year, comparisonEndMode))
            .ToList();

        var result = new Dictionary<string, HistoricalValues>();

        foreach (var metric in metrics)
        {
            var values = sameDate
                .Select(x => new HistoricalPeriodValue(metric.Select(x), (short)x.Date.Year, x.Date))
                .Where(x => x.Value.HasValue)
                .ToList();

            result[metric.Key] = new HistoricalValues(
                values,
                history.StartYear,
                values.Count == 0 ? "No comparable historical records are available for this date." : null,
                minimumRankSampleSize);
        }

        return result;
    }

    // Every metric's aggregate for the equivalent of this date range in every year of the history,
    // including the period's own year. Only the month and day of the template dates matter, so the
    // result is the same for e.g. every full calendar year.
    private static IReadOnlyDictionary<string, List<HistoricalPeriodValue>> BuildEquivalentPeriodValues(
        HistoricalDailySeries history,
        DateOnly templateStart,
        DateOnly templateEnd,
        IReadOnlyList<Metric> metrics)
    {
        // Group the equivalent historical years once, then compute every metric's
        // aggregate inside the cached groups (single pass over the history).
        var groups = history.Records
            .Where(x => IsWithinEquivalentRange(x.Date, templateStart, templateEnd))
            .GroupBy(x => GetEquivalentPeriodYear(x.Date, templateStart, templateEnd))
            .Select(group => new EquivalentPeriodGroup(
                group.Key,
                (int)Math.Ceiling(GetEquivalentDayCount(group.Key, templateStart, templateEnd) * MinimumHistoricalCoverage),
                [.. group]))
            .ToList();

        var result = new Dictionary<string, List<HistoricalPeriodValue>>();

        foreach (var metric in metrics)
        {
            var values = new List<HistoricalPeriodValue>();
            foreach (var group in groups)
            {
                var groupValues = group.Records
                    .Select(record => new MetricObservationValue(record.Date, metric.Select(record)))
                    .Where(x => x.Value.HasValue)
                    .ToList();

                if (groupValues.Count >= group.RequiredDays)
                {
                    var aggregate = Aggregate(groupValues, metric.Aggregation);
                    values.Add(new HistoricalPeriodValue(aggregate.Value, (short)group.Year, aggregate.OccurredOn));
                }
            }

            result[metric.Key] = values;
        }

        return result;
    }

    private static bool IsEquivalentComparisonYearAllowed(
        int equivalentPeriodYear,
        int observedPeriodYear,
        ComparisonEndMode comparisonEndMode)
    {
        return comparisonEndMode switch
        {
            ComparisonEndMode.ReferenceDate => equivalentPeriodYear < observedPeriodYear,
            ComparisonEndMode.FullDataset => equivalentPeriodYear != observedPeriodYear,
            _ => throw new NotImplementedException(),
        };
    }

    private static bool IsWithinEquivalentRange(DateOnly date, DateOnly templateStart, DateOnly templateEnd)
    {
        var dateMonthDay = (date.Month * 100) + date.Day;
        var startMonthDay = (templateStart.Month * 100) + templateStart.Day;
        var endMonthDay = (templateEnd.Month * 100) + templateEnd.Day;

        return startMonthDay <= endMonthDay
            ? dateMonthDay >= startMonthDay && dateMonthDay <= endMonthDay
            : dateMonthDay >= startMonthDay || dateMonthDay <= endMonthDay;
    }

    private static int GetEquivalentPeriodYear(DateOnly date, DateOnly templateStart, DateOnly templateEnd)
    {
        var dateMonthDay = (date.Month * 100) + date.Day;
        var startMonthDay = (templateStart.Month * 100) + templateStart.Day;
        var endMonthDay = (templateEnd.Month * 100) + templateEnd.Day;

        if (startMonthDay > endMonthDay && dateMonthDay <= endMonthDay)
        {
            return date.Year - 1;
        }

        return date.Year;
    }

    private static int GetEquivalentDayCount(int year, DateOnly templateStart, DateOnly templateEnd)
    {
        var startDate = CreateEquivalentDate(year, templateStart.Month, templateStart.Day);
        var endYear = IsWithinSameCalendarYear(templateStart, templateEnd) ? year : year + 1;
        var endDate = CreateEquivalentDate(endYear, templateEnd.Month, templateEnd.Day);
        return endDate.DayNumber - startDate.DayNumber + 1;
    }

    private static bool IsWithinSameCalendarYear(DateOnly startDate, DateOnly endDate)
    {
        var startMonthDay = (startDate.Month * 100) + startDate.Day;
        var endMonthDay = (endDate.Month * 100) + endDate.Day;
        return startMonthDay <= endMonthDay;
    }

    private static DateOnly CreateEquivalentDate(int year, int month, int day)
    {
        return new DateOnly(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
    }

    private IReadOnlyDictionary<string, HistoricalValues> GetHistoricalDistributions(
        HistoricalDailySeries history,
        PeriodObservation period,
        IReadOnlyList<Metric> metrics,
        ComparisonEndMode comparisonEndMode,
        int minimumRankSampleSize)
    {
        return period.ComparisonMode == PeriodComparisonMode.DailyDate
            ? GetHistoricalDailyDateDistributions(history, period, metrics, comparisonEndMode, minimumRankSampleSize)
            : GetHistoricalDailyRangeDistributions(history, period, metrics, comparisonEndMode, minimumRankSampleSize);
    }

    private IReadOnlyDictionary<string, HistoricalValues> GetHistoricalDailyRangeDistributions(
        HistoricalDailySeries history,
        PeriodObservation period,
        IReadOnlyList<Metric> metrics,
        ComparisonEndMode comparisonEndMode,
        int minimumRankSampleSize)
    {
        var periodValues = GetOrBuildEquivalentPeriodValues(history, period, metrics);
        var isCalendarYear = IsFullCalendarYear(period.StartDate, period.EndDate);
        var result = new Dictionary<string, HistoricalValues>();

        foreach (var metric in metrics)
        {
            var values = periodValues[metric.Key]
                .Where(x => IsEquivalentComparisonYearAllowed(x.Year!.Value, period.StartDate.Year, comparisonEndMode))
                .ToList();

            result[metric.Key] = new HistoricalValues(
                values,
                history.StartYear,
                values.Count == 0 ? "No comparable historical periods are available for this date range." : null,
                minimumRankSampleSize,
                isCalendarYear ? periodValues[metric.Key].SingleOrDefault(x => x.Year == period.StartDate.Year) : null);
        }

        return result;
    }

    // See the equivalentPeriodValuesCache field for why this is memoized per history instance.
    private IReadOnlyDictionary<string, List<HistoricalPeriodValue>> GetOrBuildEquivalentPeriodValues(
        HistoricalDailySeries history,
        PeriodObservation period,
        IReadOnlyList<Metric> metrics)
    {
        var (templateStart, templateEnd) = (period.StartDate, period.EndDate);
        var cacheForHistory = equivalentPeriodValuesCache.GetOrCreateValue(history);

        // The key needs no period kind: only year tiles start on 1 January and end after that month.
        var key = new EquivalentPeriodCacheKey(templateStart.Month, templateStart.Day, templateEnd.Month, templateEnd.Day);
        if (!cacheForHistory.TryGetValue(key, out var periodValues))
        {
            periodValues = period.Kind == RecentObservationPeriodKind.Year
                ? BuildYearValues(history, templateEnd, metrics)
                : BuildEquivalentPeriodValues(history, templateStart, templateEnd, metrics);
            cacheForHistory[key] = periodValues;
        }

        return periodValues;
    }

    private IReadOnlyDictionary<string, HistoricalValues> GetOrBuildHistoricalDistributions(
        HistoricalDailySeries history,
        PeriodObservation period,
        IReadOnlyList<Metric> metrics,
        ComparisonEndMode comparisonEndMode,
        int minimumRankSampleSize)
    {
        var cacheForHistory = historicalDistributionsCache.GetOrCreateValue(history);
        var key = new HistoricalDistributionCacheKey(period.Kind, period.StartDate, period.EndDate, comparisonEndMode, minimumRankSampleSize);
        if (!cacheForHistory.TryGetValue(key, out var distributions))
        {
            distributions = GetHistoricalDistributions(history, period, metrics, comparisonEndMode, minimumRankSampleSize);
            cacheForHistory[key] = distributions;
        }

        return distributions;
    }
}
