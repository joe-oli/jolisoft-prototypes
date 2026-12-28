# Selective archive review: identity and online training

Reviewed: 2026-10-23, after owner XML workbench PASS. This is a bounded source review, not a declaration that the archive is fully salvaged. Nothing under temp was modified, extracted to disk, executed or deleted. No historical authentication/cloud service was contacted.

## 1. Authentication evidence: names versus implementation

`TryoutMvcWithLoginSolution` is an MVC template with cookie-consent policy and startup logging. Its reviewed Startup/HomeController do not register authentication or implement login. A project name containing Login is not proof of a working login flow.

An earlier review, made while the source files were available, examined notes and five custom-policy XML definitions. The owner has since removed their folder. The findings below record that earlier inspection; the source files are not assumed to be present or needed to read the curated reference.

| Policy-file role | TechnicalProfile nodes | UserJourney nodes | ClaimsTransformation nodes |
| --- | ---: | ---: | ---: |
| Signing-key variant | 7 | 0 | 0 |
| Extension | 25 | 0 | 0 |
| Base variant 3 | 0 | 23 | 0 |
| Base variant 2 | 199 | 0 | 0 |
| Base variant 1 | 2 | 0 | 92 |

These counts established the structure of the reviewed material, not successful deployment, complete inheritance, working sign-in or modern platform compatibility. Tenant identities, keys, endpoint values and policy contents were not copied into curated examples. The original files are no longer available for further review; the standalone summary is in document 212.

The older full MVC application's Startup **does** contain cookie/OIDC registration and UseAuthentication, with Authorize attributes on API controllers. It configures cookie lifetime/sliding expiration, translates API login redirects into 401 responses, and maps token claims into an application profile. The token handler includes an optional given-name fallback and nested JSON business-authorisation parsing before a CRM/service lookup. These are concrete source call sites, not a verified live sign-in.

The later `DemoApp/Jolisoft.DemoApp.WebUI/Startup.cs` retains a SetupOpenIdConnectOptions method and UseAuthentication, but its reviewed ConfigureServices does not call AddAuthentication/AddOpenIdConnect or that setup helper. Do not present that later helper as a verified active login path merely because its method body exists.

Useful extraction boundaries:

- Convert already supplied fictional claims into a typed local profile; test missing optional names, missing required identifiers, malformed nested JSON and unsupported shapes.
- Keep external organisation lookup behind a local fixture service.
- Demonstrate application policy decisions and 401 versus 403 separately from claim parsing. A decoded JWT payload alone is not proof of authentication.
- Preserve historical cookie/OIDC event concepts as reference; do not copy historical token parsing, personal-data logging or claim-array assumptions unchanged.

This review did not preserve replacement code or every policy definition. No further policy review is currently planned; the preserved summary is in document 212.

## 2. Embedded-content evidence

Two historical online-course examples use a small Express web server. One reads URL values to display a greeting, opens a final page, reports completion, and sends a separate close message when Done is clicked. The other fills in course display values, sets a date, prepares the print layout, and reports completion or close. Its separate final page reports completion only when Finalize is clicked. These are different ways the course can report progress; none proves that the CRM saved a completion record.

The historical callbacks post JSON strings with wildcard target origins. A future adapted reference must use explicit origins and check the sending window/message shape. DynamicQuestions already preserves a stronger host handshake, source/origin checks and host-owned state. Another generic iframe handshake app would largely duplicate that work.

The distinct material worth preserving is the online training course flow: pass display information to the course, report completion separately from closing it, and allow certificate printing. These ideas are summarized in document 213 without copying course media or player software. A previously reviewed `public/hostPage.html` opened a remote course and only logged or displayed incoming messages; it did not check who sent them or save completion. Do not infer a working CRM update from those messages.

Every generated trigger and vendor/runtime file was not exhaustively reviewed. This pass does not classify their contents as salvaged or grant permission to delete them.

## 3. Preservation status and optional follow-up

The local claims/profile/policy demonstration is implemented and owner-reviewed PASS (document 211). Selected cookie/OIDC and custom-policy concepts are preserved as fictional references (document 212), and the online training course flow is documented in document 213.

The preserved summary is sufficient for the selected showcase. No further policy review or source files are required.

The review was intentionally selective. Unused historical material is outside the completed showcase scope, not a pending task.

No runtime changes were made in this review; builds/browser checks were not rerun because only inventory/handoff documentation changed. Validation consisted of source comparisons, XML parsing/counts, targeted call-site inspection and Markdown whitespace checking.

## 5. Follow-up: identity reference preservation (2026-12-28)

The owner visually reviewed the claims/policy catalog and reported PASS. The next selected preservation slice semantically reviewed the historical cookie/OIDC event flow and custom-policy layer structure. Fictional summaries, safe boundaries, and explicit non-deployment caveats are now in [212-cookie-oidc-and-custom-policy-reference.md](./212-cookie-oidc-and-custom-policy-reference.md). No historical code, XML, tenant identifiers, endpoint values, keys, credentials, or business claim values were copied. Nothing under `temp/` was modified.

The online training course flow was subsequently summarized in document 213. The wider archive is still not fully reviewed or salvaged.

## 6. Follow-up: online training course reference (2026-12-28)

The selected online course flow is summarized in [213-online-training-course-integration.md](./213-online-training-course-integration.md). It describes passing display information to the course, separately reporting completion and closing the course, printing a certificate, and checking course messages before the app acts on them.

The wider archive review found an app-side completion prototype in `testRepo/AJAX-Temp-Testing#2.txt`: it accounts for repeated completion messages, checks for an existing record, and proposes a POST to `api/Account/SetExportReadinessInternalTraining`. `testRepo5` contains an EF `ExportReadiness` data model, and `testRepo6` contains a Dataverse training-completion record and query example. No completed implementation of the proposed API route or end-to-end course-to-app-to-CRM flow was found. The app may have sent the CRM update as soon as the course reported completion or after the user closed the course; the historical material does not establish which.

No runtime was started and no archive file was modified. Remaining policy details are outside this preservation slice.
