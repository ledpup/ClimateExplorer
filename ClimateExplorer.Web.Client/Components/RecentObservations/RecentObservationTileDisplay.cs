namespace ClimateExplorer.Web.Client.Components.RecentObservations;

using ClimateExplorer.Core.Calculators;
using ClimateExplorer.Web.Client.UiModel.RecentObservations;
using ClimateExplorer.Web.UiLogic;

internal static class RecentObservationTileDisplay
{
    public static string StatusClass(RecentObservationRecordStatus status) => status switch
    {
        RecentObservationRecordStatus.NewRecord => "new",
        RecentObservationRecordStatus.EqualRecord => "equal",
        _ => "none",
    };

    public static string PeriodIconClass(RecentObservationTileViewModel tile) => tile.PeriodKind switch
    {
        RecentObservationPeriodKind.Daily => "fa-calendar-day",
        RecentObservationPeriodKind.LatestSevenDays => "fa-calendar-week",
        RecentObservationPeriodKind.Month => "fa-calendar-days",
        RecentObservationPeriodKind.Season => SeasonIconClass(tile.Season),
        _ => "fa-calendar",
    };

    public static string FormatCurrentMetricDate(DateLabels dateLabels, DateOnly date)
    {
        return dateLabels.ShortDayMonth(date);
    }

    public static string FormatDayRecordOccurrence(DateLabels dateLabels, RecentObservationMetricRecordViewModel record)
    {
        return record.Date.HasValue
            ? $" · {dateLabels.ShortDayMonthYear(record.Date.Value)}"
            : FormatPeriodRecordOccurrence(record);
    }

    public static string FormatPeriodRecordOccurrence(RecentObservationMetricRecordViewModel record)
    {
        return record.Year is not null ? $" ({record.Year})" : string.Empty;
    }

    private static string SeasonIconClass(MeteorologicalSeason? season) => season switch
    {
        MeteorologicalSeason.Winter => "fa-snowflake",
        MeteorologicalSeason.Spring => "fa-seedling",
        MeteorologicalSeason.Summer => "fa-sun",
        MeteorologicalSeason.Autumn => "fa-leaf",
        _ => "fa-calendar",
    };
}
