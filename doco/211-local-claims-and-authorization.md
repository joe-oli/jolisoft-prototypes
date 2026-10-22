# Local claims, profiles and authorization

Updated: 2026-10-23. All three runnable slices implemented: profile normalization/resolution, fixture organisation directory, separate ASP.NET fixture-policy API and catalog scenario view with production-browser verification. Owner visual review remains available at `http://localhost:6173/#identity-fixtures`. Keep passes near ten minutes.

## 1. Historical technique and changes

The older full MVC app's token-validation callback read family_name, optional given_name and a nested business-authorisation JSON claim, then looked up/created CRM organisation/contact records and added application claims. It used the first attribute-array element as a person identifier and logged profile data. The later DemoApp contains a related setup helper without reviewed authentication registration; do not treat it as a verified live sign-in implementation.

The curated `Services/ClaimProfiles.cs` preserves claim-to-profile conversion and a service lookup boundary with fictional names/data. It reads a named person_id attribute instead of an array position, rejects ambiguous supported claims/JSON fields, uses typed records and reports stable error codes without echoing submitted values. GivenName is null when absent/blank; DisplayName then uses FamilyName. It neither logs profile values nor creates organisations/contacts.

This normalizer accepts supplied claims. It does not parse JWTs, verify signatures/issuers, authenticate a caller, issue cookies or grant permissions. It creates no authenticated ClaimsIdentity. The runtime's existing workflow, document, XML and diagnostics access is unchanged. The normalizer slice added no controller route; the separate fixture-policy routes are documented in section 4.

## 2. Fictional input contract

Supported claim types are case-sensitive `family_name`, optional `given_name` and `acme_business_authorisations`. The latter is one string containing JSON in this shape:

```json
{
  "subjectId": "ACME-LOCAL-001",
  "email": "riley@example.test",
  "attributes": [
    { "name": "unrelated", "value": "first item" },
    { "name": "person_id", "value": "ACME-PERSON-001" }
  ]
}
```

Reference implementation: `ClaimProfileNormalizer.Normalize(IEnumerable<Claim>)` returns an immutable AcmeProfile containing PersonId, FamilyName, nullable GivenName, Email and OrganisationRegistration. `ClaimProfileResolver.Resolve` calls it and then IOrganisationDirectory, returning a ResolvedAcmeProfile only for a known active organisation.

Rules:

- At most 32 total claims; type/value lengths at most 128/8192 characters, including unrelated claims.
- Supported claims may occur only once. Other claim types are ignored after bounds checks; a role claim does not grant a profile capability.
- FamilyName is required, GivenName optional, maximum 100 characters each. Text is trimmed; control characters are rejected for supplied nonblank values.
- Business JSON must be an object, parse within depth 8, and contain string subjectId/email plus an attributes array with at most 16 entries. Duplicate properties in inspected objects are rejected.
- Registration is at most 64 characters, starts ACME-LOCAL-, and contains only ASCII letters/digits/hyphens. Fixture lookup is exact/case-sensitive.
- Email is at most 254 characters and must parse as a plain email address, without display-name syntax. This is shape checking, not email ownership or deliverability verification.
- Every attribute is an object with name/value strings (maximum 64/128 characters). Exactly one must be named person_id. Attribute order is irrelevant. Extra root properties and well-formed unrelated named attributes do not affect the result.

`FixtureOrganisationDirectory` returns ACME Example Organisation for ACME-LOCAL-001, an inactive fixture for ACME-LOCAL-002, and null for other registrations. It uses no database, network, secret or cloud account. The resolver reports organisation_not_found or organisation_inactive as appropriate; no state is written.

Example outcomes:

| Input variation | Outcome |
| --- | --- |
| Riley / Example, sample business JSON | Riley Example, person ACME-PERSON-001, active ACME organisation |
| given_name absent or blank | GivenName null, display Example |
| person_id moved later in the array | Same person identifier |
| supported claim repeated | duplicate_claim |
| business JSON malformed | invalid_business_json |
| attributes is a string | invalid_attributes |
| no named person_id / more than one | missing_person_id / duplicate_person_id |
| root JSON property repeated | duplicate_json_property |
| ACME-LOCAL-999 | organisation_not_found |
| ACME-LOCAL-002 | organisation_inactive |

