using System.Text;

namespace Jolisoft.Demo.WebAPI.Services;

// Only selected fictional JSON endpoints will supply previews. Never supply headers.
public sealed record HttpBodyPreview
{
    public const int LimitBytes = 4096;

    private HttpBodyPreview(string? text, bool truncated, string? omissionReason)
        => (Text, Truncated, OmissionReason) = (text, truncated, omissionReason);

    public string? Text { get; }
    public bool Truncated { get; }
    public string? OmissionReason { get; }

    public static HttpBodyPreview Omitted(string reason) => new(null, false, reason);

    public static HttpBodyPreview Capture(ReadOnlySpan<byte> utf8, bool hasMoreBytes = false)
    {
        var count = Math.Min(utf8.Length, LimitBytes);
        var truncated = hasMoreBytes || utf8.Length > LimitBytes;
        Span<char> characters = stackalloc char[LimitBytes];
        // Don't emit a replacement character for a code point cut at the preview boundary.
        Encoding.UTF8.GetDecoder().Convert(utf8[..count], characters, flush: !truncated,
            out _, out var charsUsed, out _);
        return new(new string(characters[..charsUsed]), truncated, null);
    }
}

public sealed record HttpDiagnosticEntry(
    string CorrelationId,
    DateTimeOffset StartedAt,
    string Method,
    string Path,
    int StatusCode,
    double DurationMilliseconds,
    HttpBodyPreview RequestBody,
    HttpBodyPreview ResponseBody,
    bool Failed = false);

// Process-local demonstration telemetry. Snapshots are oldest first.
public sealed class LocalHttpDiagnostics
{
    public const int Capacity = 20;
    private readonly object gate = new();
    private readonly Queue<HttpDiagnosticEntry> entries = new(Capacity);

    public void Add(HttpDiagnosticEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (gate)
        {
            if (entries.Count == Capacity) entries.Dequeue();
            entries.Enqueue(entry);
        }
    }

    public IReadOnlyList<HttpDiagnosticEntry> Snapshot()
    {
        lock (gate) return entries.ToArray();
    }

    public void Clear()
    {
        lock (gate) entries.Clear();
    }
}
