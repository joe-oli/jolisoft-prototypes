# Local HTTP diagnostics extraction

Updated: 2026-10-22. Status: all three slices implemented, with production-browser verification and agent inspection of desktop/mobile screenshots. Owner tested the view on 2026-10-22 and reported no errors. Implementation passes are about ten minutes. WPFTools and the selected RJSF/AJV chapter remain closed.

## 1. Source and current gap

The request and response body middleware under `temp/testRepo3/LogToAppInsightsSolution/LogToAppInsightsWebAPI/Middlewares/` and `temp/testRepo6/TryoutWebApi_v2/Middlewares/` are byte-for-byte identical, verified by SHA256. Preserve one technique rather than separate versions.

The request middleware enables buffering, reads POST/PUT bodies with a leave-open reader and rewinds before downstream processing. The response middleware swaps in a memory stream, captures the response, copies it to the original stream, and restores that stream in finally. Both attach text to Application Insights request telemetry. Neither implementation bounds captured body length or response buffering.

The active API retains `Services/RequestTimingMiddleware.cs` for logging. `HttpDiagnosticsMiddleware` adds bounded local request/response diagnostics, visible in the catalog's separate diagnostics section.

## 2. Proposed runnable example

Add a bounded local diagnostics collector to the existing controller API and a separate diagnostics view in the catalog. Keep the timing technique, request rewind and guaranteed response-stream restoration. Replace the cloud telemetry destination with an in-memory local sink.

Each entry should show correlation ID, method, path, status, duration, request/response previews and truncation/omission indicators. Use a small fixed capacity, initially 20 entries, and bounded previews, initially 4 KiB each. Capture body previews only for selected fictional JSON demo endpoints; omit credentials/authorization headers, multipart uploads and binary streams. A body exceeding the preview limit must still reach the controller/client in full.

For responses, prefer forwarding bytes to the original stream while retaining a bounded preview, rather than buffering the entire response in memory. Restore the original response stream even when downstream processing throws. Keep failure propagation intact and make omission/truncation visible in diagnostics.

The diagnostics view should have meaningful actions: make a sample request, refresh entries and clear the local collector. Restart clears this collector; it is demonstration telemetry, not persistent audit storage. No new SQL table, EF regeneration, cloud account or API port is required.

## 3. Short implementation slices

1. **Complete, 2026-10-22:** implement the collector and controller access with a small fictional JSON echo endpoint. Verify eviction, body limits and controller output independently of the UI.
2. **Complete, 2026-10-22:** add request/response capture and stream-preservation checks, including downstream failure, large bodies and excluded binary content.
3. **Complete, 2026-10-22:** add the separate visible diagnostics view and run guide; verify captured requests, response integrity and clear/refresh actions in production-browser checks and inspect desktop/mobile screenshots. Owner visual review remains available.

Keep each pass near ten minutes and report a buildable checkpoint or any remaining issue. All three slices are implemented.

### Slice 1 checkpoint and run instructions

`LocalHttpDiagnostics` is a thread-safe singleton retaining the latest 20 immutable entries, oldest first. Snapshots survive later additions/clears unchanged. `HttpBodyPreview` caps UTF-8 input at 4096 bytes, drops a character split at the preview boundary, and distinguishes truncated capture from omitted content. Entries hold correlation ID, start time, method, path, status, duration and both previews.

Controller routes:

- `GET /api/diagnostics`: list entries as JSON.
- `DELETE /api/diagnostics`: clear entries, returning 204.
- `POST /api/diagnostics/echo`: echo the complete parsed JSON value. Malformed JSON returns 400; non-JSON media types return 415. JSON formatting need not be byte-identical.

Automatic recording is provided by slice 2's middleware below. There is no public endpoint for inserting arbitrary diagnostics. The echo controller does not implement its own body logging.

After building the root solution, run the collector/controller checks without any running server:

```powershell
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll
```

For additional HTTP checks, start the API on port 6041 using the normal launcher or the direct command in `301-first-slice-run.md`. In another terminal run:

```powershell
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll --http http://127.0.0.1:6041/
```

The HTTP checks clear diagnostics before and after verification, send only fictional ACME JSON and do not touch workflows or SQL. They verify captured entries as well as controller responses.

Validation on 2026-10-22: root solution build passed with zero errors and 32 NuGet vulnerability warnings concerning existing System.Security.Cryptography.Pkcs/Xml dependencies. No dependency versions changed in this slice; investigate these warnings separately. All 19 collector/controller/HTTP checks passed, including capacity eviction, concurrent writes, snapshot isolation, UTF-8 boundaries, 10,000-character echo integrity, and 400/415/204 responses. The temporary hidden API used port 6041 without SQL and was stopped afterward. No database schema, EF output, frontend or historical archive changes were required.

