namespace ClimateExplorer.Core.DataPreparation.Model;

using System.Globalization;
using ClimateExplorer.Core.Model;
using static ClimateExplorer.Core.Enums;

public static class Binner
{
    /// <param name="yearCutOff">For daily data binned by year, the day to end every year on, so that a year to date can
    /// be compared with the same part of other years. Later records are ignored. Only its month and day matter.</param>
    public static RawBin[] ApplyBinningRules(DataRecord[] dataRecords, BinGranularities binningRule, int cupSize, DataResolution dataResolution, DateOnly? yearCutOff = null)
    {
        if (yearCutOff.HasValue && (binningRule != BinGranularities.ByYear || dataResolution != DataResolution.Daily))
        {
            throw new ArgumentException("Only daily data binned by year can be cut off.", nameof(yearCutOff));
        }

        // Every record in a year has the same identifier, so build each one once.
        var yearIdentifiers = new Dictionary<short, BinIdentifier>();

        var dataRecordsByBinId =
            dataRecords
            .ToLookup(x => binningRule == BinGranularities.ByYear ? GetYearBinIdentifier(x.Year, yearIdentifiers) : GetBinIdentifier(x, binningRule));

        return
            dataRecordsByBinId
            .Select(
                x =>
                new RawBin()
                {
                    Identifier = x.Key,
                    Buckets = BuildBucketsForBin(binningRule, x, cupSize, dataResolution, yearCutOff),
                })
            .ToArray();
    }

