using ClimateExplorer.Core.Model;
using Microsoft.Extensions.Logging;

namespace ClimateExplorer.Data.Ghcnm;

/// <summary>
/// GHCN-Daily's station names, used to put back word breaks that GHCNm's names lost ("ECHUCAAERODROME" is "ECHUCA
/// AERODROME" in GHCN-Daily). Many GHCNm stations share their ID with a GHCN-Daily station. The list is the
/// GHCN-Daily project's copy of ghcnd-stations.txt.
/// </summary>
public static class GhcndStationNames
{
    public const string StationsFile = @"MetaData\ghcnd-stations.txt";

    // Stations whose GHCNm name is kept although GHCN-Daily's spacing would apply: Shahrekord is the usual
    // spelling, where GHCN-Daily has "SHAHRE KORD".
    private static readonly HashSet<string> KeepGhcnmName = ["IRM00040798"];

    /// <summary>Sets each station's name to <see cref="Station.RestoreWordBreaks"/> of it and its GHCN-Daily name.</summary>
    public static async Task RestoreWordBreaks(List<Station> stations, ILogger logger, string stationsFile = StationsFile)
    {
        var ghcndNames = await Load(stationsFile);

        foreach (var station in stations)
        {
            if (station.Name is null || KeepGhcnmName.Contains(station.Id) || !ghcndNames.TryGetValue(station.Id, out var ghcndName))
            {
                continue;
            }

            var restored = Station.RestoreWordBreaks(station.Name, ghcndName);

            if (restored != station.Name)
            {
                logger.LogInformation($"Station {station.Id}: name {station.Name} becomes {restored}, as GHCN-Daily has it ({ghcndName})");
                station.Name = restored;
            }
        }
    }

    // Fixed columns: ID in 1-11, name in 42-71.
    public static async Task<Dictionary<string, string>> Load(string stationsFile)
    {
        var names = new Dictionary<string, string>();

        foreach (var line in await File.ReadAllLinesAsync(stationsFile))
        {
            if (line.Length < 42)
            {
                continue;
            }

            names[line[..11]] = line[41..Math.Min(line.Length, 71)].Trim();
        }

        return names;
    }
}
