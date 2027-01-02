namespace ClimateExplorer.Web.UnitTests;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ClimateExplorer.Core.DataPreparation;
using ClimateExplorer.Core.Model;
using ClimateExplorer.Web.Client.Services;
using ClimateExplorer.Web.Client.UiModel.RecentObservations;
using ClimateExplorer.WebApiClient.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using static ClimateExplorer.Core.Enums;

/// <summary>A calendar year tile must show the same mean and anomaly as the climate stripe does for that year.</summary>
[TestClass]
public class RecentObservationsCalendarYearTests
{
    private static readonly DateOnly LastDay = new(2026, 12, 31);

    [TestMethod]
    public async Task Calculate_YearMissingWinterDays_MatchesClimateStripe()
    {
        // Four missing days in each of several winter cups is few enough for the year to count.
        var records = CreateRecords(2015, date => date.Year != 2026 || date.Month is not (6 or 7) || date.Day % 14 > 3);
        var stripe = GetStripeYears(records);

        var tile = await GetYearTile(records, 2026);

        var average = GetAverageMetric(tile);
        Assert.AreEqual(stripe[2026], average.CurrentValue!.Value, 1e-9);
        Assert.AreEqual(stripe.Values.Average(), average.HistoricalAverage!.Value, 1e-9);
        Assert.AreEqual(stripe[2026] - stripe.Values.Average(), average.Anomaly!.Value, 1e-9);
        Assert.AreEqual(average.Anomaly.Value, tile.Stats.Single(x => x.Label == "Anomaly").AnomalyValue!.Value, 1e-9);

        // The plain average of the days that have data is noticeably warmer.
        Assert.IsGreaterThan(stripe[2026] + 0.05, records.Where(x => x.Year == 2026).Average(x => x.Value!.Value));
    }

    [TestMethod]
    public async Task Calculate_YearWithTwoWeekGap_IsLeftOutOfComparison()
    {
        // 351 of 365 days is over 90% of the year, but a whole cup is empty.
        var records = CreateRecords(2015, date => date.Year != 2018 || date.DayOfYear is < 155 or > 168);

        var tile = await GetYearTile(records, 2026);

        Assert.IsFalse(GetStripeYears(records).ContainsKey(2018));
        Assert.AreEqual(10, tile.ComparablePeriodCount);
        Assert.IsTrue(tile.MetricGroups.SelectMany(x => x.Metrics).All(x => x.ComparablePeriodCount == 10));
    }

    [TestMethod]
    public async Task Calculate_ShownYearWithTwoWeekGap_HasValueButIsNotInAverage()
    {
        var records = CreateRecords(2015, date => date.Year != 2026 || date.DayOfYear is < 155 or > 168);
        var stripe = GetStripeYears(records);

        var average = GetAverageMetric(await GetYearTile(records, 2026));

        Assert.IsFalse(stripe.ContainsKey(2026));
        Assert.IsNotNull(average.CurrentValue);
        Assert.AreEqual(stripe.Values.Average(), average.HistoricalAverage!.Value, 1e-9);
    }

    [TestMethod]
    public async Task Calculate_UpToViewDate_AverageStopsAtShownYear()
    {
        var records = CreateRecords(2010, _ => true);
        var stripe = GetStripeYears(records);

        var tile = await GetYearTile(records, 2024, ComparisonEndMode.ReferenceDate);

        Assert.AreEqual(14, tile.ComparablePeriodCount);
        Assert.AreEqual(stripe.Where(x => x.Key <= 2024).Average(x => x.Value), GetAverageMetric(tile).HistoricalAverage!.Value, 1e-9);
    }

    [TestMethod]
    public async Task Calculate_CalendarYearDailyExtremes_KeepTheirDates()
    {
        var records = CreateRecords(2015, _ => true);
        records.Single(x => x.Date == new DateOnly(2020, 1, 20)).Value = 60d;

        var tile = await GetYearTile(records, 2026);
        var highest = tile.MetricGroups.Single(x => x.Key == MetricGroupKey.DailyRankings).Metrics.Single(x => x.Label == "Highest daily maximum");

        Assert.AreEqual(new DateOnly(2020, 1, 20), highest.RecordHigh!.Date);
    }

    private static async Task<RecentObservationTileViewModel> GetYearTile(List<DataRecord> records, int year, ComparisonEndMode comparisonEndMode = ComparisonEndMode.FullDataset)
    {
        // Maximum and minimum are the same series, so the daily mean is too.
        var dataService = new Mock<IDataService>();
        dataService
            .Setup(x => x.GetClimateRecords(It.IsAny<Guid>(), It.IsAny<DataType>(), It.IsAny<DataAdjustment?>(), It.IsAny<bool>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<bool>(), It.IsAny<int?>()))
            .ReturnsAsync(new ClimateRecordsResponse { DataResolution = DataResolution.Daily, Records = records });
        var dataSet = await new RecentObservationsDataProvider(dataService.Object).LoadTemperatureData(
            new Location { Id = Guid.NewGuid(), Name = "Canberra", CountryCode = "AU", Coordinates = new Coordinates(-35.3, 149.2) });

        var result = new RecentObservationsCalculator().Calculate(
            -35.3,
            dataSet,
            new RecentObservationsOptions
            {
                ComparisonEndMode = comparisonEndMode,
                PreviousDayCount = 1,
                PreviousMonthCount = 0,
                PreviousSeasonCount = 0,
                PreviousYearCount = LastDay.Year - year,
            });

        return result.Tiles.Single(x => x.PeriodKind == RecentObservationPeriodKind.Year && x.PeriodStartDate.Year == year);
    }

    private static RecentObservationVariationViewModel GetAverageMetric(RecentObservationTileViewModel tile)
    {
        return tile.ExpandedTabs.OfType<RecentObservationAverageTabViewModel>().Single().Metrics.Single(x => x.Label == "Mean");
    }

    // The settings ClimateDataHelper asks the API to build the climate stripe with.
    private static Dictionary<int, double> GetStripeYears(List<DataRecord> records)
    {
        var request = new PostDataSetsRequestBody
        {
            BinningRule = BinGranularities.ByYear,
            BinAggregationFunction = ContainerAggregationFunctions.Mean,
            BucketAggregationFunction = ContainerAggregationFunctions.Mean,
            CupAggregationFunction = ContainerAggregationFunctions.Mean,
            CupSize = YearlyBinningDefaults.CupSize,
            RequiredCupDataProportion = YearlyBinningDefaults.RequiredCupDataProportion,
            RequiredBucketDataProportion = YearlyBinningDefaults.RequiredBucketDataProportion,
            RequiredBinDataProportion = YearlyBinningDefaults.RequiredBinDataProportion,
        };

        return new DataSetBuilder().BuildDataSetFromDataRecords([.. records], DataResolution.Daily, request)
            .Where(x => x.Value.HasValue)
            .ToDictionary(x => (int)((YearBinIdentifier)BinIdentifier.Parse(x.BinId!)).Year, x => x.Value!.Value);
    }

    // Southern hemisphere seasons, warming a little each year.
    private static List<DataRecord> CreateRecords(int startYear, Func<DateOnly, bool> include)
    {
        List<DataRecord> records = [];
        for (var date = new DateOnly(startYear, 1, 1); date <= LastDay; date = date.AddDays(1))
        {
            if (include(date))
            {
                records.Add(new DataRecord(date, 13d + (8d * Math.Cos((date.DayOfYear - 20) * 2d * Math.PI / 365d)) + ((date.Year - startYear) * 0.03)));
            }
        }

        return records;
    }
}
