using ClimateExplorer.Core;
using ClimateExplorer.Data.Bom;
using ClimateExplorer.Data.Downloading.Downloaders;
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

await TopUpStationArchives(loggerFactory);

// Appends the days since each open station's last record to SourceData\BOM\[station].zip, from BOM's daily tables on
// its anonymous FTP server. The stations come from the web API's committed metadata, not the Output folder above.
// Stations that already hold yesterday's record are skipped, so an interrupted run can just be started again.
static async Task TopUpStationArchives(ILoggerFactory loggerFactory)
{
    // The web API only looks back 24 months. Look further here, so a station that has fallen behind has no gap.
    const int maximumMonths = 60;

    var timeProvider = TimeProvider.System;
    var assetResolver = new DataSetSourceAssetResolver(Path.Combine(Folders.MetaDataFolder, "DataFileMapping"));
    var sourceFileStore = new DataSetSourceFileStore(Folders.SourceDataFolder);
    var coordinator = new DataSetSourceUpdateCoordinator(
        assetResolver,
        new DataSetFreshnessPolicy(timeProvider),
        new DataSetAssetLockProvider(),
        new DataSetDownloadWorkspaceFactory(),
        sourceFileStore,
        new FileDataSetSourceStateStore(Path.Combine("Output", "DataSetSourceState")),
        new DataSetDownloadValidator(),
        [new BomFtpDataSetDownloader(new BomFtpDailyTableSource(), sourceFileStore, timeProvider, Path.Combine(Folders.MetaDataFolder, "Station"), maximumMonths)],
        timeProvider,
        loggerFactory.CreateLogger<DataSetSourceUpdateCoordinator>());

    // Only the BOM downloader is registered, so the refresher skips every other dataset. It isn't given a logger,
    // because it would log a line for each one. Few connections at once, to keep the load on BOM's server light.
    var refresher = new DataSetBatchRefresher(assetResolver, coordinator, maxDegreeOfParallelism: 3);

    try
    {
        await refresher.RefreshAllAsync(forceRefresh: false);
    }
    catch (InvalidOperationException ex)
    {
        // Thrown after every station has been tried. Some stations have no FTP table, so failures are expected.
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"{ex.Message}. These archives were left as they were; see YearlyDataUpdateProcess.md.");
        Console.ResetColor();
    }
}
