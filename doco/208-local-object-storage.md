# Local blob and document storage

Updated: 2026-10-23. Both slices are implemented and verified: filesystem store/controller API, catalog upload/list/download/delete view, production-browser checks and full API-restart persistence verification. Owner tested an upload and confirmed its local storage location on 2026-10-23. Work in passes of about ten minutes.

## 1. Selected technique and lineage

Compared the archived blob interface/implementation in testRepo3's blob-storage project with testRepo6's IDocumentLibrary, IDocumentManagement and DocumentLibrary. The blob boundary offers upload, per-record listing, lookup and delete with category/name/folder metadata. The document library adds stream upload/download, duplicate-name handling and classification, but its implementation couples SharePoint folders to CRM document-location records.

The curated example preserves stream operations, document metadata and independent identity behind `IObjectStorage`. It uses fictional local documents instead of porting cloud SDK clients, business schemas, folder URL construction or CRM/SharePoint orchestration. Historical source paths are provenance; runtime and instructions do not depend on temp.

## 2. Implemented boundary

`IObjectStorage` exposes PutAsync, ListAsync, GetAsync and DeleteAsync using a bucket plus Guid key. `FileSystemObjectStorage` is the local adapter. This is an S3-like service boundary, not an S3 wire-protocol implementation or a promise of compatibility with every provider.

The controller uses one bucket, `documents`, and generates a fresh key per upload. Original filename is metadata, never a disk path. Repeated filenames remain separate objects. Existing keys cannot be overwritten. Metadata includes bucket, key, original filename, supplied content type, byte length and UTC creation time. Download always uses application/octet-stream and an attachment filename.

Each object directory contains `content` and `metadata.json`. Upload streams into a generated staging directory, checks the actual byte count, then publishes both files by renaming the directory within the same filesystem. Failed/oversized uploads clean up their staging directory; incomplete staging directories are excluded from listing. Input stream ownership remains with the caller; download stream ownership passes to the caller (MVC disposes its File result stream).

The default root is `.local-data/objects` under the API content root, ignored by Git. A normal project-based launch uses `Jolisoft.Demo.WebAPI/.local-data/objects`; direct DLL startup from a different directory can use a different content root. Set `LocalObjectStorage__RootPath` to a fixed absolute workspace directory if launching from varying working directories. No SQL table or EF regeneration is required. The in-memory workflow profile still uses persistent document files.

Owner-verified upload location (2026-10-23), using the normal local stack:

```text
C:\Path\To\Source\Jolisoft.Demo.WebAPI\.local-data\objects\documents\2846ab30213a4dd5b6b8f237d17e0526\
    content
    metadata.json
```

Here, `documents` is the bucket and `2846ab30213a4dd5b6b8f237d17e0526` is that upload's generated object key, formatted without hyphens. `content` holds the uploaded bytes; `metadata.json` holds the original filename and other metadata. Each upload gets its own key directory, so this final directory name varies between uploads.

## 3. API and verification

- GET `/api/documents`: metadata list, newest first (key breaks equal-time ties).
- POST `/api/documents`: multipart/form-data with one `file` field; returns 201 plus metadata and download Location.
- GET `/api/documents/{key}`: attachment download, or 404.
- DELETE `/api/documents/{key}`: deletes that object, returning 204; missing object returns 404.

Files may be empty or at most 10 MiB. Missing file/invalid filename yields 400; the tested oversized-file case yields 413. Original filenames support Unicode but reject paths, control characters, dot/dot-dot and names over 150 characters. Bucket names use a narrow lowercase grammar. Multipart HTTP binding may buffer to temporary disk before the adapter reads the stream; this is not a fully unbuffered upload endpoint. Diagnostics retain metadata only for document requests; file bytes are not captured.

Build from the repository root, then run all local API checks:

```powershell
dotnet build .\Jolisoft.Prototypes.slnx
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll
```

With an API running on port 6041, include real HTTP verification:

```powershell
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll --http http://127.0.0.1:6041/
```

Local checks use unique directories under ignored artifacts/verification/object-storage. HTTP checks upload a fictional file and delete their own key. They also clear the diagnostics collector as part of the existing diagnostics checks; use a temporary verification API when preserving current telemetry matters.

Validation on 2026-10-22: full solution build with --no-restore passed with zero errors and 16 existing cryptography-package warnings. All 66 API checks including live HTTP passed: 21 new storage checks plus the prior 45 diagnostics checks. Covered byte-for-byte binary transfer, persistence across newly created store instances, metadata, duplicate filenames, no overwrites, unsafe names/buckets, size enforcement, failed-upload cleanup, missing file binding, attachment headers and deletion/404 behavior. Temporary API used an isolated ignored storage root, no SQL, and was stopped. A full API-process restart check and browser UI remain for slice 2.

## 4. Local limits

One process owns the storage directory; a semaphore serializes operations within that store instance. Multi-process coordination, hostile filesystem changes/symlinks, cloud authentication, versioning, range requests, classification updates, pagination, quotas and crash-recovery tooling are outside this slice. Storage root is trusted local application data, not a shared writable directory. A process killed mid-upload can leave an ignored staging directory; no automatic deletion of owner data is performed. Metadata corruption raises an error instead of silently hiding damaged objects. Atomic publication is not a power-loss durability guarantee.

## 5. Catalog walkthrough and restart verification

Start the normal stack with `.\Start-Local-Stack.ps1`, or `-UseInMemory` for a SQL-free workflow profile, then open `http://localhost:6173/#documents`. The catalog navigation and full-system card link to this separate section.

1. Choose a disposable example file and click **Upload file**. Selecting a file alone does not upload it. The page shows success only after the API accepts it, then refreshes the metadata list. Empty files are supported; files above 10 MiB are rejected.
2. Upload the same filename again to see two independent object keys. **Download** saves the selected object's bytes as a file; content is not rendered as a page.
3. Restart the API with the same content/storage root, then **Refresh documents**. Both files should remain. Unlike in-memory workflow records and diagnostics, document bytes persist on disk.
4. **Delete** reveals a per-file confirmation. **Cancel** leaves it untouched; **Confirm delete** removes that key. Other files with the same name remain separate.
5. API failures show an error and offer refresh through the normal **Refresh documents** action. An unsuccessful upload keeps the selected file available for retry. The page does not automatically retry uploads or deletes.

Repeatable production-browser verification, after backend/catalog builds and dependency installation in ShowcaseShell and DynamicQuestions:

```powershell
node .\scripts\verify-document-storage.mjs
```

Stop the existing local stack first: the script refuses occupied ports 6041/6173. It uses installed Edge and DynamicQuestions' existing Playwright dependency, starts hidden production-preview/API processes, overrides SQL off and storage to a unique ignored `artifacts/verification/document-storage/<run>/objects` directory, and restarts only its own API. It uploads generated fictional bytes, verifies a browser download, then deletes its own test objects. The downloaded test artifact, screenshots and logs remain in that ignored run directory. No owner documents or historical source files are used.

Validation on 2026-10-22: catalog build and lint passed. Production Edge checks passed file selection/disabled upload, 10 MiB client rejection, upload failure/retry, duplicate-name isolation, identical metadata across full API restart, browser download filename and all 100,000 bytes, delete cancellation, failed-delete recovery, refresh failure/recovery and final empty state. Mobile width check passed. Agent inspected desktop/mobile screenshots: readable with no panel overflow. Verification exited successfully after stopping all owned API/UI processes. Backend unchanged in this slice; prior 66 API checks remain backend evidence. Owner visual review is pending. Next recommended extraction: fictional XML serialization workbench.