Exception messages describe the failure without including supplied name, email, person ID or nested claim contents. Parsing failure is an input-validation result; it is not yet an HTTP 401/403 policy decision.

## 3. Verification and build checkpoint

`Jolisoft.Demo.WebAPI.Checks/ClaimProfileChecks.cs` contains deterministic positive/negative fixtures, including unrelated fields before person_id, missing/blank given name, reversed claim order, malformed/unsupported/duplicate data, limits and inactive/missing organisations.

Normal commands after stopping processes locking the backend output:

```powershell
dotnet build .\Jolisoft.Prototypes.slnx
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll
```

Validation on 2026-10-23: the normal solution build was blocked by an API DLL output lock. No process holding that output was stopped. Built the API/EF/check projects to isolated ignored output instead:

```powershell
dotnet build .\Jolisoft.Demo.WebAPI.Checks\Jolisoft.Demo.WebAPI.Checks.csproj --no-restore --verbosity quiet -p:OutputPath="$PWD/artifacts/verification/claims-build/"
dotnet .\artifacts\verification\claims-build\Jolisoft.Demo.WebAPI.Checks.dll
```

The isolated build passed with zero errors and six existing NuGet cryptography warnings. All 100 local checks passed: previous 72 local diagnostics/storage/XML checks plus 28 new profile checks. Earlier 92-check evidence included HTTP checks; those 20 HTTP checks were not rerun for this pure service slice. At that slice 1 checkpoint, no new HTTP endpoints or browser UI existed. No SQL, EF generated output, frontend or historical archive changes.

Follow-up on 2026-10-23: owner stopped the API. The normal root solution build with --no-restore passed with zero errors and 16 existing dependency warnings, followed by all 100 local checks passing from standard bin output. The previous DLL lock is resolved; isolated output is no longer required for this checkpoint. No servers were started during this follow-up.

## 4. Fixture-policy controller slice

`FixturePolicyDemo` constructs a principal for one evaluation only and passes it with the resolved profile to the real IAuthorizationService. Named policy `AcmeFixtureEdit` requires an authenticated identity, fixed `acme:fixture:permission = edit`, matching person/organisation claims and an active organisation resource. The local identity's authentication type is explicitly ACME-LOCAL-FIXTURE. That designation is a simulation input, not verification of a real user or token.

Application authorization services are registered with this named policy; there is no fallback policy, no Authorize attribute added to existing endpoints, and no authentication scheme registered. Fixture principals are never assigned to HttpContext.User. No cookie, JWT, ticket, profile write or external call is made. Permissions come from a fixed scenario definition; submitted role/permission fields cannot grant access.

Controller routes:

- GET `/api/identity-fixtures`: seven scenario IDs, titles and expected status codes.
- POST `/api/identity-fixtures/evaluate`: JSON `{ "scenario": "editor" }`, returning a structured result with the actual scenario status. Responses are marked no-store.

| Scenario | HTTP status | Meaning |
| --- | ---: | --- |
| anonymous | 401 | Empty fixture identity fails authenticated-user requirement |
| editor | 200 | Resolved active organisation and matching edit permission |
| viewer | 403 | Profile resolves, but edit permission is absent |
| missing-given-name | 200 | Valid editor profile with family-name-only display |
| malformed-business | 400 | Nested business JSON fails parsing before policy evaluation |
| missing-organisation | 400 | Profile resolution cannot find fixture organisation |
| inactive-organisation | 400 | Profile resolution rejects inactive organisation |

Unknown scenario returns 404; missing scenario input returns 400. Parsing/resolution errors set PolicyEvaluated=false and report a stable ErrorCode. A viewer has a resolved Profile and PolicyEvaluated=true, making validation failure distinct from lack of permission.

