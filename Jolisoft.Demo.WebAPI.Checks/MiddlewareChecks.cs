using System.Text;
using System.Text.Json;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Http;

internal static class MiddlewareChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        var largeJson = Encoding.UTF8.GetBytes("{\"service\":\"ACME\",\"message\":\"" + new string('x', 50000) + "\"}");
        var collector = new LocalHttpDiagnostics();
        var context = Context(largeJson);
        var originalResponse = context.Response.Body;
        var middleware = new HttpDiagnosticsMiddleware(async http =>
        {
            using var received = new MemoryStream();
            await http.Request.Body.CopyToAsync(received);
            check(received.ToArray().SequenceEqual(largeJson), "Non-seekable request rewound; downstream receives all 50 KiB");
            http.Response.ContentType = "application/json; charset=utf-8";
            http.Response.Body.Write(largeJson, 0, 17);
            await http.Response.Body.WriteAsync(largeJson.AsMemory(17));
            await http.Response.Body.FlushAsync();
            check(originalResponse.Length == largeJson.Length, "Response forwarded completely before downstream returns");
        });
        try { await middleware.InvokeAsync(context, collector); }
        finally { await context.Request.Body.DisposeAsync(); }
        var entry = collector.Snapshot().Single();
        check(ReferenceEquals(context.Response.Body, originalResponse) && originalResponse.CanWrite,
            "Success restores original response stream and leaves it open");
        check(((MemoryStream)originalResponse).ToArray().SequenceEqual(largeJson), "Mixed sync/async writes preserve response bytes");
        check(entry.RequestBody.Text?.Length == 4096 && entry.ResponseBody.Text?.Length == 4096 &&
            entry.RequestBody.Truncated && entry.ResponseBody.Truncated, "Large middleware previews capped and marked truncated");
        check(entry.CorrelationId == "ACME-TRACE" && entry.DurationMilliseconds >= 0 && entry.StatusCode == 200 && !entry.Failed,
            "Entry records correlation, timing, status and outcome");
        var serialized = JsonSerializer.Serialize(entry);
        check(!serialized.Contains("PRIVATE-TOKEN") && !serialized.Contains("private-query"), "Headers and query strings excluded from entries");

        var exactContext = Context(Encoding.UTF8.GetBytes(new string('x', 4096)));
        await new HttpDiagnosticsMiddleware(async http =>
        {
            http.Response.ContentType = "application/json";
            await http.Response.Body.WriteAsync(new byte[4096]);
        }).InvokeAsync(exactContext, collector);
        await exactContext.Request.Body.DisposeAsync();
        check(!collector.Snapshot()[^1].RequestBody.Truncated && !collector.Snapshot()[^1].ResponseBody.Truncated,
            "Exact-limit middleware bodies are not marked truncated");

        var failureContext = Context([]);
        var failureStream = failureContext.Response.Body;
        var expected = new InvalidOperationException("Simulated downstream failure");
        Exception? actual = null;
        try
        {
            await new HttpDiagnosticsMiddleware(async http =>
            {
                http.Response.ContentType = "application/json";
                await http.Response.Body.WriteAsync("{\"partial\":"u8.ToArray());
                throw expected;
            }).InvokeAsync(failureContext, collector);
        }
        catch (InvalidOperationException error) { actual = error; }
        finally { await failureContext.Request.Body.DisposeAsync(); }
        check(ReferenceEquals(actual, expected), "Downstream exception propagates unchanged");
        check(ReferenceEquals(failureContext.Response.Body, failureStream) && failureStream.CanWrite,
            "Failure restores response stream without disposing it");
        var failed = collector.Snapshot()[^1];
        check(failed.Failed && failed.StatusCode == 500 && failed.ResponseBody.Text == null && failed.ResponseBody.OmissionReason != null,
            "Failure entry explicitly omits potentially incomplete response");

        foreach (var contentType in new[] { "application/octet-stream", "multipart/form-data; boundary=ACME", "application/json; charset=utf-16" })
        {
            var excluded = Context([1, 2, 3], contentType);
            await new HttpDiagnosticsMiddleware(async http =>
            {
                check(http.Request.Body.Position == 0, $"Excluded {contentType} request is not consumed");
                http.Response.ContentType = contentType;
                await http.Response.Body.WriteAsync(new byte[] { 1, 2, 3 });
            }).InvokeAsync(excluded, collector);
            var result = collector.Snapshot()[^1];
            check(result.RequestBody.Text == null && result.ResponseBody.Text == null && result.ResponseBody.OmissionReason != null,
                $"Explicit omission for {contentType} bodies");
            check(((MemoryStream)excluded.Response.Body).ToArray().SequenceEqual(new byte[] { 1, 2, 3 }),
                $"Excluded {contentType} response bytes preserved");
        }

        var unselected = Context(largeJson);
        unselected.Request.Path = "/api/workflows";
        await new HttpDiagnosticsMiddleware(async http =>
        {
            http.Response.ContentType = "application/json";
            await http.Response.Body.WriteAsync(largeJson);
        }).InvokeAsync(unselected, collector);
        check(collector.Snapshot()[^1].RequestBody.Text == null && collector.Snapshot()[^1].ResponseBody.Text == null,
            "Bodies omitted outside selected fictional endpoint");

        var encoded = Context(largeJson);
        encoded.Request.Headers.ContentEncoding = "gzip";
        await new HttpDiagnosticsMiddleware(async http =>
        {
            http.Response.ContentType = "application/json";
            http.Response.Headers.ContentEncoding = "gzip";
            await http.Response.Body.WriteAsync(largeJson);
        }).InvokeAsync(encoded, collector);
        check(collector.Snapshot()[^1].RequestBody.Text == null && collector.Snapshot()[^1].ResponseBody.Text == null,
            "Encoded bodies omitted even when content type is JSON");
    }

    private static DefaultHttpContext Context(byte[] request, string contentType = "application/json")
    {
        var context = new DefaultHttpContext { TraceIdentifier = "ACME-TRACE" };
        context.Request.Method = "POST";
        context.Request.Path = "/api/diagnostics/echo";
        context.Request.QueryString = new QueryString("?private-query=true");
        context.Request.Headers.Authorization = "Bearer PRIVATE-TOKEN";
        context.Request.ContentType = contentType;
        context.Request.Body = new NonSeekableBody(request);
        context.Response.Body = new MemoryStream();
        return context;
    }

    private sealed class NonSeekableBody(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
