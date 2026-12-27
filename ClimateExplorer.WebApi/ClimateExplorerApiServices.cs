namespace ClimateExplorer.WebApi;

using System;
using System.Collections.Generic;
using System.Net.Http;
using ClimateExplorer.Core.Model;
using ClimateExplorer.Data.Downloading.Orchestration;
using ClimateExplorer.WebApi.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

public sealed class ClimateExplorerApiServices(
    ICache cache,
    ICache longtermCache,
    HttpClient ghcndHttpClient)
{
    internal ClimateExplorerApiServices(
        ICache cache,
        ICache longtermCache,
        HttpClient ghcndHttpClient,
        IDataSetSourceUpdateCoordinator dataSetSourceUpdateCoordinator)
        : this(cache, longtermCache, ghcndHttpClient)
    {
        DataSetSourceUpdateCoordinator = dataSetSourceUpdateCoordinator;
    }

    internal ClimateExplorerApiServices(
        ICache cache,
        ICache longtermCache,
        HttpClient ghcndHttpClient,
        IDataSetSourceUpdateCoordinator dataSetSourceUpdateCoordinator,
        ILogger<ClimateExplorerApiServices> logger)
        : this(cache, longtermCache, ghcndHttpClient, dataSetSourceUpdateCoordinator)
    {
        Logger = logger;
    }

    public ICache Cache { get; } = cache;

    public ICache LongtermCache { get; } = longtermCache;

    public HttpClient GhcndHttpClient { get; } = ghcndHttpClient;

    internal IDataSetSourceUpdateCoordinator DataSetSourceUpdateCoordinator { get; private set; } = null!;

    internal ILogger<ClimateExplorerApiServices> Logger { get; private set; } = NullLogger<ClimateExplorerApiServices>.Instance;

    /// <summary>
    /// How long to wait before each further attempt at reading a source file that returned something other than its
    /// current content. App Service's shared storage can return the replaced file for a few seconds after a refresh.
    /// </summary>
    internal IReadOnlyList<TimeSpan> SourceReadRetryDelays { get; set; } =
    [
        TimeSpan.FromMilliseconds(250),
        TimeSpan.FromMilliseconds(500),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
    ];

    /// <summary>
    /// The long-term cache's "Locations" entry, kept in memory. The file is several MB and every location lookup
    /// (by Id, by path, nearby) needs it; it only changes when this process rebuilds it.
    /// </summary>
    internal Location[] Locations { get; set; }

    /// <summary>
    /// The trend score table, with the <see cref="Locations"/> array it was built from. Building it sorts every
    /// location's rate, so it's kept until <see cref="Locations"/> is replaced.
    /// </summary>
    internal (Location[] Source, IReadOnlyList<TrendScoreRow> Table)? TrendScoreTable { get; set; }
}
