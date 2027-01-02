namespace ClimateExplorer.Web.Client.Services;

using ClimateExplorer.Core.DataPreparation;
using ClimateExplorer.Core.DataPreparation.Model;
using ClimateExplorer.Core.Model;
using static ClimateExplorer.Core.Enums;

// Full calendar years go through the same binning as the climate stripe, so a year has the same mean
// in both, and both leave out the same years for having too many gaps. Averaging the available days
// instead would make a year look warmer for missing some of its winter. A year to date is binned the
// same way, with every year cut off at the same day.
public sealed partial class RecentObservationsCalculator
{
    private static IReadOnlyDictionary<string, List<HistoricalPeriodValue>> BuildYearValues(
        HistoricalDailySeries history,
        DateOnly yearCutOff,
        IReadOnlyList<Metric> metrics)
    {
        var result = new Dictionary<string, List<HistoricalPeriodValue>>();

        // Metrics that read the same daily series (average, highest and lowest maximum, say) share its bins.
        foreach (var series in metrics.GroupBy(x => x.Select))
        {
            var observations = history.Records
                .Select(x => new MetricObservationValue(x.Date, series.Key(x)))
                .Where(x => x.Value.HasValue);

            var completeYears = BinByYear(observations, yearCutOff, YearlyBinningDefaults.RequiredCupDataProportion)
                .Where(x => x.MeetsDataRequirements)
                .ToArray();

            foreach (var metric in series)
            {
                result[metric.Key] = metric.Aggregation == MetricAggregation.Mean
                    ? [.. AggregateMeans(completeYears).Select(x => new HistoricalPeriodValue(x.Value, GetYear(x.Identifier!), null))]
                    : [.. completeYears.Select(x => CreateYearValue(x, metric.Aggregation))];
            }
        }

        return result;
    }

    // The period being shown has a value however many gaps it has; the tile's completeness threshold
    // decides whether it's displayed.
    private static MetricObservationValue AggregateYear(IReadOnlyList<MetricObservationValue> values, DateOnly yearCutOff, MetricAggregation aggregation)
    {
        return aggregation == MetricAggregation.Mean
            ? new MetricObservationValue(null, AggregateMeans(BinByYear(values, yearCutOff, requiredCupDataProportion: 0f)).Single().Value)
            : Aggregate(values, aggregation);
    }

    private static HistoricalPeriodValue CreateYearValue(RawBinWithDataAdequacyFlag year, MetricAggregation aggregation)
    {
        var values = year.Buckets!
            .SelectMany(x => x.Cups!)
            .SelectMany(x => x.DataRecords!)
            .Select(x => new MetricObservationValue(x.Date, x.Value))
            .ToList();
        var aggregate = Aggregate(values, aggregation);

        return new HistoricalPeriodValue(aggregate.Value, GetYear(year.Identifier!), aggregate.OccurredOn);
    }

    private static RawBinWithDataAdequacyFlag[] BinByYear(IEnumerable<MetricObservationValue> observations, DateOnly yearCutOff, float requiredCupDataProportion)
    {
        var records = observations.Select(x => new DataRecord(x.OccurredOn!.Value, x.Value)).ToArray();

        return BinRejector.ApplyBinRejectionRules(
            Binner.ApplyBinningRules(records, BinGranularities.ByYear, YearlyBinningDefaults.CupSize, DataResolution.Daily, yearCutOff),
            requiredCupDataProportion,
            YearlyBinningDefaults.RequiredBucketDataProportion,
            YearlyBinningDefaults.RequiredBinDataProportion);
    }

    private static Bin[] AggregateMeans(RawBinWithDataAdequacyFlag[] years)
    {
        return BinAggregator.AggregateBins(
            years,
            ContainerAggregationFunctions.Mean,
            ContainerAggregationFunctions.Mean,
            ContainerAggregationFunctions.Mean,
            SeriesTransformations.Identity);
    }

    private static short GetYear(BinIdentifier identifier) => ((YearBinIdentifier)identifier).Year;
}
