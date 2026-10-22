# Source inventory and next extraction

Surveyed: 2026-10-03; selected reviews and current checklist updated through 2026-10-23. This is a working inventory of project families and selected source techniques, not a claim that every archived file has been reviewed or salvaged. Everything under root `temp/` remains read-only.

## 0. End-of-session checklist — 23 October 2026

This is the current completion/TODO list for resuming later. Detailed source notes below and older chronological handoff entries do not override this checklist.

| Item | Current state | Reference |
| --- | --- | --- |
| SQL-backed workflow, hosted DynamicQuestions, RJSF foundations and selected WPFTools | Previously completed; selected WPF/RJSF scope remains closed | Documents 201–204, 206–207 |
| Local HTTP diagnostics | Complete: collector, bounded capture, catalog UI and verification. Owner tested without errors. | [205](205-local-http-diagnostics-plan.md) |
| Local blob/document storage | Complete: filesystem API, catalog UI, binary integrity and API-restart checks. Owner tested an upload and confirmed its local location. | [208](208-local-object-storage.md) |
| XML serialization workbench | Complete: serializer/API, catalog editors, backend/browser checks. Owner confirmed PASS. | [209](209-xml-serialization-workbench.md) |
| Selected ZIP/authentication/embedded-content survey | Review checkpoint complete: 42 selected ZIP source files compared; findings/limits recorded. Entire archive is not yet salvaged. | [210](210-remaining-archive-review.md) |
| Local claims/profile/policy runnable demo | Implementation complete: normalization, fixture directory, policy API and catalog UI. Backend/HTTP and production-browser checks passed. Owner visual review pending. | [211](211-local-claims-and-authorization.md) |

Remaining TODOs, in recommended order:

- [ ] Owner: review the claims/policy catalog at `http://localhost:6173/#identity-fixtures` on the running local stack. Compare anonymous/editor/viewer (401/200/403) and profile-error cases; record feedback or PASS.
- [ ] Agent, next preservation slice: make historical cookie/OIDC event techniques and selected custom-policy/PDF material independently useful as fictional references. Review semantics before claiming salvage; avoid copying tenant/secret/business identities. Keep current demo access unchanged.
- [ ] Agent: preserve the authored-content adapter techniques (player-variable initialization, completion versus close, print preparation), with fictional standalone examples. Avoid duplicating the existing DynamicQuestions handshake or copying the training media wholesale.
- [ ] Agent/owner as selected: continue reviewing non-source ZIP assets, PDFs/media, policy details and other unreviewed archive material. The 42-source-file comparison was bounded, not exhaustive.
- [ ] Agent, separate maintenance task: review the existing NuGet cryptography vulnerability warnings recorded by builds. No package upgrades were made during these slices.
- [ ] Owner: salvage the 38 clipboard-link notes, as detailed in section 4. No clipboard application source extraction is planned.

Latest evidence: 153 backend checks including HTTP passed; the final claims/policy catalog build, lint and production Edge scenario/error-recovery/mobile checks passed. Temporary verification API/UI processes were stopped. No pending SQL deployment or EF regeneration. Work is stopping for the day; do not begin another slice until the owner resumes. On resume, read `999-handoff.md`, verify root temp exists, and keep work near ten-minute checkpoints. Preserve generic documentation paths such as `C:\Path\To\Source\...`. Do not modify/delete temp or treat curation as complete.

## 1. Archive families

| Archive area | Observed material | Curation direction |
| --- | --- | --- |
| `temp/testRepo` | Route experiments, reference material, images, and ZIP archives | Review individual assets when a selected example needs them; Selected ZIP source files compared on 2026-10-23; see document 210 for results and remaining asset limits. |
| `temp/testRepo2` | Earlier multi-tier API/UI, CRM/shared layers, and test projects | Compare with later full-system versions before copying techniques; avoid maintaining duplicate systems. |
| `temp/testRepo3` | RJSF foundations, request/response logging, blob abstractions, MVC examples, and clipboard link notes | Foundations, logging and local blob/document boundaries extracted. Clipboard links are an owner salvage task; no clipboard source extraction is planned. |
| `temp/testRepo4` | Focused CRM DynamicQuestions, working variants, CLI notes | Focused form techniques already extracted; retain historical packaging/model-generation references. |
| `temp/testRepo5` | Later full systems, desktop integration tooling, API/EF examples, Node backend, and authentication experiments | Candidate document/service boundaries, serialization, and local integration tools; compare overlapping versions first. |
| `temp/testRepo6` | WPF/CRM workbench, generated models, DynamicQuestions evolution, MVC/API examples, TypeScript and embedded-content experiments | Selected WPF/Dataverse scope extracted and visually verified. Broader CRM modules remain separate historical references. |
| `temp/testRepo7` | Operational notes, query notes, screenshots, and reference documents | Supporting evidence; inspect selectively and avoid copying private operational details into demos. |

