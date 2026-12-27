namespace ClimateExplorer.Core.InputOutput;

using System.Collections.Concurrent;
using System.Security.Cryptography;

/// <summary>
/// Records the hash of the exact bytes <see cref="DataReaderFunctions"/> parses, for reads made in the async flow
/// that started it. Hashing a file separately from reading it proves nothing on App Service's shared storage,
/// where two reads just after the file is replaced can return different versions.
/// </summary>
public sealed class SourceFileReadLog : IDisposable
{
    private static readonly AsyncLocal<SourceFileReadLog?> CurrentLog = new();
    private readonly SourceFileReadLog? previous = CurrentLog.Value;
    private readonly ConcurrentDictionary<(string RelativePath, string Sha256), bool> reads = new();

    private SourceFileReadLog()
    {
    }

    internal static SourceFileReadLog? Current => CurrentLog.Value;

    public static SourceFileReadLog Start()
    {
        var log = new SourceFileReadLog();
        CurrentLog.Value = log;
        return log;
    }

    /// <summary>
    /// Whether every expected file was read, and every read of it returned the expected content.
    /// </summary>
    /// <param name="expectedHashes">SHA-256 hashes (hex) by path relative to the datasets folder.</param>
    public bool Matches(IReadOnlyDictionary<string, string> expectedHashes)
    {
        return expectedHashes.All(expected =>
        {
            var path = NormalisePath(expected.Key);
            var hashes = reads.Keys.Where(x => x.RelativePath == path).Select(x => x.Sha256).ToList();
            return hashes.Count > 0 && hashes.All(x => string.Equals(x, expected.Value, StringComparison.OrdinalIgnoreCase));
        });
    }

    public void Dispose()
    {
        CurrentLog.Value = previous;
    }

    internal void Record(string relativePath, byte[] content)
    {
        reads.TryAdd((NormalisePath(relativePath), Convert.ToHexString(SHA256.HashData(content))), true);
    }

    private static string NormalisePath(string relativePath)
    {
        return relativePath.Replace('\\', '/').ToUpperInvariant();
    }
}
