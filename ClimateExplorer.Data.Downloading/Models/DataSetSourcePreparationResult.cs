namespace ClimateExplorer.Data.Downloading.Models;

using System.Security.Cryptography;
using System.Text;

/// <param name="Outcome">What the caller should do with its cached response.</param>
/// <param name="RetrievedDate">The oldest retrieval time of the current sources, when known.</param>
/// <param name="LatestRecordDate">
/// The oldest of the current sources' latest daily record dates (see <see cref="Core.Model.DataSetSourceState.LatestRecordDate"/>),
/// when every source records one. Lets a caller check that a cached result built from these sources actually
/// reflects their current content, not just that it was saved recently.
/// </param>
/// <param name="SourceHashes">
/// The SHA-256 hash of each current source, by path relative to the datasets folder. Null when the sources
/// aren't known to be current, or aren't downloaded automatically.
/// </param>
public sealed record DataSetSourcePreparationResult(
    DataSetSourcePreparationOutcome Outcome,
    DateTimeOffset? RetrievedDate = null,
    DateOnly? LatestRecordDate = null,
    IReadOnlyDictionary<string, string>? SourceHashes = null)
{
    /// <summary>
    /// One value identifying the content of every file in <see cref="SourceHashes"/>, or null when there are none.
    /// </summary>
    public string? SourceFingerprint => SourceHashes == null
        ? null
        : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(
            '\n',
            SourceHashes
                .Select(x => $"{x.Key.ToUpperInvariant()}:{x.Value.ToUpperInvariant()}")
                .Order(StringComparer.Ordinal)))));
}
