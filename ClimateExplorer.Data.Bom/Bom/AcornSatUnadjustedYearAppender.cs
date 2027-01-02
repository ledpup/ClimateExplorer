using System.Globalization;
using System.Text;
using ClimateExplorer.Core.InputOutput;
using ClimateExplorer.Core.Model;
using ClimateExplorer.Data.Downloading.Extenders;
using static ClimateExplorer.Core.Enums;

namespace ClimateExplorer.Data.Bom;

/// <summary>
/// Fills the years since the last ACORN-SAT release with BOM's unadjusted observations, so the annual update doesn't
/// have to wait for the next release. A series is only extended when ACORN-SAT was no longer adjusting it, by the same
/// check <c>/climate-record</c> uses (<see cref="AcornSatRecordExtender"/>), and only with whole calendar years.
/// </summary>
/// <remarks>
/// Run it on freshly extracted ACORN-SAT files. Each run of this project extracts the release again, which discards
/// the rows appended last time, so they're always compared with, and replaced by, what BOM has now.
/// </remarks>
public static class AcornSatUnadjustedYearAppender
{
    private static readonly Guid AcornSatDataSetId = Guid.Parse("b13afcaf-cdbc-4267-9def-9629c8066321");
    private static readonly Guid UnadjustedDataSetId = Guid.Parse("E5EEA4D6-5FD5-49AB-BF85-144A8921111E");

    /// <summary>Extends every ACORN-SAT file below <paramref name="sourceDataFolder"/> that is eligible.</summary>
    /// <param name="dataSetDefinitions">The definitions, with their data file mappings.</param>
    /// <param name="sourceDataFolder">The folder holding <c>Temperature\ACORN-SAT</c> and <c>BOM</c>.</param>
    /// <param name="today">The current date. Its year is never appended, because it isn't complete.</param>
    public static async Task<List<AcornSatAppendResult>> AppendAsync(IReadOnlyList<DataSetDefinition> dataSetDefinitions, string sourceDataFolder, DateOnly today)
    {
        var acornSat = dataSetDefinitions.Single(x => x.Id == AcornSatDataSetId);
        var unadjusted = dataSetDefinitions.Single(x => x.Id == UnadjustedDataSetId);
        var unadjustedMappings = unadjusted.DataLocationMapping!.LocationIdToDataFileMappings;

        List<AcornSatAppendResult> results = [];
        foreach (var (locationId, acornSatStations) in acornSat.DataLocationMapping!.LocationIdToDataFileMappings)
        {
            var acornSatStation = acornSatStations.SingleOrDefault(x => !string.IsNullOrWhiteSpace(x.Id));
            if (acornSatStation == null)
            {
                continue;
            }

            // The open station is the one still reporting. Closed ones only matter for the location's earlier history.
            var openStation = unadjustedMappings.GetValueOrDefault(locationId)?
                .SingleOrDefault(x => !string.IsNullOrWhiteSpace(x.Id) && x.EndDate == null);

            foreach (var acornSatMeasurement in acornSat.MeasurementDefinitions!)
            {
                var unadjustedMeasurement = unadjusted.MeasurementDefinitions!.Single(x => x.DataType == acornSatMeasurement.DataType);
                results.Add(await AppendAsync(acornSatMeasurement, acornSatStation, unadjustedMeasurement, openStation, sourceDataFolder, today));
            }
        }

        return results;
    }

    /// <summary>
    /// The last year that can be filled: the observations must run to the end of it. Without that, a station that has
    /// closed, or that couldn't be downloaded, would get a part year that looks like a whole one.
    /// </summary>
    public static int? GetLastWholeYear(IReadOnlyList<DataRecord> overlayRecords, DateOnly today)
    {
        if (overlayRecords.Count == 0)
        {
            return null;
        }

        var lastDate = overlayRecords.Max(x => x.Date!.Value);
        var lastYear = Math.Min(today.Year - 1, lastDate is { Month: 12, Day: 31 } ? lastDate.Year : lastDate.Year - 1);

        return overlayRecords.Any(x => x.Date!.Value.Year == lastYear) ? lastYear : null;
    }

    private static async Task<AcornSatAppendResult> AppendAsync(
        MeasurementDefinition acornSatMeasurement,
        DataFileFilterAndAdjustment acornSatStation,
        MeasurementDefinition unadjustedMeasurement,
        DataFileFilterAndAdjustment? openStation,
        string sourceDataFolder,
        DateOnly today)
    {
        // The web API reads these files from ACORN-SAT.zip. Here they are loose, under the same relative paths.
        var fileFormat = $"Temperature/ACORN-SAT/{acornSatMeasurement.DataFileSource.ArchiveEntryPathFormat}";
        var looseMeasurement = new MeasurementDefinition
        {
            DataType = acornSatMeasurement.DataType,
            UnitOfMeasure = acornSatMeasurement.UnitOfMeasure,
            DataResolution = acornSatMeasurement.DataResolution,
            DataRowRegEx = acornSatMeasurement.DataRowRegEx,
            NullValue = acornSatMeasurement.NullValue,
            DataFileSource = new DataFileSourceDefinition { FilePathFormat = fileFormat },
        };

        var acornSatRecords = await DataReaderFunctions.GetDataRecords(looseMeasurement, [acornSatStation], sourceDataFolder);
        var unadjustedRecords = openStation == null
            ? null
            : await DataReaderFunctions.GetDataRecords(unadjustedMeasurement, [openStation], sourceDataFolder);

        var extension = AcornSatRecordExtender.Extend(acornSatRecords, unadjustedRecords, acornSatStation.Id, openStation?.Id, today);
        var lastYear = GetLastWholeYear(extension.OverlayRecords, today);
        if (lastYear != null)
        {
            var filePath = Path.Combine(sourceDataFolder, fileFormat.Replace("[station]", acornSatStation.Id));
            await File.AppendAllTextAsync(filePath, BuildRows(extension, lastYear.Value));
        }

        return new AcornSatAppendResult(acornSatStation.Id, acornSatMeasurement.DataType, extension.Decision, lastYear);
    }

    // The release's own format: a row for every date, with nothing for the value when there is no observation.
    private static string BuildRows(AcornSatRecordExtensionResult extension, int lastYear)
    {
        var values = extension.OverlayRecords.ToDictionary(x => x.Date!.Value, x => x.Value);
        var rows = new StringBuilder();
        for (var date = extension.LatestAcornSatDate!.Value.AddDays(1); date.Year <= lastYear; date = date.AddDays(1))
        {
            rows.Append(CultureInfo.InvariantCulture, $"{date:yyyy-MM-dd},{values.GetValueOrDefault(date)},,\r\n");
        }

        return rows.ToString();
    }
}

/// <summary>What happened to one ACORN-SAT file. <paramref name="LastYear"/> is the last year appended, or null if none was.</summary>
public sealed record AcornSatAppendResult(string StationId, DataType DataType, AcornSatExtensionDecision Decision, int? LastYear);
