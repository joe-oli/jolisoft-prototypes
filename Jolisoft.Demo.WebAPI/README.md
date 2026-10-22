# Jolisoft.Demo.WebAPI

The first .NET 10 backend slice for the Jolisoft prototype collection.

Local documents have a filesystem-backed upload/list/download/delete API at `/api/documents`, behind `IObjectStorage`. Uploads use a multipart `file` field, generated keys and a 10 MiB limit. Storage is ignored local data; no SQL or cloud connection is required. The catalog view is available at http://localhost:6173/#documents. See [storage guide](../doco/208-local-object-storage.md) for configuration, verification and limits.

It demonstrates:

- ASP.NET Core controller boundaries
- A minimal audited workflow model
- Middleware request timing and structured logging
- An `IWorkflowStore` persistence abstraction
- Offline in-memory execution by default
- Optional EF Core SQL Server/LocalDB persistence
- A fake ACME platform boundary
- A separate `Jolisoft.Demo.EFLayer` containing database-first generated EF classes

See `../doco/201-full-system-slice.md` and `../doco/301-first-slice-run.md` for design and run instructions.

Local HTTP diagnostics provides GET/DELETE `/api/diagnostics` and JSON-only POST `/api/diagnostics/echo`, with a 20-entry in-memory collector and bounded 4 KiB UTF-8 previews. Middleware records metadata and captures bodies only for the fictional echo endpoint; other bodies, headers and query strings are omitted. Collector GET/DELETE do not record themselves. Responses are forwarded in full; downstream failures propagate and restore the original response stream. The catalog diagnostics view is available at http://localhost:6173/#diagnostics. See [diagnostics plan and checks](../doco/205-local-http-diagnostics-plan.md) for commands, capture rules and temporary request-buffering limits.
