namespace ClimateExplorer.Core.UnitTests;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using ClimateExplorer.Core.InputOutput;
using ClimateExplorer.Core.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public sealed class SourceFileReadLogTests
{
    private string datasetsFolder = null!;

    [TestInitialize]
    public void TestInitialize()
    {
        datasetsFolder = Path.Combine(Path.GetTempPath(), $"ClimateExplorerSourceFileReadLogTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(datasetsFolder, "Source"));
    }

    [TestCleanup]
    public void TestCleanup()
    {
        Directory.Delete(datasetsFolder, true);
    }

    [TestMethod]
    [DataRow(@"Source\a.txt")]
    [DataRow("Source/a.txt")]
    [DataRow("SOURCE/A.TXT")]
    public async Task Matches_ExpectedPathWrittenDifferently_ReturnsTrue(string expectedPath)
    {
        var hash = WriteFile("a.txt", "content");
        using var log = SourceFileReadLog.Start();

        await Read("a.txt");

        Assert.IsTrue(log.Matches(new Dictionary<string, string> { [expectedPath] = hash }));
    }

    [TestMethod]
    public async Task Matches_ReadReturnedOtherContent_ReturnsFalse()
    {
        var hash = WriteFile("a.txt", "current");
        WriteFile("a.txt", "replaced");
        using var log = SourceFileReadLog.Start();

        await Read("a.txt");

        Assert.IsFalse(log.Matches(new Dictionary<string, string> { ["Source/a.txt"] = hash }));
    }

    /// <summary>A response missing a file that was downloaded for it isn't current, so mustn't be cached as if it were.</summary>
    [TestMethod]
    public async Task Matches_ExpectedFileNotRead_ReturnsFalse()
    {
        var hashA = WriteFile("a.txt", "content");
        var hashB = WriteFile("b.txt", "content");
        using var log = SourceFileReadLog.Start();

        await Read("a.txt");

        Assert.IsFalse(log.Matches(new Dictionary<string, string> { ["Source/a.txt"] = hashA, ["Source/b.txt"] = hashB }));
    }

    [TestMethod]
    public async Task Matches_ZipEntryRead_ComparesHashOfWholeArchive()
    {
        var archivePath = Path.Combine(datasetsFolder, "Source", "a.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            using var writer = new StreamWriter(archive.CreateEntry("a.csv").Open());
            writer.Write("first\nsecond");
        }

        using var log = SourceFileReadLog.Start();

        var lines = await Read("a.zip", archiveEntry: "a.csv");

        CollectionAssert.AreEqual(new[] { "first", "second" }, lines);
        Assert.IsTrue(log.Matches(new Dictionary<string, string> { ["Source/a.zip"] = Hash(archivePath) }));
    }

    [TestMethod]
    public async Task Dispose_NestedLogAfterAwait_RestoresOuterLog()
    {
        var hashA = WriteFile("a.txt", "a");
        var hashB = WriteFile("b.txt", "b");
        var expectedA = new Dictionary<string, string> { ["Source/a.txt"] = hashA };
        var expectedB = new Dictionary<string, string> { ["Source/b.txt"] = hashB };
        using var outer = SourceFileReadLog.Start();

        using (var inner = SourceFileReadLog.Start())
        {
            await Task.Yield();
            await Read("a.txt");
            Assert.IsTrue(inner.Matches(expectedA));
        }

        await Read("b.txt");

        Assert.IsFalse(outer.Matches(expectedA));
        Assert.IsTrue(outer.Matches(expectedB));
    }

    private static string Hash(string path)
    {
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Combine(datasetsFolder, "Source", name);
        File.WriteAllText(path, content);
        return Hash(path);
    }

    private Task<string[]?> Read(string name, string? archiveEntry = null)
    {
        var source = new DataFileSourceDefinition { FilePathFormat = $"Source/{name}", ArchiveEntryPathFormat = archiveEntry };
        return DataReaderFunctions.GetLinesInDataFileSource(source, string.Empty, datasetsFolder);
    }
}