## 2. Technique priorities

| Technique | Source evidence | Current state / next action |
| --- | --- | --- |
| Hosted schema-driven forms and wizard | testRepo4 and testRepo6 DynamicQuestions sources | Extracted into DynamicQuestions; see `202-dynamic-questions-comparison.md`. |
| Schema/UI-schema editor and manual validation | testRepo3 `dynamic-form-app/src/SchemaEditor.tsx` and `SingleForm.tsx` | Extracted into the foundations page; see `203-rjsf-foundations.md`. |
| Database-first API/EF layering | testRepo5 API/EF and full-system project families | Curated workflow slice already demonstrates SQL source, DACPAC, generated EF, controllers, and local platform fake. |
| Dataverse queries, metadata, model filters | testRepo6 `WpfSolution/WpfApp/MainWindow.xaml.cs`, `WpfDotnetCore/MainWindow.xaml.cs`, and model-builder settings | Selected queries, choice metadata, retries and typed SDK LINQ filters/join implemented. Model-filter configuration documented in `204`; live generation deferred. |
| Paged record retrieval | testRepo6 CRM-layer `Extentions/OrganizationServiceExtentions.cs` | Extracted automatic retrieve-all loop with local cookies; no Next/Previous UI. |
| Request/response body logging | testRepo3 `LogToAppInsightsSolution/LogToAppInsightsWebAPI/Middlewares/` and testRepo6 `TryoutWebApi_v2/Middlewares/` | Implemented on 2026-10-22: collector/controller/echo, bounded capture and catalog view. Production-browser verification and agent screenshot inspection passed; owner tested it without errors. Archived pairs are byte-identical by SHA256; no duplicate extraction needed. See `205-local-http-diagnostics-plan.md`. |
| Blob/document service boundaries | testRepo3 blob interface/implementation and testRepo6 shared `IDocumentLibrary`, `IDocumentManagement`, `DocumentLibrary` | Reviewed upload/list/get/delete and library add/download/classification boundaries. Implemented on 2026-10-22: filesystem bucket/key store, controller API and catalog UI; production-browser checks verified metadata and byte integrity across API restart. Owner visual review remains available. See `208-local-object-storage.md`. Historical library implementation couples SharePoint and CRM adapters; extract the boundary rather than those dependencies. |
| Serialization and integration tools | testRepo5 `CIX.TestIntegrationTool/SerializeTest.cs` and selected `MainWindow.xaml.cs` handlers | Reviewed XML namespace/order annotations and SOAP typed-message conversion. Implemented (2026-10-23): fictional XML model, serializer/controller API and catalog editors, with backend and production-browser verification. Owner tested and confirmed PASS on 2026-10-23. See `209-xml-serialization-workbench.md`. DB/WCF/email/SignalR dependencies are not ported. |
| Clipboard links | `temp/testRepo3/WPFClipboard` | Contains 38 top-level .txt link-note files and no .cs/.xaml/.csproj/.sln/.zip files found recursively. Owner clarification (2026-10-22): the executable may have generated these links without its source being saved. Only the links need salvage; no further clipboard source search or extraction is planned. |
| Authentication and embedded-content examples | testRepo5/testRepo6 authentication projects and export-readiness experiments | Selected call sites reviewed on 2026-10-23; see `210-remaining-archive-review.md`. Local claims/profile/policy runnable scope implemented and production-browser verified (document 211); owner review remains available. Auth policy/PDF and player/completion/print adapter references remain open. |

## 3. WPFTools completion and next extraction

WPFTools preserves selected Dataverse query construction and result handling with fictional ACME entities, deterministic records and real SDK types. The owner visually verified the query workbench, retry window, typed SDK LINQ filters and organisation join. All 55 headless checks passed at the latest implementation checkpoint.

The local service deliberately supports a limited query subset and throws for unsupported features. This completes the chosen runnable scope, not every archived WPF feature. Custom ordering, nested/outer joins, broad metadata and live generation remain deferred. See `204-wpf-dataverse-query-plan.md` and `WPFTools/README.md`.

HTTP diagnostics, local blob/document storage and the focused XML workbench are implemented. Owner XML review passed. Selected ZIP source and authentication/embedded-content review is recorded in `210-remaining-archive-review.md`; claims/profile/policy runnable scope is implemented and browser-verified (document 211); historical identity/custom-policy and authored-content references remain next after owner review. Non-source ZIP assets, custom policies/PDF and authored-content adapters still need preservation; this inventory does not authorize deleting `temp/`.

## 4. Owner task

- [ ] Owner: explicitly review and salvage the links in the 38 `.txt` files under `temp/testRepo3/WPFClipboard` before deleting the historical archive. Recorded 2026-10-22. The owner will handle this task; no clipboard application source extraction is required.

