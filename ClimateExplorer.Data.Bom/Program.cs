using System.Collections.Concurrent;
using ClimateExplorer.Core;
using ClimateExplorer.Core.Model;
using ClimateExplorer.Data.Bom;
using ClimateExplorer.Data.Downloading.Downloaders;
using ClimateExplorer.Data.Downloading.Extenders;
using ClimateExplorer.Data.Downloading.Models;
using ClimateExplorer.Data.Downloading.Orchestration;
using ClimateExplorer.Data.Downloading.Storage;
using ClimateExplorer.Data.Downloading.Workspace;
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

var acornSatFolder = Path.Combine(Folders.SourceDataFolder, "Temperature", "ACORN-SAT");
AcornSatDownloader.DownloadAndExtractData("acorn_sat_v2.7.0_daily_tmean", Path.Combine(acornSatFolder, "daily_tmean"));
AcornSatDownloader.DownloadAndExtractData("acorn_sat_v2.7.0_daily_tmax", Path.Combine(acornSatFolder, "daily_tmax"));
AcornSatDownloader.DownloadAndExtractData("acorn_sat_v2.7.0_daily_tmin", Path.Combine(acornSatFolder, "daily_tmin"));

await BomLocationsAndStationsMapper.BuildAcornSatLocationsFromMetaDataAsync(Guid.Parse("E5EEA4D6-5FD5-49AB-BF85-144A8921111E"), "_Australia_unadjusted");
await BomLocationsAndStationsMapper.BuildAcornSatAdjustedDataFileMappingAsync(Guid.Parse("b13afcaf-cdbc-4267-9def-9629c8066321"), @"Output\DataFileMapping\DataFileMapping_Australia_unadjusted.json", "_Australia_adjusted");

// Stations to get from Climate Data Online (CDO) instead of BOM's FTP server. The FTP tables are BOM's evapotranspiration
// product, which appears to cover only automatic weather stations, so manually observed stations have no current table.
// The exception is 001019 (Kalumburu): it has an FTP table, but with days missing that CDO has.
// BOM asks automated clients not to use CDO, so add a station only if its FTP table is missing or has gaps like these.
// See docs/notes/2027-01-02-01-bom-stations-without-ftp-tables.md for the reason for each station.
string[] cdoStationIds = ["001019", "010092", "018044", "026026", "034084", "036007", "038003", "056242", "080023", "085072"];

await UpdateStationArchives(cdoStationIds, loggerFactory);

await AppendUnadjustedYearsToAcornSat();

// Fills the years since the last ACORN-SAT release with the unadjusted observations just downloaded, for the series
// ACORN-SAT was no longer adjusting. The files were extracted again above, so a new release replaces these rows.
static async Task AppendUnadjustedYearsToAcornSat()
{
    var definitions = await DataSetDefinition.GetDataSetDefinitions(Path.Combine(Folders.MetaDataFolder, "DataFileMapping"));
    var results = await AcornSatUnadjustedYearAppender.AppendAsync(definitions, Folders.SourceDataFolder, DateOnly.FromDateTime(DateTime.Now));

    foreach (var year in results.Where(x => x.LastYear != null).GroupBy(x => x.LastYear).OrderBy(x => x.Key))
    {
        Console.WriteLine($"{year.Count()} of {results.Count} ACORN-SAT files extended to the end of {year.Key} with unadjusted data.");
    }

    foreach (var reason in results.Where(x => x.LastYear == null).GroupBy(x => x.Decision))
    {
        var description = reason.Key == AcornSatExtensionDecision.Eligible ? "no observations to the end of a year since the release" : reason.Key.ToString();
        Console.WriteLine($"{reason.Count()} ACORN-SAT files not extended ({description}): {string.Join(", ", reason.Select(x => $"{x.StationId} {x.DataType}"))}");
    }
}

