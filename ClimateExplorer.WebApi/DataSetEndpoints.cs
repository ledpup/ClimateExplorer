namespace ClimateExplorer.WebApi;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClimateExplorer.Core.DataPreparation;
using ClimateExplorer.Core.InputOutput;
using ClimateExplorer.Core.Model;
using ClimateExplorer.Core.ViewModel;
using ClimateExplorer.Data.Downloading.Models;
using ClimateExplorer.WebApi.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using static ClimateExplorer.Core.Enums;

internal static class DataSetEndpoints
{
    public static async Task<DataSet> PostDataSets(
        PostDataSetsRequestBody body,
        [FromServices] ClimateExplorerApiServices services,
        bool permitSourceUpdate = false,
        CancellationToken cancellationToken = default)
    {
        var outcome = await PostDataSetsCore(body, services, permitSourceUpdate, cancellationToken);
        return outcome.DataSet;
    }

    internal static async Task<DataSetRetrievalOutcome> PostDataSetsCore(
        PostDataSetsRequestBody body,
        ClimateExplorerApiServices services,
        bool permitSourceDownload = false,
        CancellationToken cancellationToken = default)
    {
        string cacheKey = "DataSet_v2_" + JsonSerializer.Serialize(body);

        var result = await services.Cache.Get<DataSet>(cacheKey);
        var sourcePreparation = await services.DataSetSourceUpdateCoordinator.PrepareAsync(body, result, permitSourceDownload, cancellationToken);
        var refreshFailed = sourcePreparation.Outcome == DataSetSourcePreparationOutcome.RefreshFailed;

        // A recent cached response isn't necessarily built from the current source: a build just after a refresh has
        // read the replaced file and been cached with the refresh's date (Mauna Loa CO2, 2026-12-21).
        var cachedMatchesSource = sourcePreparation.SourceHashes == null ||
            result?.SourceFingerprint == sourcePreparation.SourceFingerprint;

        if (result != null &&
            (refreshFailed || (sourcePreparation.Outcome == DataSetSourcePreparationOutcome.UseCached && cachedMatchesSource)))
        {
            if (refreshFailed)
            {
                services.Logger.LogWarning("PostDataSets falling back to the previously cached response after a refresh failure");
            }

            return new DataSetRetrievalOutcome(result, refreshFailed);
        }

        if (refreshFailed)
        {
            services.Logger.LogWarning("PostDataSets has no cached response and refresh failed; building from the existing published source file");
        }

        var (series, readCurrentSource) = await BuildFromCurrentSource(body, services, sourcePreparation.SourceHashes, cancellationToken);
        var retrievedDate = refreshFailed || !readCurrentSource
            ? null
            : sourcePreparation.RetrievedDate;
        var returnDataSet = await BuildResponseDataSet(body, series, retrievedDate);

        if (!readCurrentSource)
        {
            // Usable, but older than what was downloaded. Not caching it lets the next request read the file again.
            services.Logger.LogWarning(
                "Source files [{SourceFiles}] still didn't return their current content after retrying; returning the response without caching it",
                string.Join(", ", sourcePreparation.SourceHashes!.Keys));
            return new DataSetRetrievalOutcome(returnDataSet, RefreshFailed: true);
        }

        returnDataSet.SourceFingerprint = sourcePreparation.SourceFingerprint;

        // If the BinningRule is ByYearAndDay (or ByDayOnly filtered to a specific year) then there is little
        // to gain by caching the data because we haven't done any aggregation. Therefore, return early, before the cache step
        if (body.BinningRule == BinGranularities.ByYearAndDay ||
            (body.BinningRule == BinGranularities.ByDayOnly && body.FilterToYear.HasValue))
        {
            return new DataSetRetrievalOutcome(returnDataSet, refreshFailed);
        }

        await services.Cache.Put(cacheKey, returnDataSet);
        return new DataSetRetrievalOutcome(returnDataSet, refreshFailed);
    }

    /// <summary>
    /// Builds the response <see cref="DataSet"/> (geographical entity, source metadata, binned records) from
    /// an already-built <see cref="DataSetBuilder.BuildDataSetResult"/>, independent of how that result's
    /// series was obtained. Shared by the ordinary <see cref="SeriesProvider"/>-backed path above and by
    /// callers (such as the ACORN-SAT on-request extension) that supply an already-composed series.
    /// </summary>
    internal static async Task<DataSet> BuildResponseDataSet(
        PostDataSetsRequestBody body,
        DataSetBuilder.BuildDataSetResult series,
        DateTimeOffset? retrievedDate)
    {
        var definitions = await DataSetDefinition.GetDataSetDefinitions();
        var spec = body.SeriesSpecifications![0];

        var geoEntity = await GeographicalEntity.GetGeographicalEntity(spec.LocationId);
        var sourceMetadata = await new DataSetMetadataBuilder().BuildAsync(body, definitions);

        return
            new DataSet
            {
                GeographicalEntity = geoEntity,
                Resolution = DataResolution.Yearly,
                MeasurementDefinition =
                    new MeasurementDefinitionViewModel
                    {
                        DataAdjustment = spec.DataAdjustment,
                        DataType = spec.DataType,
                        UnitOfMeasure = series.UnitOfMeasure,
                    },
                DataRecords =
                    series.DataPoints
                    .Select(x => new BinnedRecord(x.BinId, x.Value.HasValue ? Math.Round(x.Value.Value, 4) : null)) // 4 decimal places should be enough for anyone
                    .ToList(),
                AggregationApplied = series.AggregationApplied,
                RawDataRecords =
                    body.IncludeRawDataRecords == true
                    ? series.RawDataRecords
                    : null,
                SourceMetadata = sourceMetadata,
                RetrievedDate = retrievedDate,
            };
    }

    /// <summary>
    /// Builds the series, reading again after a short wait while any source file returns something other than its
    /// current content. The result's flag is false if that was still so on the last attempt.
    /// </summary>
    private static async Task<(DataSetBuilder.BuildDataSetResult Series, bool ReadCurrentSource)> BuildFromCurrentSource(
        PostDataSetsRequestBody body,
        ClimateExplorerApiServices services,
        IReadOnlyDictionary<string, string> sourceHashes,
        CancellationToken cancellationToken)
    {
        var dsb = new DataSetBuilder();
        if (sourceHashes == null)
        {
            return (await dsb.BuildDataSet(body), true);
        }

        for (var attempt = 0; ; attempt++)
        {
            using var readLog = SourceFileReadLog.Start();
            var series = await dsb.BuildDataSet(body);
            var readCurrentSource = readLog.Matches(sourceHashes);
            if (readCurrentSource || attempt == services.SourceReadRetryDelays.Count)
            {
                return (series, readCurrentSource);
            }

            await Task.Delay(services.SourceReadRetryDelays[attempt], cancellationToken);
        }
    }
}
