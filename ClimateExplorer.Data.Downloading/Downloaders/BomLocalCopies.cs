namespace ClimateExplorer.Data.Downloading.Downloaders;

/// <summary>
/// Keeps the files downloaded from Climate Data Online (CDO) for a day, so running a batch tool again doesn't request
/// them again. BOM asks automated clients not to use CDO, and may block one that does. Each file is kept as it
/// arrives, so a station that fails part way only needs the files it didn't get.
/// </summary>
public sealed class BomLocalCopies(string folder, TimeProvider timeProvider)
{
    public static readonly TimeSpan MaximumAge = TimeSpan.FromHours(24);

    public async Task<string?> GetAsync(string stationId, BomDailyObservationCode observationCode, CancellationToken cancellationToken)
    {
        var file = new FileInfo(GetPath(stationId, observationCode));
        if (!file.Exists)
        {
            return null;
        }

        var age = timeProvider.GetUtcNow() - new DateTimeOffset(file.LastWriteTimeUtc);
        return age < MaximumAge ? await File.ReadAllTextAsync(file.FullName, cancellationToken) : null;
    }

    public async Task SaveAsync(string stationId, BomDailyObservationCode observationCode, string content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(folder);
        var path = GetPath(stationId, observationCode);

        // Moved into place once complete, so an interrupted run can't leave part of a file to be reused.
        var temporaryPath = $"{path}.tmp";
        await File.WriteAllTextAsync(temporaryPath, content, cancellationToken);
        File.SetLastWriteTimeUtc(temporaryPath, timeProvider.GetUtcNow().UtcDateTime);
        File.Move(temporaryPath, path, overwrite: true);
    }

    private string GetPath(string stationId, BomDailyObservationCode observationCode)
    {
        return Path.Combine(folder, $"{stationId}_{observationCode}.csv");
    }
}