// Brings each open station's SourceData\BOM\[station].zip up to date. Most get the days since their last record, from
// BOM's daily tables on its anonymous FTP server; those in cdoStationIds are replaced with their full history from CDO.
// The stations come from the web API's committed metadata, not the Output folder above. Stations that already hold
// yesterday's record are skipped, so an interrupted run can just be started again. Files from CDO are kept in
// download-cache\cdo and reused for 24 hours; delete them to download again sooner.
static async Task UpdateStationArchives(string[] cdoStationIds, ILoggerFactory loggerFactory)
{
    // The web API only looks back 24 months. Look further here, so a station that has fallen behind has no gap.
    const int maximumMonths = 60;

    var sourceFileStore = new DataSetSourceFileStore(Folders.SourceDataFolder);
    using var cdoHttpClient = BomHttpClientFactory.CreateBomHttpClient();
    var ftpDownloader = new BomFtpDataSetDownloader(new BomFtpDailyTableSource(), sourceFileStore, TimeProvider.System, Path.Combine(Folders.MetaDataFolder, "Station"), maximumMonths);
    var cdoLocalCopies = new BomLocalCopies(Path.Combine("download-cache", "cdo"), TimeProvider.System);
    var cdoDownloader = new BomDataSetDownloader(new BomDailyDataClient(cdoHttpClient), delayBetweenDownloads: TimeSpan.FromSeconds(5), cdoLocalCopies);

    var assetResolver = new DataSetSourceAssetResolver(Path.Combine(Folders.MetaDataFolder, "DataFileMapping"));
    var bomAssets = (await assetResolver.ResolveAllAsync(CancellationToken.None)).Where(x => x.DownloaderKey == ftpDownloader.Key).ToList();
    var cdoAssets = bomAssets.Where(x => cdoStationIds.Contains(GetStationId(x))).ToList();

    // Few connections at once, to keep the load on BOM's servers light. CDO gets one, and is left alone after two
    // failures in a row, because that usually means it is blocking us.
    var failures = await Update(bomAssets.Except(cdoAssets), ftpDownloader, maximumConnections: 3, maximumConsecutiveFailures: int.MaxValue);
    failures.AddRange(await Update(cdoAssets, cdoDownloader, maximumConnections: 1, maximumConsecutiveFailures: 2));

    if (failures.Count > 0)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"{failures.Count} stations weren't updated: {string.Join(", ", failures.Order())}. Their archives were left as they were; see YearlyDataUpdateProcess.md.");
        Console.ResetColor();
    }

    async Task<List<string>> Update(IEnumerable<DataSetDownloadRequest> assets, IDataSetDownloader downloader, int maximumConnections, int maximumConsecutiveFailures)
    {
        var coordinator = new DataSetSourceUpdateCoordinator(
            assetResolver,
            new DataSetFreshnessPolicy(TimeProvider.System),
            new DataSetAssetLockProvider(),
            new DataSetDownloadWorkspaceFactory(),
            sourceFileStore,
            new FileDataSetSourceStateStore(Path.Combine("Output", "DataSetSourceState")),
            new DataSetDownloadValidator(),
            [downloader],
            TimeProvider.System,
            loggerFactory.CreateLogger<DataSetSourceUpdateCoordinator>());

        var failed = new ConcurrentBag<string>();
        var consecutiveFailures = 0;
        await Parallel.ForEachAsync(assets, new ParallelOptions { MaxDegreeOfParallelism = maximumConnections }, async (asset, token) =>
        {
            if (Volatile.Read(ref consecutiveFailures) < maximumConsecutiveFailures &&
                await coordinator.EnsureCurrentAsync([asset], forceRefresh: false, permitSourceUpdate: true, token) != null)
            {
                Interlocked.Exchange(ref consecutiveFailures, 0);
                return;
            }

            Interlocked.Increment(ref consecutiveFailures);
            failed.Add(GetStationId(asset));
        });

        return [.. failed];
    }
}

static string GetStationId(DataSetDownloadRequest asset)
{
    return Path.GetFileNameWithoutExtension(asset.RelativePath);
}