    // This presumes that weeks start with Monday.
    // Week 1 is the 1st week of the year with a Thursday in it.
    public static int GetIso8601WeekOfYear(DateTime time)
    {
        // Seriously cheat.  If its Monday, Tuesday or Wednesday, then it'll
        // be the same week# as whatever Thursday, Friday or Saturday are,
        // and we always get those right
        DayOfWeek day = CultureInfo.InvariantCulture.Calendar.GetDayOfWeek(time);
        if (day >= DayOfWeek.Monday && day <= DayOfWeek.Wednesday)
        {
            time = time.AddDays(3);
        }

        // Return the week of our adjusted day
        return CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(time, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
    }

    private static Bucket[] BuildBucketsForBin(
        BinGranularities binningRule,
        IGrouping<BinIdentifier, DataRecord> bin,
        int cupSize,
        DataResolution dataResolution,
        DateOnly? yearCutOff)
    {
        switch (binningRule)
        {
            case BinGranularities.ByYear:
            case BinGranularities.ByYearAndMonth:
            case BinGranularities.ByYearAndWeek:
                return BuildBucketsForGaplessBin(bin, cupSize, dataResolution, yearCutOff);

            case BinGranularities.ByMonthOnly:
                return BuildBucketsForMonth(bin, cupSize, dataResolution);

            case BinGranularities.ByDayOnly:
                return BuildBucketsForDay(bin, cupSize, dataResolution);

            case BinGranularities.BySouthernHemisphereTemperateSeasonOnly:
                return BuildBucketsForSouthernHemisphereTemperateSeason(bin, cupSize, dataResolution);

            case BinGranularities.BySouthernHemisphereTropicalSeasonOnly:
                return BuildBucketsForSouthernHemisphereTropicalSeason(bin, cupSize, dataResolution);

            default:
                throw new NotImplementedException($"BinningRule {binningRule}");
        }
    }

    private static Bucket[] BuildBucketsForMonth(
        IGrouping<BinIdentifier, DataRecord> bin,
        int cupSize,
        DataResolution dataResolution)
    {
        // Bin is month
        // Bucket is year + month
        // Cup is a CupSize segment of bucket
        var binIdentifier = bin.Key as MonthOnlyBinIdentifier;

        List<Bucket> buckets = [];

        var dataRecordsByMonth = bin.GroupBy(x => new { x.Year, x.Month });

        foreach (var group in dataRecordsByMonth)
        {
            var firstDayInMonth = new DateOnly(group.Key.Year, group.Key.Month!.Value, 1);
            var lastDayInMonth = DateHelpers.GetLastDayInMonth(group.Key.Year, group.Key.Month.Value);

            switch (dataResolution)
            {
                case DataResolution.Daily:
                    buckets.Add(
                        new Bucket
                        {
                            Cups =
                                BuildCupsForDataRecordRange(
                                    firstDayInMonth,
                                    lastDayInMonth,
                                    group.ToArray(),
                                    cupSize)
                                .ToArray(),
                        });
                    break;
                case DataResolution.Monthly:
                    buckets.Add(
                        new Bucket
                        {
                            Cups =
                                [
                                    new Cup
                                    {
                                        FirstDayInCup = firstDayInMonth,
                                        LastDayInCup = lastDayInMonth,
                                        DataRecords = group.ToArray(),
                                        ExpectedDataRecordsInCup = 1,
                                    },
                                ],
                        });
                    break;
                default:
                    throw new Exception($"Cannot convert underlying data at resolution {dataResolution} into bins at monthly level");
            }
        }

        return buckets.ToArray();
    }

    private static Bucket[] BuildBucketsForDay(
        IGrouping<BinIdentifier, DataRecord> bin,
        int cupSize,
        DataResolution dataResolution)
    {
        // Bin is day (month+day)
        // Bucket is year + month + day
        // Cup is a single data record for that day
        List<Bucket> buckets = [];

        var dataRecordsByDay = bin.GroupBy(x => new { x.Year, x.Month, x.Day });

        foreach (var group in dataRecordsByDay)
        {
            var dayDate = new DateOnly(group.Key.Year, group.Key.Month!.Value, group.Key.Day!.Value);

            switch (dataResolution)
            {
                case DataResolution.Daily:
                    buckets.Add(
                        new Bucket
                        {
                            Cups =
                                [
                                    new Cup
                                    {
                                        FirstDayInCup = dayDate,
                                        LastDayInCup = dayDate,
                                        DataRecords = group.ToArray(),
                                        ExpectedDataRecordsInCup = 1,
                                    },
                                ],
                        });
                    break;
                default:
                    throw new Exception($"Cannot convert underlying data at resolution {dataResolution} into bins at day-only level");
            }
        }

        return buckets.ToArray();
    }

    private static Bucket[] BuildBucketsForSouthernHemisphereTemperateSeason(
        IGrouping<BinIdentifier, DataRecord> bin,
        int cupSize,
        DataResolution dataResolution)
    {
        // Bin is temperate season
        // Bucket is year + temperate season
        // Cup is a cupSize segment of bucket
        var binIdentifier = bin.Key as SouthernHemisphereTemperateSeasonOnlyBinIdentifier;

        List<Bucket> buckets = [];

        var dataRecordsBySeasonOccurrence = bin.GroupBy(x => DateHelpers.GetSouthernHemisphereTemperateSeasonAndYear(x.Year, x.Month!.Value));

        foreach (var seasonOccurrence in dataRecordsBySeasonOccurrence)
        {
            buckets.Add(
                new Bucket
                {
                    Cups =
                        BuildCupsForDataRecordRange(
                            DateHelpers.GetFirstDayInTemperateSeasonOccurrence(seasonOccurrence.Key),
                            DateHelpers.GetLastDayInTemperateSeasonOccurrence(seasonOccurrence.Key),
                            seasonOccurrence.ToArray(),
                            cupSize)
                        .ToArray(),
                });
        }

        return buckets.ToArray();
    }

    private static Bucket[] BuildBucketsForSouthernHemisphereTropicalSeason(
        IGrouping<BinIdentifier, DataRecord> bin,
        int cupSize,
        DataResolution dataResolution)
    {
        // Bin is tropical season
        // Bucket is year + temperate season
        // Cup is a cupSize segment of bucket
        var binIdentifier = bin.Key as SouthernHemisphereTropicalSeasonOnlyBinIdentifier;

        List<Bucket> buckets = [];

        var dataRecordsBySeasonOccurrence = bin.GroupBy(x => DateHelpers.GetSouthernHemisphereTropicalSeasonAndYear(x.Year, x.Month!.Value));

        foreach (var seasonOccurrence in dataRecordsBySeasonOccurrence)
        {
            buckets.Add(
                new Bucket
                {
                    Cups =
                        BuildCupsForDataRecordRange(
                            DateHelpers.GetFirstDayInTropicalSeasonOccurrence(seasonOccurrence.Key),
                            DateHelpers.GetLastDayInTropicalSeasonOccurrence(seasonOccurrence.Key),
                            seasonOccurrence.ToArray(),
                            cupSize)
                        .ToArray(),
                });
        }

        return buckets.ToArray();
    }

    private static IEnumerable<Cup> BuildMonthlyCupsForMonthlyData(
        DateOnly firstDay,
        DateOnly lastDay,
        DataRecord[] records)
    {
        var cupSegments =
            DateHelpers.DivideDateSpanIntoMonthSegments(firstDay, lastDay);

        var cups =
            cupSegments
            .Select(
                x =>
                new Cup
                {
                    FirstDayInCup = x.Start,
                    LastDayInCup = x.End,
                    DataRecords = records.Where(y => DataRecordFallsInInclusiveRange(y, x.Start, x.End)).ToArray(),
                    ExpectedDataRecordsInCup = 1,
                });

        return cups;
    }

    private static IEnumerable<Cup> BuildYearlyCupsForYearlyData(
    DateOnly firstDay,
    DateOnly lastDay,
    DataRecord[] records)
    {
        var cups =
            records
            .Select(
                x =>
                new Cup
                {
                    FirstDayInCup = firstDay,
                    LastDayInCup = lastDay,
                    DataRecords = [x],
                    ExpectedDataRecordsInCup = 1,
                });

        return cups;
    }

    private static IEnumerable<Cup> BuildCupsForDataRecordRange(
        DateOnly firstDay,
        DateOnly lastDay,
        DataRecord[] records,
        int cupSize)
    {
        var cupSegments =
            DateHelpers.DivideDateSpanIntoSegmentsWithIncompleteFinalSegmentAddedToFinalSegment(
                firstDay,
                lastDay,
                cupSize);

        // Every segment is cupSize days long except the last, which also takes any days left over.
        var recordsBySegment =
            records
            .Select(x => (Record: x, Day: new DateOnly(x.Year, x.Month ?? 1, x.Day ?? 1)))
            .Where(x => x.Day >= firstDay && x.Day <= lastDay)
            .ToLookup(x => Math.Min((x.Day.DayNumber - firstDay.DayNumber) / cupSize, cupSegments.Length - 1), x => x.Record);

        var cups =
            cupSegments
            .Select(
                (x, index) =>
                new Cup
                {
                    FirstDayInCup = x.Start,
                    LastDayInCup = x.End,
                    DataRecords = recordsBySegment[index].ToArray(),
                    ExpectedDataRecordsInCup = DateHelpers.CountDaysInRange(x.Start, x.End),
                });

        return cups;
    }

    private static Bucket[] BuildBucketsForGaplessBin(
        IGrouping<BinIdentifier, DataRecord> bin,
        int cupSize,
        DataResolution dataResolution,
        DateOnly? yearCutOff)
    {
        var binIdentifier = bin.Key as BinIdentifierForGaplessBin;

        if (binIdentifier == null)
        {
            throw new Exception($"Cannot treat BinIdentifier of type {bin.Key.GetType().Name} as a {nameof(BinIdentifierForGaplessBin)}");
        }

        // For gapless bins, buckets and cups are the same size - we just build cups covering the bin, and assign each cup to one bucket.
        IEnumerable<Cup> cups;

        switch (dataResolution)
        {
            case DataResolution.Daily:
                // If the underlying data is daily resolution, we honour the cup size
                cups =
                    BuildCupsForDataRecordRange(
                        binIdentifier.FirstDayInBin,
                        yearCutOff.HasValue ? GetCutOffInYear(binIdentifier.FirstDayInBin.Year, yearCutOff.Value) : binIdentifier.LastDayInBin,
                        bin.ToArray(),
                        cupSize);

                break;

            case DataResolution.Monthly:
                // If the underlying data is monthly resolution, we create one cup per month in the bin
                cups = BuildMonthlyCupsForMonthlyData(binIdentifier.FirstDayInBin, binIdentifier.LastDayInBin, bin.ToArray());
                break;

            case DataResolution.Yearly:
                cups = BuildYearlyCupsForYearlyData(new DateOnly(binIdentifier.FirstDayInBin.Year, 1, 1), binIdentifier.LastDayInBin, bin.ToArray());
                break;

            default:
                throw new NotImplementedException($"DataResolution {dataResolution}");
        }

        var buckets =
            cups
            .Select(
                x =>
                new Bucket
                {
                    FirstDayInBucket = x.FirstDayInCup,
                    LastDayInBucket = x.LastDayInCup,
                    Cups = [x],
                })
            .ToArray();

        return buckets;
    }

    // 29 February becomes the 28th in years that don't have one.
    private static DateOnly GetCutOffInYear(int year, DateOnly cutOff)
    {
        return new DateOnly(year, cutOff.Month, Math.Min(cutOff.Day, DateTime.DaysInMonth(year, cutOff.Month)));
    }

    private static bool DataRecordFallsInInclusiveRange(DataRecord dr, DateOnly start, DateOnly end)
    {
        DateOnly d = new(dr.Year, dr.Month ?? 1, dr.Day ?? 1);

        return d >= start && d <= end;
    }

    private static BinIdentifier GetYearBinIdentifier(short year, Dictionary<short, BinIdentifier> yearIdentifiers)
    {
        if (!yearIdentifiers.TryGetValue(year, out var identifier))
        {
            identifier = new YearBinIdentifier(year);
            yearIdentifiers[year] = identifier;
        }

        return identifier;
    }

    private static BinIdentifier GetBinIdentifier(DataRecord dp, BinGranularities binningRule)
    {
        // TODO: Identifiers other than years are still allocated once per data record. They could be re-used in the same way.
        return binningRule switch
        {
            BinGranularities.ByYear => new YearBinIdentifier(dp.Year),
            BinGranularities.ByYearAndMonth => new YearAndMonthBinIdentifier(dp.Year, dp.Month!.Value),
            BinGranularities.ByYearAndWeek => new YearAndWeekBinIdentifier(dp.Year, (short)GetIso8601WeekOfYear(new DateTime(dp.Year, dp.Month!.Value, dp.Day!.Value))),
            BinGranularities.ByYearAndDay => new YearAndDayBinIdentifier(dp.Year, dp.Month!.Value, dp.Day!.Value),
            BinGranularities.ByMonthOnly => new MonthOnlyBinIdentifier(dp.Month!.Value),
            BinGranularities.ByDayOnly => new DayOnlyBinIdentifier(dp.Month!.Value, dp.Day!.Value),
            BinGranularities.BySouthernHemisphereTemperateSeasonOnly => new SouthernHemisphereTemperateSeasonOnlyBinIdentifier(DateHelpers.GetSouthernHemisphereTemperateSeasonForMonth(dp.Month!.Value)),
            BinGranularities.BySouthernHemisphereTropicalSeasonOnly => new SouthernHemisphereTropicalSeasonOnlyBinIdentifier(DateHelpers.GetSouthernHemisphereTropicalSeasonForMonth(dp.Month!.Value)),
            _ => throw new NotImplementedException($"BinningRule {binningRule}"),
        };
    }
}
