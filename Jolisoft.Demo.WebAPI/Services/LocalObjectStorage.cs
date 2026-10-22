using System.Text.Json;
using System.Text.RegularExpressions;

namespace Jolisoft.Demo.WebAPI.Services;

public sealed record StoredObject(string Bucket, Guid Key, string FileName, string ContentType, long Length, DateTimeOffset CreatedAt);
public sealed record ObjectDownload(StoredObject Metadata, Stream Content);

// A small bucket/key boundary inspired by object storage, not an S3 protocol implementation.
public interface IObjectStorage
{
    Task<StoredObject> PutAsync(string bucket, Guid key, string fileName, string contentType, Stream content, CancellationToken cancellationToken);
    Task<IReadOnlyList<StoredObject>> ListAsync(string bucket, CancellationToken cancellationToken);
    Task<ObjectDownload?> GetAsync(string bucket, Guid key, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(string bucket, Guid key, CancellationToken cancellationToken);
}

public sealed class ObjectTooLargeException() : Exception("Files may contain at most 10 MiB.");

public sealed class FileSystemObjectStorage(string rootPath) : IObjectStorage
{
    public const long MaxBytes = 10 * 1024 * 1024;
    private readonly string root = Path.GetFullPath(rootPath);
    // One process owns this local demo directory. Serialize mutations and metadata reads.
    private readonly SemaphoreSlim gate = new(1, 1);

    private string BucketPath(string bucket)
    {
        if (!Regex.IsMatch(bucket, "^[a-z][a-z0-9-]{2,31}$", RegexOptions.CultureInvariant))
            throw new ArgumentException("Invalid bucket name.");
        return Path.Combine(root, bucket);
    }

    public async Task<StoredObject> PutAsync(string bucket, Guid key, string fileName, string contentType, Stream content, CancellationToken cancellationToken)
    {
        var bucketPath = BucketPath(bucket);
        if (key == Guid.Empty) throw new ArgumentException("Object key is required.");
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 150 || fileName is "." or ".." ||
            fileName.Any(character => char.IsControl(character) || character is '/' or '\\'))
            throw new ArgumentException("Use a file name of 1–150 characters without paths or control characters.");
        if (string.IsNullOrWhiteSpace(contentType) || contentType.Length > 200 || contentType.Any(char.IsControl))
            throw new ArgumentException("Invalid content type.");

        await gate.WaitAsync(cancellationToken);
        string? staging = null;
        try
        {
            Directory.CreateDirectory(bucketPath);
            var target = Path.Combine(bucketPath, key.ToString("N"));
            if (Directory.Exists(target)) throw new InvalidOperationException("Object key already exists.");
            staging = Path.Combine(bucketPath, $".upload-{Guid.NewGuid():N}");
            Directory.CreateDirectory(staging);
            long length = 0;
            await using (var output = new FileStream(Path.Combine(staging, "content"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken)) != 0)
                {
                    length += read;
                    if (length > MaxBytes) throw new ObjectTooLargeException();
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }
            var metadata = new StoredObject(bucket, key, fileName, contentType, length, DateTimeOffset.UtcNow);
            await File.WriteAllTextAsync(Path.Combine(staging, "metadata.json"), JsonSerializer.Serialize(metadata), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            // Publish content and metadata together, in the same filesystem.
            Directory.Move(staging, target);
            staging = null;
            return metadata;
        }
        finally
        {
            // Only generated staging directories within the validated bucket are removed.
            try { if (staging != null) Directory.Delete(staging, recursive: true); }
            finally { gate.Release(); }
        }
    }

    public async Task<IReadOnlyList<StoredObject>> ListAsync(string bucket, CancellationToken cancellationToken)
    {
        var directory = BucketPath(bucket);
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!Directory.Exists(directory)) return [];
            var result = new List<StoredObject>();
            foreach (var child in Directory.EnumerateDirectories(directory))
            {
                if (!Guid.TryParseExact(Path.GetFileName(child), "N", out _)) continue;
                result.Add(await ReadMetadata(child, cancellationToken));
            }
            return result.OrderByDescending(item => item.CreatedAt).ThenBy(item => item.Key).ToArray();
        }
        finally { gate.Release(); }
    }

    public async Task<ObjectDownload?> GetAsync(string bucket, Guid key, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(BucketPath(bucket), key.ToString("N"));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!Directory.Exists(directory)) return null;
            var metadata = await ReadMetadata(directory, cancellationToken);
            var stream = new FileStream(Path.Combine(directory, "content"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 81920, true);
            return new(metadata, stream);
        }
        finally { gate.Release(); }
    }

    public async Task<bool> DeleteAsync(string bucket, Guid key, CancellationToken cancellationToken)
    {
        var directory = Path.Combine(BucketPath(bucket), key.ToString("N"));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (!Directory.Exists(directory)) return false;
            // The bucket is validated and the child name is a formatted Guid.
            Directory.Delete(directory, recursive: true);
            return true;
        }
        finally { gate.Release(); }
    }

    private static async Task<StoredObject> ReadMetadata(string directory, CancellationToken cancellationToken)
        => JsonSerializer.Deserialize<StoredObject>(await File.ReadAllTextAsync(Path.Combine(directory, "metadata.json"), cancellationToken))
            ?? throw new InvalidDataException("Object metadata is missing.");
}
