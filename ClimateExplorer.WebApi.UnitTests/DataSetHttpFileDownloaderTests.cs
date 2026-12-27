namespace ClimateExplorer.WebApi.UnitTests;

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ClimateExplorer.Data.Downloading.Downloaders;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class DataSetHttpFileDownloaderTests
{
    private string temporaryRoot = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        temporaryRoot = Path.Combine(Path.GetTempPath(), $"ClimateExplorerHttpDownloaderTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryRoot);
    }

    [TestCleanup]
    public void TestCleanup()
    {
        Directory.Delete(temporaryRoot, true);
    }

    [TestMethod]
    public async Task DownloadAsync_ConnectionFailsThenSucceeds_RetriesAndDownloads()
    {
        var handler = new StubHandler(attempt => attempt < 3
            ? throw new HttpRequestException(HttpRequestError.ConnectionError)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("data") });
        var destination = Path.Combine(temporaryRoot, "file.txt");

        await CreateDownloader(handler).DownloadAsync("https://example.test/file.txt", destination, CancellationToken.None);

        Assert.AreEqual(3, handler.CallCount);
        Assert.AreEqual("data", await File.ReadAllTextAsync(destination));
    }

    [TestMethod]
    public async Task DownloadAsync_ConnectionKeepsFailing_ThrowsAfterThreeAttempts()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException(HttpRequestError.ConnectionError));

        await Assert.ThrowsAsync<HttpRequestException>(() => CreateDownloader(handler).DownloadAsync(
            "https://example.test/file.txt", Path.Combine(temporaryRoot, "file.txt"), CancellationToken.None));

        Assert.AreEqual(3, handler.CallCount);
    }

    [TestMethod]
    public async Task DownloadAsync_ServerAnswersNotFound_DoesNotRetry()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        await Assert.ThrowsAsync<HttpRequestException>(() => CreateDownloader(handler).DownloadAsync(
            "https://example.test/file.txt", Path.Combine(temporaryRoot, "file.txt"), CancellationToken.None));

        Assert.AreEqual(1, handler.CallCount);
    }

    private static DataSetHttpFileDownloader CreateDownloader(HttpMessageHandler handler)
    {
        return new DataSetHttpFileDownloader(new HttpClient(handler), retryDelay: TimeSpan.Zero);
    }

    private sealed class StubHandler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(respond(CallCount));
        }
    }
}
