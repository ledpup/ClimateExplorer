namespace ClimateExplorer.WebApi.UnitTests;

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClimateExplorer.Core.DataPreparation;
using ClimateExplorer.Core.Interface;
using ClimateExplorer.Core.Model;
using ClimateExplorer.WebApi;
using ClimateExplorer.Data.Downloading.Models;
using ClimateExplorer.Data.Downloading.Orchestration;
using ClimateExplorer.WebApi.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ClimateExplorer.Core.Enums;

[TestClass]
public sealed class DataSetEndpointSourceUpdateTests
{
    private const string NinoRelativePath = @"Nino34\nino34.long.anom.data.txt";

    [TestMethod]
    public async Task PostDataSets_FreshCachedResponse_ReturnsExistingCachedData()
    {
        var body = CreateMinimalRequest();
        var cachedData = new DataSet { RetrievedDate = DateTimeOffset.UtcNow };
        var cache = new MemoryCache();
        await cache.Put(GetCacheKey(body), cachedData);
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.UseCached));
        var services = CreateServices(cache, coordinator);

        var result = await DataSetEndpoints.PostDataSets(body, services);

        Assert.AreSame(cachedData, result);
        Assert.AreEqual(1, coordinator.CallCount);
    }

    [TestMethod]
    public async Task PostDataSets_RefreshFailsWithCachedResponse_ReturnsExistingCachedDataUnchanged()
    {
        var body = CreateMinimalRequest();
        var retrievedDate = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var cachedData = new DataSet { RetrievedDate = retrievedDate };
        var cache = new MemoryCache();
        await cache.Put(GetCacheKey(body), cachedData);
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.RefreshFailed));
        var services = CreateServices(cache, coordinator);

        var result = await DataSetEndpoints.PostDataSets(body, services);

        Assert.AreSame(cachedData, result);
        Assert.AreEqual(retrievedDate, result.RetrievedDate);
    }

    [TestMethod]
    public async Task PostDataSets_RefreshFailsWithoutCachedResponse_BuildsFromPackagedSourceWithNullRetrievedDate()
    {
        var body = await CreateNinoRequest();
        var cache = new MemoryCache();
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.RefreshFailed));
        var services = CreateServices(cache, coordinator);

        var result = await DataSetEndpoints.PostDataSets(body, services);

        Assert.IsGreaterThan(0, result.DataRecords.Count);
        Assert.IsNull(result.RetrievedDate);
    }

    [TestMethod]
    public async Task PostDataSets_RefreshSucceeds_RebuildsAndUsesSuccessfulRetrievalDate()
    {
        var body = await CreateNinoRequest();
        var retrievedDate = new DateTimeOffset(2026, 7, 13, 12, 0, 0, TimeSpan.Zero);
        var cache = new MemoryCache();
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.Rebuild, retrievedDate));
        var services = CreateServices(cache, coordinator);

        var result = await DataSetEndpoints.PostDataSets(body, services);

        Assert.IsGreaterThan(0, result.DataRecords.Count);
        Assert.AreEqual(retrievedDate, result.RetrievedDate);
    }

    [TestMethod]
    public async Task PostDataSetsCore_RefreshFailsWithCachedResponse_ReturnsRefreshFailedTrue()
    {
        var body = CreateMinimalRequest();
        var cachedData = new DataSet { RetrievedDate = DateTimeOffset.UtcNow };
        var cache = new MemoryCache();
        await cache.Put(GetCacheKey(body), cachedData);
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.RefreshFailed));
        var services = CreateServices(cache, coordinator);

        var outcome = await DataSetEndpoints.PostDataSetsCore(body, services);

        Assert.AreSame(cachedData, outcome.DataSet);
        Assert.IsTrue(outcome.RefreshFailed);
    }

    [TestMethod]
    public async Task PostDataSetsCore_RefreshFailsWithoutCachedResponse_ReturnsRefreshFailedTrue()
    {
        var body = await CreateNinoRequest();
        var cache = new MemoryCache();
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.RefreshFailed));
        var services = CreateServices(cache, coordinator);

        var outcome = await DataSetEndpoints.PostDataSetsCore(body, services);

        Assert.IsGreaterThan(0, outcome.DataSet.DataRecords.Count);
        Assert.IsTrue(outcome.RefreshFailed);
    }

    [TestMethod]
    public async Task PostDataSetsCore_RefreshSucceeds_ReturnsRefreshFailedFalse()
    {
        var body = await CreateNinoRequest();
        var retrievedDate = new DateTimeOffset(2026, 7, 13, 12, 0, 0, TimeSpan.Zero);
        var cache = new MemoryCache();
        var coordinator = new StubSourceUpdateCoordinator(
            new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.Rebuild, retrievedDate));
        var services = CreateServices(cache, coordinator);

        var outcome = await DataSetEndpoints.PostDataSetsCore(body, services);

        Assert.IsFalse(outcome.RefreshFailed);
    }

    [TestMethod]
    public async Task PostDataSetsCore_ReadsCurrentSource_CachesWithFingerprintAndReusesIt()
    {
        var body = await CreateNinoRequest();
        var cache = new MemoryCache();
        var hashes = new Dictionary<string, string> { [NinoRelativePath] = await GetNinoHash() };
        var rebuild = new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.Rebuild, DateTimeOffset.UtcNow, SourceHashes: hashes);

        var built = await DataSetEndpoints.PostDataSetsCore(body, CreateServices(cache, new StubSourceUpdateCoordinator(rebuild)));
        var reused = await DataSetEndpoints.PostDataSetsCore(
            body,
            CreateServices(cache, new StubSourceUpdateCoordinator(rebuild with { Outcome = DataSetSourcePreparationOutcome.UseCached })));

        Assert.IsFalse(built.RefreshFailed);
        Assert.AreEqual(rebuild.SourceFingerprint, built.DataSet.SourceFingerprint);
        Assert.AreSame(built.DataSet, reused.DataSet);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("fingerprint of the replaced file")]
    public async Task PostDataSetsCore_FreshCachedResponseNotBuiltFromCurrentSource_Rebuilds(string? cachedFingerprint)
    {
        var body = await CreateNinoRequest();
        var cache = new MemoryCache();
        await cache.Put(GetCacheKey(body), new DataSet { RetrievedDate = DateTimeOffset.UtcNow, SourceFingerprint = cachedFingerprint });
        var hashes = new Dictionary<string, string> { [NinoRelativePath] = await GetNinoHash() };
        var preparation = new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.UseCached, DateTimeOffset.UtcNow, SourceHashes: hashes);

        var outcome = await DataSetEndpoints.PostDataSetsCore(body, CreateServices(cache, new StubSourceUpdateCoordinator(preparation)));

        Assert.IsGreaterThan(0, outcome.DataSet.DataRecords.Count);
        Assert.AreSame(outcome.DataSet, await cache.Get<DataSet>(GetCacheKey(body)));
    }

    [TestMethod]
    public async Task PostDataSetsCore_SourceKeepsReturningReplacedFile_ReturnsItWithoutCaching()
    {
        // The hash is of a newer download than the file on disk, as when shared storage still returns the old file.
        var body = await CreateNinoRequest();
        var cache = new MemoryCache();
        var hashes = new Dictionary<string, string> { [NinoRelativePath] = new string('A', 64) };
        var preparation = new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.Rebuild, DateTimeOffset.UtcNow, SourceHashes: hashes);
        var services = CreateServices(cache, new StubSourceUpdateCoordinator(preparation));
        services.SourceReadRetryDelays = [TimeSpan.Zero, TimeSpan.Zero];

        var outcome = await DataSetEndpoints.PostDataSetsCore(body, services);

        Assert.IsGreaterThan(0, outcome.DataSet.DataRecords.Count);
        Assert.IsTrue(outcome.RefreshFailed);
        Assert.IsNull(outcome.DataSet.RetrievedDate);
        Assert.IsNull(await cache.Get<DataSet>(GetCacheKey(body)));
    }

    [TestMethod]
    public async Task PostDataSetsCore_SourceReturnsReplacedFileThenCurrentOne_CachesCurrentData()
    {
        var body = await CreateNinoRequest();
        var cache = new MemoryCache();
        var currentHash = await GetNinoHash();

        // The file on disk stays put; the expected hash is what changes, so the first read looks like the replaced
        // file and the second like the current one. Rewriting the file could break tests reading it in parallel.
        var hashes = new Dictionary<string, string> { [NinoRelativePath] = new string('A', 64) };
        var preparation = new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.Rebuild, DateTimeOffset.UtcNow, SourceHashes: hashes);
        var services = CreateServices(cache, new StubSourceUpdateCoordinator(preparation));
        services.SourceReadRetryDelays = new ActBeforeRetry(() => hashes[NinoRelativePath] = currentHash);

        var outcome = await DataSetEndpoints.PostDataSetsCore(body, services);

        Assert.AreEqual(currentHash, hashes[NinoRelativePath], "Expected a retry.");
        Assert.IsFalse(outcome.RefreshFailed);
        Assert.AreEqual(preparation.SourceFingerprint, outcome.DataSet.SourceFingerprint);
        Assert.AreSame(outcome.DataSet, await cache.Get<DataSet>(GetCacheKey(body)));
    }

    /// <summary>
    /// A build must read every file its request resolves to, at the same relative path, or its response would never
    /// count as current: it would be retried and left uncached on every request.
    /// </summary>
    [TestMethod]
    public async Task PostDataSetsCore_EveryManagedMeasurement_ReadsTheFilesItResolvesTo()
    {
        var resolver = new DataSetSourceAssetResolver();
        var failures = new List<string>();
        var checkedCount = 0;
        foreach (var definition in await DataSetDefinition.GetDataSetDefinitions())
        {
            foreach (var measurement in definition.MeasurementDefinitions!)
            {
                var body = await CreateNinoRequest();
                body.SeriesSpecifications =
                [
                    new SeriesSpecification
                    {
                        DataSetDefinitionId = definition.Id,
                        DataType = measurement.DataType,
                        DataAdjustment = measurement.DataAdjustment,
                        DataResolution = measurement.DataResolution,
                        LocationId = definition.DataLocationMapping!.LocationIdToDataFileMappings.Keys.First(),
                    },
                ];
                body.BinningRule = BinGranularities.ByYear;
                var assets = await resolver.ResolveAsync(body, CancellationToken.None);
                if (assets.Count == 0 || assets.Any(x => !File.Exists(Path.Combine("Datasets", x.RelativePath))))
                {
                    continue;
                }

                var hashes = assets.ToDictionary(
                    x => x.RelativePath,
                    x => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine("Datasets", x.RelativePath)))));
                var preparation = new DataSetSourcePreparationResult(DataSetSourcePreparationOutcome.Rebuild, DateTimeOffset.UtcNow, SourceHashes: hashes);
                var services = CreateServices(new MemoryCache(), new StubSourceUpdateCoordinator(preparation));
                services.SourceReadRetryDelays = [];
                checkedCount++;
                if ((await DataSetEndpoints.PostDataSetsCore(body, services)).RefreshFailed)
                {
                    failures.Add($"{definition.ShortName} {measurement.DataType} {measurement.DataResolution}");
                }
            }
        }

        Assert.IsGreaterThan(10, checkedCount);
        Assert.IsEmpty(failures, string.Join(", ", failures));
    }

    private static async Task<string> GetNinoHash()
    {
        return Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine("Datasets", NinoRelativePath))));
    }

    private static PostDataSetsRequestBody CreateMinimalRequest()
    {
        return new PostDataSetsRequestBody
        {
            BinningRule = BinGranularities.ByYearAndMonth,
            BinAggregationFunction = ContainerAggregationFunctions.Mean,
            CupSize = 1,
            RequiredBinDataProportion = 1,
            RequiredBucketDataProportion = 1,
            RequiredCupDataProportion = 1,
        };
    }

    private static async Task<PostDataSetsRequestBody> CreateNinoRequest()
    {
        var definition = (await DataSetDefinition.GetDataSetDefinitions()).Single(x => x.ShortName == "Niño 3.4");
        var locationId = definition.DataLocationMapping!.LocationIdToDataFileMappings.Keys.First();

        return new PostDataSetsRequestBody
        {
            SeriesSpecifications =
            [
                new SeriesSpecification
                {
                    DataSetDefinitionId = definition.Id,
                    DataType = DataType.Nino34,
                    LocationId = locationId,
                },
            ],
            BinningRule = BinGranularities.ByYearAndMonth,
            BinAggregationFunction = ContainerAggregationFunctions.Mean,
            BucketAggregationFunction = ContainerAggregationFunctions.Mean,
            CupAggregationFunction = ContainerAggregationFunctions.Mean,
            CupSize = 1,
            RequiredBinDataProportion = 1,
            RequiredBucketDataProportion = 1,
            RequiredCupDataProportion = 1,
        };
    }

    private static ClimateExplorerApiServices CreateServices(
        ICache cache,
        IDataSetSourceUpdateCoordinator coordinator)
    {
        return new ClimateExplorerApiServices(cache, new MemoryCache(), new HttpClient(), coordinator);
    }

    private static string GetCacheKey(PostDataSetsRequestBody body)
    {
        return "DataSet_v2_" + JsonSerializer.Serialize(body);
    }

    private sealed class StubSourceUpdateCoordinator(DataSetSourcePreparationResult result) : IDataSetSourceUpdateCoordinator
    {
        public int CallCount { get; private set; }

        public Task<DataSetSourcePreparationResult> PrepareAsync(
            PostDataSetsRequestBody request,
            ICachedData? cachedData,
            bool permitSourceUpdate,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(result);
        }
    }

    /// <summary>Allows one retry, running an action before it.</summary>
    private sealed class ActBeforeRetry(Action act) : IReadOnlyList<TimeSpan>
    {
        public int Count => 1;

        public TimeSpan this[int index]
        {
            get
            {
                act();
                return TimeSpan.Zero;
            }
        }

        public IEnumerator<TimeSpan> GetEnumerator() => Enumerable.Repeat(TimeSpan.Zero, Count).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class MemoryCache : ICache
    {
        private readonly Dictionary<string, object> values = [];

        public Task<T> Get<T>(string key)
        {
            return Task.FromResult(values.TryGetValue(key, out var value) ? (T)value : default!);
        }

        public Task Put<T>(string key, T obj)
        {
            values[key] = obj!;
            return Task.CompletedTask;
        }
    }
}
