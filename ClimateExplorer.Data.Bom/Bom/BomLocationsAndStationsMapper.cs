using ClimateExplorer.Core.Model;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ClimateExplorer.Data.Bom;

public static class BomLocationsAndStationsMapper
{
    public static async Task<List<Station>> BuildAcornSatLocationsFromMetaDataAsync(Guid dataSetDefinitionId, string outputFileSuffix)
    {
        var oldLocations = await Location.GetLocationsFromFile(@"MetaData\ACORN-SAT\Locations.json");
        var bomStationDetails = LoadBomStationDetails();

        var locations = new List<Location>();
        var stations = new List<Station>();
        var dataFileMapping = new DataFileMapping() { DataSetDefinitionId = dataSetDefinitionId };
        var stationToLocationMapping = new Dictionary<string, Guid>();

        // Get the friendly location name and the "primary station", as best we can do.
        var locationRowData = File.ReadAllLines(@"MetaData\ACORN-SAT\acorn_sat_stations.csv");
        foreach (var row in locationRowData.Skip(1))
        {
            var splitRow = row.Split(',');
            var station = splitRow[0].PadLeft(6, '0');
            var name = splitRow[1];
            var oldLocation = oldLocations.Single(x => x.Name == name);

            var location = new Location
            {
                Id = oldLocation.Id,
                Name = name,
                CountryCode = "AU",
                Coordinates = new Coordinates
                {
                    Latitude = float.Parse(splitRow[2]),
                    Longitude = float.Parse(splitRow[3]),
                    Elevation = float.Parse(splitRow[4]),
                }
            };
            locations.Add(location);

            stationToLocationMapping.Add(station, location.Id);
        }


        var primarySitesFile = File.ReadAllLines(@"MetaData\ACORN-SAT\primarysites.txt");
        var stationRegEx = new Regex(@"^(?<id>\d+)\s(?<start>\d+)\s(?<end>\d+)$");

        // Every record in an ACORN-SAT release ends at the release cutoff (e.g. 2025/12/31 for 2.7). That isn't a
        // closure: until the next release, the station's unadjusted CDO data stands in for ACORN-SAT, so the cutoff
        // is written as an open (null) end date.
        var releaseCutoff = DateOnly.ParseExact(
            primarySitesFile
                .SelectMany(row => Regex.Matches(row, @"\b\d{8}\b").Select(x => x.Value))
                .Where(x => x != "99999999")
                .Max()!,
            "yyyyMMdd",
            CultureInfo.InvariantCulture);

        foreach (var row in primarySitesFile)
        {
            var rowRegEx = new Regex(@"^^(?<primarysite>\d+)\s(?<station1>\d+\s\d+\s\d+)\s(?<station2>\d+\s\d+\s\d+)\s(?<station3>\d+\s\d+\s\d+)$");
            var groups = rowRegEx.Match(row).Groups;
            var primarySite = groups["primarysite"].Value;

            var stationGroups = new List<string>
            {
                groups["station1"].Value,
                groups["station2"].Value,
                groups["station3"].Value
            };

            var locationDataFileFilterAndAdjustments = new List<DataFileFilterAndAdjustment>();

            var provider = CultureInfo.InvariantCulture;
            for (var i = 0; i < stationGroups.Count; i++)
            {
                var stationString = stationGroups[i];
                var stationSubGroups = stationRegEx.Match(stationString).Groups;
                var externalStationCode = stationSubGroups["id"].Value;

                if (externalStationCode == "999999")
                {
                    continue;
                }

                var start = DateOnly.ParseExact(stationSubGroups["start"].Value, "yyyyMMdd", provider);
                var end = DateOnly.ParseExact(stationSubGroups["end"].Value, "yyyyMMdd", provider);

                // 1910/01/01 is the start-date for ACORN-SAT. We're only dealing with unadjusted data for the dates. Therefore, we can set 1910/01/01 to null and start when the data starts
                var startDate = start == DateOnly.Parse("1910/01/01") ? null : (DateOnly?)start;
                var endDate = end == releaseCutoff ? null : (DateOnly?)end;

                var dataFileFilterAndAdjustment = new DataFileFilterAndAdjustment()
                {
                    Id = externalStationCode,
                    StartDate = startDate,
                    EndDate = endDate,
                };
                locationDataFileFilterAndAdjustments.Add(dataFileFilterAndAdjustment);

                if (!stations.Any(x => x.Id == externalStationCode))
                {
                    var foundStationDetails = bomStationDetails.TryGetValue(externalStationCode, out var stationDetails);

                    stations.Add(
                        new Station
                        {
                            Id = externalStationCode,
                            CountryCode = "AU",
                            Name = foundStationDetails ? stationDetails.Name : null,
                            Coordinates = foundStationDetails ? stationDetails.Coordinates : null,
                        });
                }
            }

            Guid? locationId = stationToLocationMapping.ContainsKey(primarySite) ? stationToLocationMapping[primarySite] : null;
            if (!locationId.HasValue)
            {
                locationDataFileFilterAndAdjustments.ForEach(x =>
                {
                    if (!locationId.HasValue)
                    {
                        locationId = stationToLocationMapping.ContainsKey(x.Id) ? stationToLocationMapping[primarySite] : null;
                    }
                });
            }

            if (!locationId.HasValue)
            {
                throw new Exception();
            }
            dataFileMapping.LocationIdToDataFileMappings.Add(locationId.Value, locationDataFileFilterAndAdjustments);
        }

        WriteFiles(outputFileSuffix, locations, stations, dataFileMapping);

        return stations;
    }

