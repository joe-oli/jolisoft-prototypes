# Selective archive review: ZIPs, identity and embedded content

Reviewed: 2026-10-23, after owner XML workbench PASS. This is a bounded source review, not a declaration that the archive is fully salvaged. Nothing under temp was modified, extracted to disk, executed or deleted. No historical authentication/cloud service was contacted.

## 1. ZIP source comparison

The four located ZIPs under `temp/testRepo/zip` were opened read-only using .NET ZipArchive. Entries were listed, then selected source bytes were hashed and compared with unpacked copies elsewhere in temp. A targeted search ignoring ignore-files found the same four ZIPs, excluding dependency/build/Git directories.

| Archive | Total entries | C#/Razor/project files compared | Byte-identical unpacked counterpart | Whitespace-only difference | Other difference |
| --- | ---: | ---: | ---: | ---: | ---: |
| DotnetMVCAppSolution.zip | 148 | 12 | 11 | 0 | 1 |
| LogToAppInsightsSolution.zip | 365 | 7 | 3 | 4 | 0 |
| TryoutMvcWithLoginSolution.zip | 471 | 15 | 15 | 0 | 0 |
| TryoutWebApi_v2.zip | 143 | 8 | 1 | 4 | 3 |
| Total | 1127 | 42 | 30 | 8 | 4 |

Compared extensions were .cs, .cshtml and .csproj, excluding dependency/build folders. All 42 have a corresponding unpacked source path. Byte differences were followed up with whitespace-normalized comparisons and selected changed-line inspection:

- MVC Program: configuration-builder/startup logging variations, including optional reloadable appsettings.
- API controller: later unpacked copy adds logging and deliberately failing request examples.
- API Startup: telemetry registration and developer/exception-handler variations.
- API project: later unpacked copy adds a Newtonsoft.Json package reference.

Request/response logging code differs only in whitespace between these ZIP entries and unpacked copies; the technique has already been extracted into bounded diagnostics. No distinct new runnable system was identified in this selected ZIP source set. That finding does not cover every ZIP asset, configuration/reference file, vendor script, binary or metadata entry. Do not label these entire ZIPs fully salvaged on this evidence alone.

Machine-readable per-entry SHA256 comparison results are under ignored `artifacts/verification/archive-review/zip-source-comparison.json`. The table and explanations above preserve the useful conclusions without requiring that temporary artifact or the ZIPs.

## 2. Authentication evidence: names versus implementation

`TryoutMvcWithLoginSolution` is an MVC template with cookie-consent policy and startup logging. Its reviewed Startup/HomeController do not register authentication or implement login; all 15 selected ZIP source files are byte-identical to unpacked copies. A project name containing Login is not proof of a working login flow.

`temp/testRepo5/OpenIdConnect-Example` contains a PDF reference, not a located source project. Its PDF was not read in this pass.

`temp/testRepo5/ADB2C` contains notes and five custom-policy XML files. They are not merely a runnable C# app. Structural XML inspection found:

| Policy-file role | TechnicalProfile nodes | UserJourney nodes | ClaimsTransformation nodes |
| --- | ---: | ---: | ---: |
| Signing-key variant | 7 | 0 | 0 |
| Extension | 25 | 0 | 0 |
| Base variant 3 | 0 | 23 | 0 |
| Base variant 2 | 199 | 0 | 0 |
| Base variant 1 | 2 | 0 | 92 |

These counts establish the presence of policy definitions, not successful deployment, completeness of inheritance, working sign-in or modern platform compatibility. Tenant identities, keys, endpoint values and policy contents were not copied into curated examples. The policies and PDF still need selective semantic review before their techniques can be called independently preserved.

The older full MVC application's Startup **does** contain cookie/OIDC registration and UseAuthentication, with Authorize attributes on API controllers. It configures cookie lifetime/sliding expiration, translates API login redirects into 401 responses, and maps token claims into an application profile. The token handler includes an optional given-name fallback and nested JSON business-authorisation parsing before a CRM/service lookup. These are concrete source call sites, not a verified live sign-in.

The later `DemoApp/Jolisoft.DemoApp.WebUI/Startup.cs` retains a SetupOpenIdConnectOptions method and UseAuthentication, but its reviewed ConfigureServices does not call AddAuthentication/AddOpenIdConnect or that setup helper. Do not present that later helper as a verified active login path merely because its method body exists.

Useful extraction boundaries:

- Convert already supplied fictional claims into a typed local profile; test missing optional names, missing required identifiers, malformed nested JSON and unsupported shapes.
- Keep external organisation lookup behind a local fixture service.
- Demonstrate application policy decisions and 401 versus 403 separately from claim parsing. A decoded JWT payload alone is not proof of authentication.
- Preserve historical cookie/OIDC event concepts as reference; do not copy historical token parsing, personal-data logging or claim-array assumptions unchanged.

