using System.Net;
using System.Net.Http.Json;
using Jolisoft.Demo.WebAPI.Services;

internal static class ObjectStorageChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        var root = Path.GetFullPath(Path.Combine("artifacts", "verification", "object-storage", Guid.NewGuid().ToString("N")));
        var store = new FileSystemObjectStorage(root);
        var key = Guid.NewGuid();
        var bytes = Enumerable.Range(0, 100000).Select(i => (byte)i).ToArray();
        using var input = new MemoryStream(bytes);
        var saved = await store.PutAsync("documents", key, "ACME résumé.bin", "application/octet-stream", input, default);
        check(saved.Length == bytes.Length && saved.FileName == "ACME résumé.bin" && input.CanRead,
            "Object upload records metadata and leaves caller stream open");
        var restarted = new FileSystemObjectStorage(root);
        var listing = await restarted.ListAsync("documents", default);
        check(listing.Count == 1 && listing[0] == saved, "Object metadata persists across store instances");
        var download = await restarted.GetAsync("documents", key, default);
        using (var content = download!.Content)
        using (var output = new MemoryStream())
        {
            await content.CopyToAsync(output);
            check(output.ToArray().SequenceEqual(bytes), "Binary download preserves every byte after reopening store");
        }
        await store.PutAsync("documents", Guid.NewGuid(), saved.FileName, saved.ContentType, new MemoryStream([]), default);
        check((await store.ListAsync("documents", default)).Count == 2, "Duplicate filenames have independent object keys; empty files supported");
        try { await store.PutAsync("documents", key, "replacement.bin", saved.ContentType, new MemoryStream([]), default); throw new Exception("Expected collision rejection"); }
        catch (InvalidOperationException) { check(true, "Existing object key cannot be overwritten"); }
        foreach (var name in new[] { "../escape.txt", "..\\escape.txt", "bad\nname", ".." })
        {
            try { await store.PutAsync("documents", Guid.NewGuid(), name, saved.ContentType, new MemoryStream([]), default); throw new Exception("Expected filename rejection"); }
            catch (ArgumentException) { check(true, $"Unsafe filename rejected: {name.Replace('\n', ' ')}"); }
        }
        try { await store.ListAsync("../escape", default); throw new Exception("Expected bucket rejection"); }
        catch (ArgumentException) { check(true, "Bucket paths cannot escape root"); }
        try { await store.PutAsync("documents", Guid.NewGuid(), "large.bin", saved.ContentType, new MemoryStream(new byte[FileSystemObjectStorage.MaxBytes + 1]), default); throw new Exception("Expected size rejection"); }
        catch (ObjectTooLargeException) { check(true, "Actual uploaded bytes are limited to 10 MiB"); }
        try { await store.PutAsync("documents", Guid.NewGuid(), "failure.bin", saved.ContentType, new BrokenInput(), default); throw new Exception("Expected read failure"); }
        catch (IOException) { check(true, "Upload read failure propagates"); }
        check(!Directory.EnumerateDirectories(Path.Combine(root, "documents"), ".upload-*").Any() &&
            (await store.ListAsync("documents", default)).Count == 2, "Failed and oversized uploads leave no partial objects or staging folders");
        check(await store.DeleteAsync("documents", key, default) && !await store.DeleteAsync("documents", key, default) &&
            await store.GetAsync("documents", key, default) == null, "Delete removes an object; missing reads/deletes are explicit");
        check((await store.ListAsync("documents", default)).Count == 1, "Deleting one key preserves a duplicate-name object");
    }

    public static async Task RunHttpAsync(HttpClient client, Action<bool, string> check)
    {
        var bytes = Enumerable.Range(0, 10000).Select(i => (byte)i).ToArray();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", "ACME-http.bin");
        using var uploaded = await client.PostAsync("api/documents", form);
        check(uploaded.StatusCode == HttpStatusCode.Created && uploaded.Headers.Location != null, "HTTP multipart upload returns 201 and download location");
        var metadata = (await uploaded.Content.ReadFromJsonAsync<StoredObject>())!;
        try
        {
            var list = await client.GetFromJsonAsync<StoredObject[]>("api/documents");
            check(list!.Any(item => item.Key == metadata.Key && item.Length == bytes.Length), "HTTP listing includes uploaded metadata");
            using var downloaded = await client.GetAsync($"api/documents/{metadata.Key}");
            check((await downloaded.Content.ReadAsByteArrayAsync()).SequenceEqual(bytes) &&
                downloaded.Content.Headers.ContentDisposition?.DispositionType == "attachment", "HTTP download returns identical binary bytes as attachment");
            using var missingForm = new MultipartFormDataContent();
            using var missing = await client.PostAsync("api/documents", missingForm);
            check(missing.StatusCode == HttpStatusCode.BadRequest, "HTTP upload requires a file");
            using var oversizedForm = new MultipartFormDataContent();
            oversizedForm.Add(new ByteArrayContent(new byte[FileSystemObjectStorage.MaxBytes + 1]), "file", "large.bin");
            using var oversized = await client.PostAsync("api/documents", oversizedForm);
            check(oversized.StatusCode == HttpStatusCode.RequestEntityTooLarge, "HTTP oversized file returns 413");
        }
        finally { using var deleted = await client.DeleteAsync($"api/documents/{metadata.Key}"); }
        using var absent = await client.GetAsync($"api/documents/{metadata.Key}");
        using var absentDelete = await client.DeleteAsync($"api/documents/{metadata.Key}");
        check(absent.StatusCode == HttpStatusCode.NotFound && absentDelete.StatusCode == HttpStatusCode.NotFound,
            "HTTP deleted object download/delete return 404");
    }

    private sealed class BrokenInput : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromException<int>(new IOException("Simulated upload failure"));
    }
}
