# Source inventory and curated scope

Surveyed: 2026-10-03; selected reviews and current checklist updated through 2026-12-28. This records historical project lineage and the techniques retained in the runnable showcase; it is not an exhaustive archive audit or a list of required follow-up work. The selected showcase scope is complete. Root `temp/` remains read-only.

## 0. Current status — 28 December 2026

The selected implementation, verification, and documentation work is complete. The table records delivered scope; no further archive review or feature work is planned.

| Item | Current state | Reference |
| --- | --- | --- |
| SQL-backed workflow, hosted DynamicQuestions, RJSF foundations and selected WPFTools | Previously completed; selected WPF/RJSF scope remains closed | Documents 201–204, 206–207 |
| Local HTTP diagnostics | Complete: collector, bounded capture, catalog UI and verification. Owner tested without errors. | [205](205-local-http-diagnostics-plan.md) |
| Local blob/document storage | Complete: filesystem API, catalog UI, binary integrity and API-restart checks. Owner tested an upload and confirmed its local location. | [208](208-local-object-storage.md) |
| XML serialization workbench | Complete: serializer/API, catalog editors, backend/browser checks. Owner confirmed PASS. | [209](209-xml-serialization-workbench.md) |
| Authentication and online training course review | Selected examples reviewed and their limits recorded; unselected archive material is outside the curated scope. | [210](210-remaining-archive-review.md) |
| Local claims/profile/policy runnable demo | Implementation and backend/browser verification complete; owner visual review PASS. | [211](211-local-claims-and-authorization.md) |
| Historical cookie/OIDC and custom-policy references | Selected concepts preserved as fictional, non-deployable guidance; no tenant or secret details copied. | [212](212-cookie-oidc-and-custom-policy-reference.md) |
| Online training course integration | The app launches the course; the course reports completion; the app records it in the CRM and supports certificate printing. | [213](213-online-training-course-integration.md) |

Latest evidence: 153 backend checks including HTTP passed; claims/policy catalog build, lint, production Edge scenarios, error recovery and mobile layout passed; owner visual review PASS. NuGet cryptography advisories were remediated on 2026-12-28 by upgrading EF and cryptography packages within the 10.0 servicing line; the solution audit is clean, the build has zero warnings/errors, and 121 API plus 55 WPF console checks pass. Selected identity and online training course references are recorded in [212](212-cookie-oidc-and-custom-policy-reference.md) and [213](213-online-training-course-integration.md). No pending SQL deployment or EF regeneration. No further work is currently planned; revisit only for a concrete maintenance need.

## 1. Archive families

| Archive area | Observed material | Curated status |
| --- | --- | --- |
| `temp/testRepo` | Route experiments and reference material | Selected historical call sites are recorded in document 210; no further review is planned. |
| `temp/testRepo2` | Earlier multi-tier API/UI, CRM/shared layers, and test projects | Historical source only; overlapping systems were not duplicated in the curated examples. |
| `temp/testRepo3` | RJSF foundations, request/response logging, blob abstractions and MVC examples | Selected form, logging, and local blob/document techniques are represented in the showcase. |
| `temp/testRepo4` | Focused CRM DynamicQuestions, working variants, CLI notes | Selected form techniques are represented; remaining material is historical reference only. |
| `temp/testRepo5` | Later full systems, desktop integration tooling, API/EF examples, Node backend, and authentication experiments | Selected database, serialization, and identity techniques are represented; remaining material is outside scope. |
| `temp/testRepo6` | WPF/CRM workbench, generated models, DynamicQuestions evolution, MVC/API examples, TypeScript and embedded-content experiments | Selected WPF/Dataverse and online training course concepts are represented; remaining material is historical reference only. |

## 2. Technique priorities

| Technique | Source evidence | Current status |
| --- | --- | --- |
| Hosted schema-driven forms and wizard | testRepo4 and testRepo6 DynamicQuestions sources | Extracted into DynamicQuestions; see `202-dynamic-questions-comparison.md`. |
| Schema/UI-schema editor and manual validation | testRepo3 `dynamic-form-app/src/SchemaEditor.tsx` and `SingleForm.tsx` | Extracted into the foundations page; see `203-rjsf-foundations.md`. |
| Database-first API/EF layering | testRepo5 API/EF and full-system project families | Curated workflow slice already demonstrates SQL source, DACPAC, generated EF, controllers, and local platform fake. |
| Dataverse queries, metadata, model filters | testRepo6 `WpfSolution/WpfApp/MainWindow.xaml.cs`, `WpfDotnetCore/MainWindow.xaml.cs`, and model-builder settings | Selected queries, choice metadata, retries and typed SDK LINQ filters/join implemented. Model-filter configuration is documented in `204`; live generation is outside the offline showcase scope. |
| Paged record retrieval | testRepo6 CRM-layer `Extentions/OrganizationServiceExtentions.cs` | Extracted automatic retrieve-all loop with local cookies; no Next/Previous UI. |
| Request/response body logging | testRepo3 `LogToAppInsightsSolution/LogToAppInsightsWebAPI/Middlewares/` and testRepo6 `TryoutWebApi_v2/Middlewares/` | Implemented on 2026-10-22: collector/controller/echo, bounded capture and catalog view. Production-browser verification and agent screenshot inspection passed; owner tested it without errors. Archived pairs are byte-identical by SHA256; no duplicate extraction needed. See `205-local-http-diagnostics-plan.md`. |
| Blob/document service boundaries | testRepo3 blob interface/implementation and testRepo6 shared `IDocumentLibrary`, `IDocumentManagement`, `DocumentLibrary` | Reviewed upload/list/get/delete and library add/download/classification boundaries. Implemented on 2026-10-22: filesystem bucket/key store, controller API and catalog UI; production-browser checks verified metadata and byte integrity across API restart. The owner confirmed the upload location. See `208-local-object-storage.md`. Historical library implementation couples SharePoint and CRM adapters; the local example preserves the boundary without those dependencies. |
| Serialization and integration tools | testRepo5 `CIX.TestIntegrationTool/SerializeTest.cs` and selected `MainWindow.xaml.cs` handlers | Reviewed XML namespace/order annotations and SOAP typed-message conversion. Implemented (2026-10-23): fictional XML model, serializer/controller API and catalog editors, with backend and production-browser verification. Owner tested and confirmed PASS on 2026-10-23. See `209-xml-serialization-workbench.md`. DB/WCF/email/SignalR dependencies are not ported. |
| Authentication and online training course examples | Selected historical sign-in and training-completion examples | Local claims/profile/policy demo is implemented and browser-verified (document 211); selected authentication concepts and the online course-to-CRM flow are summarized in documents 212 and 213. |

## 3. WPFTools completion and scope

WPFTools preserves selected Dataverse query construction and result handling with fictional ACME entities, deterministic records and real SDK types. The owner visually verified the query workbench, retry window, typed SDK LINQ filters and organisation join. All 55 headless checks passed at the latest implementation checkpoint.

The local service deliberately supports a limited query subset and throws for unsupported features. This completes the chosen runnable scope. Additional query shapes and live generation are intentionally out of scope: the showcase uses local fixtures and does not require a real Dataverse server or cloud environment. See `204-wpf-dataverse-query-plan.md` and `WPFTools/README.md`.

HTTP diagnostics, local blob/document storage and the focused XML workbench are implemented. Owner XML review passed. Authentication and online-course review is recorded in `210-remaining-archive-review.md`; claims/profile/policy runnable scope is implemented and browser-verified with owner PASS (document 211); selected identity concepts are summarized in document 212.

