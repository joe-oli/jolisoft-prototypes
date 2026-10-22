using System.Text;
using System.Text.Json;
using Jolisoft.Demo.WebAPI.Controllers;
using Jolisoft.Demo.WebAPI.Services;
using Microsoft.AspNetCore.Mvc;

var checks = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
    Console.WriteLine($"PASS: {description}");
    checks++;
}

HttpDiagnosticEntry Entry(int id) => new(id.ToString(), DateTimeOffset.UnixEpoch,
    "POST", "/api/diagnostics/echo", 200, 1,
    HttpBodyPreview.Capture("{}"u8), HttpBodyPreview.Omitted("Not captured"));

var collector = new LocalHttpDiagnostics();
var controller = new DiagnosticsController(collector);
Check(collector.Snapshot().Count == 0, "Collector starts empty");
for (var i = 0; i < 23; i++) collector.Add(Entry(i));
var snapshot = collector.Snapshot();
Check(snapshot.Count == 20 && snapshot.Select(e => e.CorrelationId)
    .SequenceEqual(Enumerable.Range(3, 20).Select(i => i.ToString())), "Oldest entries evicted at capacity");
collector.Add(Entry(23));
Check(snapshot[0].CorrelationId == "3", "Snapshots remain stable after writes");
Check(controller.List().Result is OkObjectResult { Value: IReadOnlyList<HttpDiagnosticEntry> rows }
    && rows.Count == 20 && rows[^1].CorrelationId == "23", "List controller returns collector entries");
Check(controller.Clear() is NoContentResult && collector.Snapshot().Count == 0,
    "Clear controller empties collector and returns 204");
Check(snapshot.Count == 20, "Clear does not alter existing snapshots");

var empty = HttpBodyPreview.Capture([]);
Check(empty.Text == "" && !empty.Truncated && empty.OmissionReason == null, "Empty captured body differs from omission");
var exact = HttpBodyPreview.Capture(Encoding.UTF8.GetBytes(new string('x', 4096)));
Check(exact.Text?.Length == 4096 && !exact.Truncated, "Exact 4 KiB body is complete");
var large = HttpBodyPreview.Capture(Encoding.UTF8.GetBytes(new string('x', 10000)));
Check(large.Text?.Length == 4096 && large.Truncated, "Large body preview capped at 4 KiB");
var unicode = HttpBodyPreview.Capture(Encoding.UTF8.GetBytes(new string('x', 4095) + "😀end"));
Check(unicode.Text == new string('x', 4095) && unicode.Truncated,
    "UTF-8 preview drops a code point split by the byte limit");
Check(HttpBodyPreview.Capture("{}"u8, hasMoreBytes: true).Truncated,
    "Partial readers can mark additional uncaptured bytes");
var omitted = HttpBodyPreview.Omitted("Binary content");
Check(omitted.Text == null && !omitted.Truncated && omitted.OmissionReason == "Binary content",
    "Omission has an explicit reason");

using var document = JsonDocument.Parse(JsonSerializer.Serialize(new { service = "ACME", message = new string('x', 10000) }));
Check(controller.Echo(document.RootElement).Result is OkObjectResult { Value: JsonElement echoed }
    && echoed.GetProperty("service").GetString() == "ACME"
    && echoed.GetProperty("message").GetString()?.Length == 10000,
    "Echo controller preserves complete JSON beyond preview limit");
Parallel.For(0, 1000, i => { collector.Add(Entry(i)); _ = collector.Snapshot(); });
Check(collector.Snapshot().Count == 20, "Concurrent writes and snapshots retain bounded capacity");
await MiddlewareChecks.RunAsync(Check);
await ObjectStorageChecks.RunAsync(Check);
XmlSerializationChecks.Run(Check);
ClaimProfileChecks.Run(Check);
await FixturePolicyChecks.RunAsync(Check);

if (args is ["--http", var baseUrl])
{
    using var client = new HttpClient { BaseAddress = new Uri(baseUrl) };
    using var initialClear = await client.DeleteAsync("api/diagnostics");
    var listed = await client.GetAsync("api/diagnostics");
    Check(listed.IsSuccessStatusCode && await listed.Content.ReadAsStringAsync() == "[]",
        "HTTP list/clear routes do not record themselves");
    var payload = document.RootElement.GetRawText();
    using var response = await client.PostAsync("api/diagnostics/echo",
        new StringContent(payload, Encoding.UTF8, "application/json"));
    using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    Check(response.IsSuccessStatusCode && body.RootElement.GetProperty("message").GetString()?.Length == 10000,
        "HTTP JSON binding and response serialization preserve a large echo payload");
    using var malformed = await client.PostAsync("api/diagnostics/echo",
        new StringContent("{", Encoding.UTF8, "application/json"));
    Check(malformed.StatusCode == System.Net.HttpStatusCode.BadRequest, "HTTP malformed JSON rejected with 400");
    using var binary = await client.PostAsync("api/diagnostics/echo", new ByteArrayContent([1, 2, 3]));
    Check(binary.StatusCode == System.Net.HttpStatusCode.UnsupportedMediaType,
        "HTTP echo rejects non-JSON content with 415");
    using var captured = JsonDocument.Parse(await client.GetStringAsync("api/diagnostics"));
    var entries = captured.RootElement.EnumerateArray().ToArray();
    Check(entries.Length == 3 && entries.Select(e => e.GetProperty("statusCode").GetInt32()).SequenceEqual(new[] { 200, 400, 415 }),
        "HTTP capture records successful and rejected echo requests");
    Check(entries[0].GetProperty("requestBody").GetProperty("truncated").GetBoolean() &&
        entries[0].GetProperty("responseBody").GetProperty("truncated").GetBoolean() &&
        entries[0].GetProperty("responseBody").GetProperty("text").GetString()?.Length == 4096,
        "HTTP large request and response previews are bounded and marked truncated");
    Check(entries[2].GetProperty("requestBody").GetProperty("text").ValueKind == JsonValueKind.Null &&
        entries[2].GetProperty("requestBody").GetProperty("omissionReason").GetString() != null,
        "HTTP binary request preview explicitly omitted");
    using var cleared = await client.DeleteAsync("api/diagnostics");
    Check(cleared.StatusCode == System.Net.HttpStatusCode.NoContent, "HTTP clear route returns 204");
    Check(await client.GetStringAsync("api/diagnostics") == "[]", "HTTP collector stays empty after clear and refresh");
    await ObjectStorageChecks.RunHttpAsync(client, Check);
    await XmlSerializationChecks.RunHttpAsync(client, Check);
    await FixturePolicyChecks.RunHttpAsync(client, Check);
}
Console.WriteLine($"All {checks} API checks passed.");
