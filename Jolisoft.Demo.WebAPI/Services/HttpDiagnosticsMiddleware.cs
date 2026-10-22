using System.Diagnostics;
using Microsoft.Net.Http.Headers;

namespace Jolisoft.Demo.WebAPI.Services;

public sealed class HttpDiagnosticsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, LocalHttpDiagnostics diagnostics)
    {
        // Reading/clearing the collector must not add entries or capture its own payload.
        if (context.Request.Path.Equals(new PathString("/api/diagnostics")) &&
            (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method)))
        {
            await next(context);
            return;
        }

        var startedAt = DateTimeOffset.UtcNow;
        var timer = Stopwatch.StartNew();
        var selected = HttpMethods.IsPost(context.Request.Method) &&
            context.Request.Path.Equals(new PathString("/api/diagnostics/echo"));
        var requestPreview = HttpBodyPreview.Omitted("Endpoint not selected for body capture");
        var originalResponse = context.Response.Body;
        var failed = false;
        using var response = new PreviewForwardingStream(originalResponse, () => selected &&
            IsUtf8Json(context.Response.ContentType) && !context.Response.Headers.ContainsKey("Content-Encoding"));

        try
        {
            if (selected)
            {
                requestPreview = HttpBodyPreview.Omitted("Only unencoded UTF-8 JSON is captured");
                if (IsUtf8Json(context.Request.ContentType) && !context.Request.Headers.ContainsKey("Content-Encoding"))
                {
                    // Read just enough to distinguish an exact-size body from a truncated one.
                    // ASP.NET buffers larger downstream reads to disk, rather than retaining them here.
                    context.Request.EnableBuffering(bufferThreshold: HttpBodyPreview.LimitBytes + 1);
                    var body = context.Request.Body;
                    var position = body.Position;
                    var prefix = new byte[HttpBodyPreview.LimitBytes + 1];
                    var length = 0;
                    try
                    {
                        while (length < prefix.Length)
                        {
                            var read = await body.ReadAsync(prefix.AsMemory(length), context.RequestAborted);
                            if (read == 0) break;
                            length += read;
                        }
                        requestPreview = HttpBodyPreview.Capture(prefix.AsSpan(0, length));
                    }
                    finally { body.Position = position; }
                }
            }
            context.Response.Body = response;
            await next(context);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            context.Response.Body = originalResponse;
            var responsePreview = failed
                ? HttpBodyPreview.Omitted("Pipeline failed; response may be incomplete")
                : !selected ? HttpBodyPreview.Omitted("Endpoint not selected for body capture")
                : response.GetPreview();
            diagnostics.Add(new(context.TraceIdentifier, startedAt, context.Request.Method,
                context.Request.Path.Value ?? "/", failed && !context.Response.HasStarted ? 500 : context.Response.StatusCode,
                timer.Elapsed.TotalMilliseconds, requestPreview, responsePreview, failed));
        }
    }

    private static bool IsUtf8Json(string? contentType)
    {
        if (!MediaTypeHeaderValue.TryParse(contentType, out var parsed)) return false;
        var media = parsed.MediaType.Value;
        return (string.Equals(media, "application/json", StringComparison.OrdinalIgnoreCase) ||
                (media?.StartsWith("application/", StringComparison.OrdinalIgnoreCase) == true &&
                 media.EndsWith("+json", StringComparison.OrdinalIgnoreCase))) &&
            (!parsed.Charset.HasValue || string.Equals(parsed.Charset.Value.Trim('"'), "utf-8", StringComparison.OrdinalIgnoreCase));
    }

    // Fixed-size tee: each write reaches the original stream immediately. Disposing
    // this wrapper never disposes the server-owned response stream.
    private sealed class PreviewForwardingStream(Stream destination, Func<bool> eligible) : Stream
    {
        private readonly byte[] prefix = new byte[HttpBodyPreview.LimitBytes];
        private int length;
        private bool truncated;
        private bool excluded;

        private void Capture(ReadOnlySpan<byte> bytes)
        {
            if (!eligible()) { excluded = true; return; }
            var take = Math.Min(bytes.Length, prefix.Length - length);
            bytes[..take].CopyTo(prefix.AsSpan(length));
            length += take;
            truncated |= take < bytes.Length;
        }

        public HttpBodyPreview GetPreview() => excluded || !eligible()
            ? HttpBodyPreview.Omitted("Only unencoded UTF-8 JSON is captured")
            : HttpBodyPreview.Capture(prefix.AsSpan(0, length), truncated);

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> buffer) { destination.Write(buffer); Capture(buffer); }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken token)
            => WriteAsync(buffer.AsMemory(offset, count), token).AsTask();
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken token = default)
        {
            await destination.WriteAsync(buffer, token);
            Capture(buffer.Span);
        }
        public override void Flush() => destination.Flush();
        public override Task FlushAsync(CancellationToken token) => destination.FlushAsync(token);
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => destination.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