    // Site, Dist, Site name, Start, End, Lat, Lon, Source, STA, Height (m), Bar_ht, WMO - columns are whitespace-separated
    // (padded to a fixed width), and Dist is blank for some stations, so it's captured as an optional group.
    private static readonly Regex BomStationRegEx = new(
        @"^\s*(?<id>\d{6})\s+(?:(?<dist>\d{1,3}[A-Za-z]{0,2})\s+)?(?<name>\S.*?)\s{2,}(?<start>\d{4}|\.\.)\s+(?<end>\d{4}|\.\.)\s+(?<lat>-?\d+\.\d+)\s+(?<lon>-?\d+\.\d+)\s+\S.*?\s{2,}(?<height>-?\d+\.\d+|\.\.)\s");

    private static Dictionary<string, (string Name, Coordinates Coordinates)> LoadBomStationDetails()
    {
        var stationDetails = new Dictionary<string, (string Name, Coordinates Coordinates)>();
        var lines = File.ReadAllLines(@"MetaData\stations.txt");
        var provider = CultureInfo.InvariantCulture;

        foreach (var line in lines)
        {
            var match = BomStationRegEx.Match(line);
            if (!match.Success)
            {
                continue;
            }

            var id = match.Groups["id"].Value;

            // BomFtpDataSetDownloader derives a station's FTP folder from its name, and BOM's folders leave out a final "AWS"
            var name = Regex.Replace(match.Groups["name"].Value.Trim(), @" AWS(?=\)?$)", string.Empty);
            var height = match.Groups["height"].Value;

            stationDetails[id] = (
                name,
                new Coordinates
                {
                    Latitude = double.Parse(match.Groups["lat"].Value, provider),
                    Longitude = double.Parse(match.Groups["lon"].Value, provider),
                    Elevation = height == ".." ? null : double.Parse(height, provider),
                });
        }

        return stationDetails;
    }

    private static void WriteFiles(string outputFileSuffix, List<Location> locations, List<Station> stations, DataFileMapping dataFileMapping)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters =
            {
                new JsonStringEnumConverter()
            },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        Directory.CreateDirectory(@"Output\Location");
        Directory.CreateDirectory(@"Output\Station");
        Directory.CreateDirectory(@"Output\DataFileMapping");

        File.WriteAllText($@"Output\Location\Locations{outputFileSuffix}.json", JsonSerializer.Serialize(locations, options));
        File.WriteAllText($@"Output\Station\Stations{outputFileSuffix}.json", JsonSerializer.Serialize(stations, options));
        File.WriteAllText($@"Output\DataFileMapping\DataFileMapping{outputFileSuffix}.json", JsonSerializer.Serialize(dataFileMapping, options));
    }

    internal static async Task BuildAcornSatAdjustedDataFileMappingAsync(Guid dataSetDefinitionId, string unadjustedDataFileMappingPath, string outputFileSuffix)
    {
        var file = await File.ReadAllTextAsync(unadjustedDataFileMappingPath);
        var unadjustedDataFileMapping = JsonSerializer.Deserialize<DataFileMapping>(file);
        var locationIdToDataFileMappings = unadjustedDataFileMapping!.LocationIdToDataFileMappings;
        var stations = await File.ReadAllLinesAsync(@"MetaData\ACORN-SAT\acorn_sat_stations.txt");

        var dataFileMapping = new DataFileMapping() { DataSetDefinitionId = dataSetDefinitionId };
        foreach (var station in stations)
        {
            foreach (var locationIdToDataFileMapping in locationIdToDataFileMappings)
            {
                if (locationIdToDataFileMapping.Value.Any(x => x.Id == station))
                {
                    if (!dataFileMapping.LocationIdToDataFileMappings.ContainsKey(locationIdToDataFileMapping.Key))
                    {
                        dataFileMapping.LocationIdToDataFileMappings.Add(locationIdToDataFileMapping.Key, new List<DataFileFilterAndAdjustment>());
                        dataFileMapping.LocationIdToDataFileMappings[locationIdToDataFileMapping.Key].Add(new DataFileFilterAndAdjustment { Id = station });
                    }
                    break;
                }
            }
        }

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        File.WriteAllText($@"Output\DataFileMapping\DataFileMapping{outputFileSuffix}.json", JsonSerializer.Serialize(dataFileMapping, options));
    }
}