### Slice 2 checkpoint and limits

`HttpDiagnosticsMiddleware` records method, path (without query string), ASP.NET trace ID, start time, elapsed milliseconds, status and a failure flag. No headers or exception messages are stored. GET/DELETE `/api/diagnostics` are excluded to keep refresh/clear meaningful. Other endpoints record metadata with explicit body-omission reasons.

Only POST `/api/diagnostics/echo` is selected for body previews. Each body must have an application/json or application/*+json content type, no Content-Encoding, and an absent or UTF-8 charset. Binary, multipart, differently encoded and unrelated endpoint bodies are omitted. This is a local fictional demonstration, not general-purpose production request logging.

Request capture reads at most 4097 bytes through ASP.NET EnableBuffering and restores the previous stream position before controller execution. The extra byte distinguishes an exact 4096-byte body from truncation. Larger downstream request reads can spill ASP.NET's replay buffer to temporary disk; the limit applies to retained diagnostic previews, not to total request size or temporary spool usage. Normal server request limits still apply.

The response wrapper forwards sync/async writes and flushes immediately, keeping a fixed 4096-byte prefix instead of buffering the full response. It leaves the original stream open and restores it in finally. Pipeline exceptions propagate unchanged; failed entries omit the potentially incomplete response and set Failed. Before headers start, their recorded status is 500; after headers start it remains the started status. This records the middleware's observation, not a guarantee of an outer error handler's eventual response or client receipt. The wrapper is intended for the selected controller JSON example, not a complete streaming/file-transfer instrumentation system.

Validation on 2026-10-22: full solution build with --no-restore passed, zero errors and 16 existing NuGet cryptography warnings (no dependency changes). All 36 collector/controller/middleware checks passed; with live HTTP checks, all 45 passed. Covered non-seekable request rewind and full 50 KiB delivery, immediate full response forwarding, mixed sync/async writes, exact/oversized previews, original stream restoration and unchanged exception propagation, excluded content, encoded bodies, header/query omission, real 200/400/415 capture, and clear/refresh behavior. Temporary hidden API on port 6041 was stopped. No database, EF, frontend or historical source changes. Next: slice 3 catalog view and visual verification.

### Slice 3: catalog walkthrough and browser verification

Start the normal stack using `.\Start-Local-Stack.ps1` (or `-UseInMemory` for a SQL-free run), then open `http://localhost:6173/#diagnostics`. Navigation and the full-system card link to this separate section.

1. Click **Clear collector** to start empty.
2. Choose **Small JSON**, then **Make sample request**. The page verifies the full echo and shows complete previews, status, timestamp, duration and correlation ID.
3. Choose **Large JSON (over 4 KiB)** and make another request. All 13,000 message characters return intact; both previews show **Truncated at 4 KiB**. Expand **Full echoed JSON** to inspect the complete response.
4. **Refresh entries** reads the latest 20 entries, newest first, without adding an entry. Workflow requests demonstrate body omission.
5. **Clear collector** empties telemetry and the displayed echo. API restart clears telemetry. API errors warn that entries may be stale; refresh recovers once the API is available.

After building the backend/catalog and installing ShowcaseShell and DynamicQuestions dependencies, stop any existing stack and run:

```powershell
node .\scripts\verify-http-diagnostics.mjs
```

The script uses DynamicQuestions' existing Playwright dependency and installed Edge. It refuses occupied ports 6041/6173, starts hidden API and production-preview processes with the in-memory profile, and stops its own processes. It sends fictional echoes, reads workflows for omission, and clears the temporary collector; no SQL or workflow writes. Screenshots/logs are under ignored `artifacts/verification/http-diagnostics/`.

Validation on 2026-10-22: catalog production build and lint passed. Production-browser checks passed small/large echo integrity, complete/truncated/omitted previews, refresh without extra entries, clear, API-error recovery and mobile layout. Agent inspected desktop.png and mobile.png: readable with no diagnostics-panel horizontal overflow. Temporary API/UI stopped. Backend unchanged; previous 45 backend/HTTP checks remain the backend evidence. Owner subsequently tested the view on 2026-10-22 and reported no errors.

## 4. Following candidates

Local object/document storage is next: preserve upload/list/download/delete behind an S3-like interface, initially backed by files, with a controller and small browser view. Compare the archived blob and SharePoint/CRM library boundaries before selecting naming and metadata.

XML serialization follows: extract a fictional round trip showing element order, namespaces and nullable values from the integration-tool experiments. The historical desktop tool's database, WCF, email and SignalR integrations do not need to be ported to demonstrate that technique.
