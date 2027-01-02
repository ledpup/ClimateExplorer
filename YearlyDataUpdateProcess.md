# Introduction

ClimateExplorer data is updated yearly, usually from mid-January. All data is sourced from the internet. This file describes the update process to retrieve the data for the previous year. The process is broken-down into three sections, though they could be executed as one batch. Building and running ClimateExplorer.DataPipeline will get all the updated data into the web API as ZIP files. The long-term cache can then be re-generated (ClimateExplorer.CachingTool) as the final step.

## Update regional and global data:

1. Run **ClimateExplorer.Data.Misc**
1. Manually update latest CO2 reported emissions file (it doesn't have a fixed URL, unfortunately). Go to https://zenodo.org/records/10562476 to find the latest file.
1. Build **ClimateExplorer.DataPipeline** (zips up the updated data folders, residing in ClimateExplorer.SourceData, and moves them to ClimateExplorer.WebApi)

## Update BOM data:

1. If a new version of ACORN-SAT has been released, update the version number for the FTP download in the AcornSatDownloader.DownloadAndExtractData function in ClimateExplorer.Data.Bom
1. Run **ClimateExplorer.Data.Bom**. It downloads ACORN-SAT, then adds the days since each open station's last record to ClimateExplorer.SourceData/BOM/[station].zip (temperature including the mean, rainfall and solar radiation), from BOM's daily tables on its anonymous FTP server. Ten stations have their archives replaced with a full download from Climate Data Online instead (`cdoStationIds` in Program.cs). Nine of them have no current FTP table, and the tenth, 001019 (Kalumburu), has one with days missing; see [why some BOM stations have no FTP daily table](docs/notes/2027-01-02-01-bom-stations-without-ftp-tables.md). If it's interrupted, run it again: stations that are already up to date are skipped, and files from Climate Data Online are reused for 24 hours (delete `download-cache\cdo` in the program's bin folder to download them again sooner).
1. Check the list of stations it couldn't update, printed at the end. Their archives are left as they were. 063005 (Bathurst) and 069018 (Moruya Heads) are expected here, because they stopped reporting in December 2025 and May 2026. Climate Data Online may block automated downloads; after two failures in a row the rest of its stations are left alone. Run it again later to retry them.
1. Run **ClimateExplorer.DataPipeline** (packages the records for use by ClimateExplorer.WebApi). It fails if ClimateExplorer.SourceData has files it doesn't package, such as the CSVs in Temperature_BOM, Precipitation/BOM and Solar/BOM written by older versions of ClimateExplorer.Data.Bom.

Note: **ClimateExplorer.Data.Bom** also fills the whole years since the last ACORN-SAT release, in
ClimateExplorer.SourceData/Temperature/ACORN-SAT, with unadjusted observations. It only does this for a series
ACORN-SAT was no longer adjusting: one that agrees with the unadjusted data over its latest complete year. It prints
the files it didn't extend and why. A station whose last December observations aren't published yet is left alone, so
run it again later in January. The ACORN-SAT files are extracted again on each run, so a new release replaces the
filled years. `/climate-record` extends the series through the current, incomplete year on request, by the same check
(see docs/design/2026-07-17-01-acorn-sat-on-request-extension-plan.md).

## Update GHCN data:

1. Clear the Output folder from **ClimateExplorer.Data.Ghcnm** (it has cached files that it'll re-use if you miss this step, so you won't get the latest data). This is only required if you ran ClimateExplorer.Data.Ghcnm for last year
1. Run **ClimateExplorer.Data.Ghcnm** (this downloads all of GHCNm and then selects the most appriopriate sites using a clustering algorithm)
1. Run **ClimateExplorer.Data.Ghcnm.Precipitation** (gets precipitation for the sites selected as part of ClimateExplorer.Data.Ghcnm)
1.  - May need to update Folders.cs property SelectedStationsFile for the current version of .NET before running this step.
1. Run **ClimateExplorer.Data.Ghcnd** (gets the daily temperature and precipitation for the sites selected as part of ClimateExplorer.Data.Ghcnm)
1. Build **ClimateExplorer.DataPipeline** (will update Temperature.zip and Precipitation.zip)
1. Run **ClimateExplorer.DataPipeline** (will create the GCHNd zip files - CachingTool will almost certainly break if you forget this step)
1. Run **ClimateExplorer.WebApi**
    - Run **ClimateExplorer.CachingTool** (re-creates all the long-term cache files; requires ClimateExplorer.WebApi to be running)

## After deploying:

1. Once the API has deployed, delete the contents of the `cache` folder on the production API server. Leave `cache-longterm` alone, because it's deployed with the new data. Saved responses for datasets without a downloader, such as ACORN-SAT, are never checked against the new files, so charts and climate stripes could keep showing last year's data. ClimateExplorer.CachingTool can't do this, because it only works on the local copy.
1. The Web app keeps the location list (temperature trends, warming anomalies, trend scores) in memory for up to an hour, so a location's dashboard fields can show last year's values until then. Restart the Web app after the API has deployed to update them straight away. A browser tab opened before the deployment needs a refresh.