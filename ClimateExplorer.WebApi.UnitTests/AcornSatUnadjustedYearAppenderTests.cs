namespace ClimateExplorer.WebApi.UnitTests;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using ClimateExplorer.Core;
using ClimateExplorer.Core.Model;
using ClimateExplorer.Data.Bom;
using ClimateExplorer.Data.Downloading.Extenders;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static ClimateExplorer.Core.Enums;

[TestClass]
public sealed class AcornSatUnadjustedYearAppenderTests
{
    private const string Station = "023000";
    private static readonly DateOnly Today = new(2027, 1, 2);
    private static readonly DateOnly ReleaseEnd = new(2025, 12, 31);

    private string folder = null!;

    private string TempMaxPath => Path.Combine(folder, "Temperature", "ACORN-SAT", "daily_tmax", $"tmax.{Station}.daily.csv");

    [TestInitialize]
    public void CreateFolder() => folder = Directory.CreateTempSubdirectory("AcornSatAppender").FullName;

    [TestCleanup]
    public void DeleteFolder() => Directory.Delete(folder, recursive: true);

    [TestMethod]
    public async Task AppendAsync_StationNoLongerAdjusted_AppendsWholeYearOnly()
    {
        WriteSources(unadjustedEnd: new DateOnly(2027, 1, 1));

        var results = await AppendAsync(Today);

        Assert.HasCount(3, results);
        Assert.IsTrue(results.All(x => x.Decision == AcornSatExtensionDecision.Eligible && x.LastYear == 2026));
        var lines = File.ReadAllLines(TempMaxPath);
        Assert.AreEqual("2026-01-01,21.5,,", lines[^365]);
        Assert.AreEqual("2026-12-31,21.5,,", lines[^1]);
    }

    [TestMethod]
    public async Task AppendAsync_MissingObservation_WritesBlankValue()
    {
        WriteSources(unadjustedEnd: new DateOnly(2026, 12, 31), missing: new DateOnly(2026, 3, 4));

        await AppendAsync(Today);

        Assert.Contains("2026-03-04,,,", File.ReadAllLines(TempMaxPath));
    }

    [TestMethod]
    public async Task AppendAsync_StationStillAdjusted_LeavesFileUnchanged()
    {
        WriteSources(unadjustedEnd: new DateOnly(2026, 12, 31), adjustment: 0.5);
        var before = File.ReadAllText(TempMaxPath);

        var results = await AppendAsync(Today);

        Assert.IsTrue(results.All(x => x.Decision == AcornSatExtensionDecision.AdjustmentsDetected && x.LastYear == null));
        Assert.AreEqual(before, File.ReadAllText(TempMaxPath));
    }

    [TestMethod]
    public async Task AppendAsync_ObservationsStopDuringYear_LeavesFileUnchanged()
    {
        WriteSources(unadjustedEnd: new DateOnly(2026, 5, 31));
        var before = File.ReadAllText(TempMaxPath);

        var results = await AppendAsync(Today);

        Assert.IsTrue(results.All(x => x.LastYear == null));
        Assert.AreEqual(before, File.ReadAllText(TempMaxPath));
    }

    [TestMethod]
    public async Task AppendAsync_RunTwice_AppendsOnce()
    {
        WriteSources(unadjustedEnd: new DateOnly(2027, 1, 1));
        await AppendAsync(Today);
        var afterFirst = File.ReadAllText(TempMaxPath);

        await AppendAsync(Today);

        Assert.AreEqual(afterFirst, File.ReadAllText(TempMaxPath));
    }

    [TestMethod]
    public async Task AppendAsync_TwoYearsSinceRelease_AppendsBoth()
    {
        WriteSources(unadjustedEnd: new DateOnly(2028, 1, 1));

        var results = await AppendAsync(new DateOnly(2028, 1, 2));

        Assert.IsTrue(results.All(x => x.LastYear == 2027));
        var lines = File.ReadAllLines(TempMaxPath);
        Assert.AreEqual("2026-01-01,21.5,,", lines[^730]);
        Assert.AreEqual("2027-12-31,21.5,,", lines[^1]);
    }

    private static IEnumerable<DateOnly> Dates(DateOnly start, DateOnly end)
    {
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            yield return date;
        }
    }

    private async Task<List<AcornSatAppendResult>> AppendAsync(DateOnly today)
    {
        var locationId = Guid.NewGuid();
        var definitions = DataSetDefinitionsBuilder.BuildDataSetDefinitions();
        foreach (var definition in definitions.Where(x => x.ShortName is "ACORN-SAT" or "BOM-CDO"))
        {
            definition.DataLocationMapping = new DataFileMapping
            {
                LocationIdToDataFileMappings = { [locationId] = [new DataFileFilterAndAdjustment { Id = Station }] },
            };
        }

        return await AcornSatUnadjustedYearAppender.AppendAsync(definitions, folder, today);
    }

    private void WriteSources(DateOnly unadjustedEnd, double adjustment = 0, DateOnly? missing = null)
    {
        const double value = 21.5;
        var start = new DateOnly(2025, 1, 1);
        var adjusted = (value + adjustment).ToString(CultureInfo.InvariantCulture);
        foreach (var name in new[] { "tmax", "tmean", "tmin" })
        {
            var directory = Directory.CreateDirectory(Path.Combine(folder, "Temperature", "ACORN-SAT", $"daily_{name}")).FullName;
            File.WriteAllText(
                Path.Combine(directory, $"{name}.{Station}.daily.csv"),
                "date,temperature (degC),site number,site name\r\n,,023000,\"ADELAIDE\"\r\n" +
                string.Concat(Dates(start, ReleaseEnd).Select(x => $"{x:yyyy-MM-dd},{adjusted},,\r\n")));
        }

        Directory.CreateDirectory(Path.Combine(folder, "BOM"));
        using var archive = ZipFile.Open(Path.Combine(folder, "BOM", $"{Station}.zip"), ZipArchiveMode.Create);
        var dates = Dates(start, unadjustedEnd).Where(x => x != missing).ToList();
        foreach (var name in new[] { "tempmax", "tempmin" })
        {
            WriteEntry(archive, name, dates.Select(x => $"IDCJAC0010,{Station},{x:yyyy,MM,dd},21.5,1,N"));
        }

        WriteEntry(archive, "tempmean", dates.Select(x => $"{x:yyyyMMdd},21.5"));
    }

    private void WriteEntry(ZipArchive archive, string name, IEnumerable<string> lines)
    {
        using var writer = new StreamWriter(archive.CreateEntry($"{Station}_daily_{name}.csv").Open());
        foreach (var line in lines)
        {
            writer.WriteLine(line);
        }
    }
}