Result fields include Mode=`Local fixture simulation`, Scenario, StatusCode, Outcome, Stage, PolicyEvaluated, Policy, Profile, Claims (supplied fictional profile claims), PolicyClaims (the actual derived fixed identity claims), ErrorCode and Explanation. Editor and viewer have the same profile input but visibly different derived permission claims. The evaluator returns explicit JSON status results instead of invoking Challenge/Forbid sign-in handlers; its 401/403 responses neither redirect nor authenticate the caller.

Verification on 2026-10-23: normal root solution build passed with zero errors and 16 existing cryptography warnings. All 153 checks including live HTTP passed: 121 local checks plus 32 HTTP checks. The new slice adds 21 local and 12 HTTP checks; the other checks cover existing diagnostics, storage, XML and profile behavior. Covered all seven scenarios, identity/resource matching, anonymous permission rejection, inactive resources, caller identity preservation, no sign-in cookies/redirects, role-field spoof resistance, unknown/missing identifiers and unchanged ordinary access to workflow/document/XML routes. Temporary API used no SQL and an isolated ignored file store, then was stopped. Evidence: ignored artifacts/verification/fixture-policy/checks.log and API logs. No frontend, SQL/EF generated output or temp changes.

## 5. Catalog walkthrough and browser verification

Start the local stack with `.\Start-Local-Stack.ps1` (or `-UseInMemory` for the SQL-free workflow profile). Open `http://localhost:6173/#identity-fixtures`, or follow **Claims & policy** in navigation / **Open claims and policy demo** on the full-system card.

1. Select **Anonymous** and click **Evaluate scenario**. HTTP 401 is the expected demonstration outcome. No profile is supplied; the policy fails its authenticated-user requirement.
2. Select **Active organisation editor** and evaluate. HTTP 200 shows the resolved fictional profile/organisation and an edit claim in **Derived policy claims**.
3. Select **Active organisation viewer** and evaluate. The same profile resolves but edit permission is absent: HTTP 403. Compare the supplied profile claims with the actual derived policy claims.
4. **Editor without a given name** returns 200 using only the family name for display. The malformed/missing/inactive organisation examples return 400 at profile resolution, and authorization shows **Not evaluated**.
5. Changing selection retains the last outcome with a previous-selection label until evaluation. **Reload scenarios** refreshes available fixtures. Unexpected API failures show an alert and retain the previous result; expected 400/401/403 scenario outcomes remain normal result displays.

The local-simulation label stays visible. This page does not log the user in, issue a cookie, accept arbitrary claim/permission input or change other demonstrations' access. Input/output values are fictional fixtures.

After backend/catalog builds and dependency installation in ShowcaseShell and DynamicQuestions, stop any stack on ports 6041/6173 and run:

```powershell
node .\scripts\verify-identity-fixtures.mjs
```

The script uses installed Edge and DynamicQuestions' existing Playwright dependency. It refuses occupied loopback ports, starts hidden production-preview/API processes without SQL and with isolated ignored storage, and stops only its own processes. It evaluates fixtures and reads ordinary workflow access; it uploads/deletes no owner documents. Screenshots and logs are under ignored `artifacts/verification/identity-fixtures/`.

Validation on 2026-10-23: catalog build and lint passed. Production-browser checks passed all seven actual HTTP statuses, expected outcomes without transport-error alerts, resolved-profile versus denied-policy distinction, edit-permission display, missing-name display, skipped policies after bad profile input, previous-selection/result retention, API error/reload recovery, no browser cookies, unchanged workflow access and mobile width. An accessible-label issue found during the first run was fixed by keeping the select's label separate from its option text; the final full run passed. Agent inspected desktop/mobile screenshots: readable with no panel overflow. Temporary API/UI stopped. Backend unchanged in this slice; previous 153 API checks remain backend evidence. Owner visual review pending.

## 6. Remaining curation

Selected runnable claims/profile/policy scope is implemented. After owner review, preserve historical cookie/OIDC event and custom-policy/PDF techniques as standalone references, then the authored-content player/completion/close/print adapter reference identified in document 210. These source areas are not yet independently salvaged in full; temp remains required. Do not expand authentication on existing demos without a specific request.