This review identifies the techniques but does not yet preserve complete replacement code or every policy definition. Authentication remains an open curation item.

## 3. Embedded-content evidence

The two `POCExportReadyness` families serve static exported content with a small Express server. The simplified variant reads URL parameters to display a greeting, navigates to a final page, sends CompletedAt to the parent on final-page load, and sends Close when Done is clicked. The fuller export has authored hooks that transfer query data into player variables, set a display date, inject print CSS and send separate completion/close messages. Its standalone finalPage.html sends completion only on a Finalize click; these are distinct triggers, not evidence of server-confirmed course completion.

The historical callbacks post JSON strings with wildcard target origins. A future adapted reference must use explicit origins and check the sending window/message shape. DynamicQuestions already preserves a stronger host handshake, source/origin checks and host-owned state. Another generic iframe handshake app would largely duplicate that work.

The distinct material worth preserving is the authored-content adapter: initialise player variables, report completion separately from requesting close, and prepare a print view. That can initially be a self-contained fictional reference rather than copying the exported training media or vendor runtime. Follow-up filename search located `public/hostPage.html` (capital P). It embeds a remotely hosted story URL with query parameters and logs/alerts incoming message data. It does not check origin/source or persist completion. Do not infer working host persistence from the messages or alert display.

Media, PDFs, every generated trigger, and vendor/runtime files were not exhaustively reviewed. This pass does not classify their contents as salvaged or grant permission to delete them.

## 4. Recommended next work

Next recommended extraction: a small **local claims/profile and authorization demonstration**, starting with pure parsing and fixture checks. Use a separate fictional demonstration boundary; do not retrofit authentication onto the current workflow, document or diagnostics endpoints as an incidental change.

1. Preserve a typed ACME profile normalizer and fake organisation lookup with positive/negative fixtures. Document the historical source behavior and intentional changes. No live provider, tenant or token is required.
2. Add an explicitly labelled local fixture identity/policy demonstration showing anonymous, allowed and forbidden outcomes, with controller checks and a small catalog view if the technique warrants it. Fixture selection must not be described as real authentication or JWT signature validation.
3. Preserve cookie/OIDC event and custom-policy techniques as standalone references after targeted review. Keep real provider setup optional and outside the default demonstration.

Follow with the authored-content completion/close/player/print adapter reference and selected policy/PDF review. Owner clipboard-link salvage remains the owner's task. All archive families retain unreviewed material; temp stays required and untouched.

No runtime changes were made in this review; builds/browser checks were not rerun because only inventory/handoff documentation changed. Validation consisted of read-only ZIP enumeration/hashing, source comparisons, XML parsing/counts, targeted call-site inspection and Markdown whitespace checking.

## 5. Follow-up: identity reference preservation (2026-12-28)

The owner visually reviewed the claims/policy catalog and reported PASS. The next selected preservation slice semantically reviewed the historical cookie/OIDC event flow, custom-policy layer structure, and the one-page OIDC PDF. Fictional summaries, safe boundaries, and explicit non-deployment caveats are now in [212-cookie-oidc-and-custom-policy-reference.md](./212-cookie-oidc-and-custom-policy-reference.md). No historical code, XML, tenant identifiers, endpoint values, keys, credentials, or business claim values were copied. Nothing under `temp/` was modified.

The standalone authored-content adapter reference remains the next recommended archive-preservation slice. The wider archive is still not fully reviewed or salvaged.

## 6. Follow-up: authored-content reference preservation (2026-12-28)

The selected authored-content hooks are now summarized in [213-authored-content-adapter-reference.md](./213-authored-content-adapter-reference.md). The reference documents player-variable initialization, separate completion/close actions, print preparation, and explicit source/origin/payload validation using fictional ACME examples. It does not copy the exported training media or vendor runtime.

The wider archive review found a host-side completion prototype in `testRepo/AJAX-Temp-Testing#2.txt`: duplicate `CompletedAt` handling, lookup-before-insert behavior, and a proposed POST to `api/Account/SetExportReadinessInternalTraining`. `testRepo5` contains an EF `ExportReadiness` model/table mapping, and `testRepo6` contains a generated Dataverse `aus_exportreadiness` entity and active/expiry/organisation query prototype. No completed implementation of the proposed API route or end-to-end iframe-host/API wiring was located. The completion API call may occur immediately from the host or later when the iframe closes and the host resumes; the archive does not establish a definitive timing.

No runtime was started and no archive file was modified. Remaining non-source assets, PDFs/media, other ZIP entries, policy details, and the owner's clipboard-link notes remain outside this preservation slice.
