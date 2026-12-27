# Authored-content adapter reference

Reviewed: 2026-12-28. This is a fictional design reference based on selected archived authored-content exports. It does not include the exported training media, Storyline runtime, or vendor assets. The archive remains read-only.

## The training scenario

The remembered scenario aligns broadly with the selected archive:

1. A host page provides a link or action that opens an iframe containing an authored player.
2. The host supplies bounded context in the URL or through a message; the iframe maps known values into named player variables for display in the course.
3. The user reaches the final page. The player can display a completion/congratulations state and offer a print action.
4. Completion is reported separately back to the host through a browser message.
5. The host receives that report and owns the next step. The implementation may call the protected completion API immediately, or wait until the user closes the iframe and then persist/refresh completion on return to the host. The archive evidence does not establish which timing was used.
6. A separate close action dismisses or returns from the player. Close itself does not prove completion.

This adds context to the originally abstract three-part adapter. The player is the authored presentation/runtime; the host is the application boundary; the API is the authoritative persistence boundary.

These are different possible persistence triggers:

- **Immediate host persistence:** the host validates a completion message and calls the API while the iframe remains open.
- **Close/return persistence:** the host stores the validated completion state locally, closes or removes the iframe, then calls or retries the API as part of the return flow.
- **Deferred reconciliation:** the host refreshes the known completion status from the API after close, without trusting the browser timestamp as authoritative.

The close/return variant can be useful when navigation, print confirmation, or another user action should finish the flow. It should still retain a completion report and an idempotency key if the host closes before persistence succeeds. Closing alone must not create server-side completion unless the host has already received and accepted a valid completion event.

The archive confirms the iframe/host and separate completion/close concepts, plus named player variables and print CSS/`window.print()`. It contains only a prototype/direct-fetch **proposal** for calling the completion API, not a located completed and deployed route. It does **not** contain a confirmed certificate template or a completed host implementation wired end to end. A print action may prepare a printable completion/certificate view, but that was not independently established in this archive. Likewise, the historical player sent a browser `postMessage` containing a timestamp; it did not itself call the application's completion API. A future host should receive and validate the report before making an authenticated server-side completion call.

## Wider archive evidence for backend persistence

The first statement in the earlier version was incomplete: other numbered test repositories do contain surrounding completion and persistence code, but not a fully connected implementation.

`testRepo/AJAX-Temp-Testing#2.txt` contains a host-side TypeScript prototype that:

- describes handling repeated `CompletedAt` messages in a button handler;
- checks whether an export-readiness record already exists before inserting;
- calls `getExportReadinessAsync(personId, abn)` before logging completion;
- calls `addOrUpdateExportReadinessAsync(...)` when no record exists;
- includes a direct `fetch('api/Account/SetExportReadinessInternalTraining', ...)` POST prototype.

The proposed POST payload records:

- `PersonId`
- `Abn`
- `CompletedAt`
- `ApiResult`
- `ApiError`
- `BusinessName`
- `Firstname`
- `Lastname`
- `Email`

This is the strongest evidence in the archive that the browser host was meant to turn the completion message into an application API call. It also explicitly documents that the external player's `CompletedAt` message can fire multiple times, so duplicate handling belongs in the host and/or persistence layer.

`testRepo5/MyDemoSolution/Austrade.EMDG.EFLayer/Models/ExportReadiness.cs` defines an EF model for the `ExportReadiness` table. The model stores a person and ABN composite key plus business name, first/last name, email, completion timestamp, API result, API error, and an older person-ID field. The EF DbContext maps it to `dbo.ExportReadiness`. This confirms persistent completion-related fields existed in at least one database-first model, although the archive does not show a completed controller or service implementing the proposed POST route.

`testRepo6/WpfSolution/.../aus_ExportReadiness.cs` confirms a Dataverse-style `aus_exportreadiness` entity in generated SDK models. It includes:

- `aus_CompletedBy`
- `aus_DateCompleted`
- `aus_DateUploaded`
- `aus_ExpiryDate`
- `aus_Organisation`
- `aus_Source`
- Active/inactive state and status

The WPF query prototype joins export-readiness records to organisations and checks active state, organisation ABN, and expiry. That is evidence of a backend/data-domain representation and of export-readiness checks after completion, not evidence that the iframe player writes Dataverse directly.

No completed implementation of `SetExportReadinessInternalTraining` was located in the reviewed source folders. The reviewed MVC `AccountController` has no matching method, and the matching generated EF/Dataverse models alone do not prove a deployed route or write flow. The POC host page only logs and alerts received messages; it has no source/origin validation and makes no completion API call.

## Three separate concerns

The archived exports demonstrate three concerns that should not be collapsed into one state:

1. **Player variables:** initialize the authored player from bounded host-provided context.
2. **Completion:** report that the user reached or confirmed a completion boundary.
3. **Close:** ask the host to close or return from the authored content.
4. **Print preparation:** add print-only layout rules and call the browser print command.

Completion does not imply that the close dialog should open, and a close action does not prove server-side completion. The host owns persisted state and decides whether an embedded completion report is accepted.

## Fictional host-to-player contract

The host may initialize an authored player with a bounded, validated payload:

```json
{
  "type": "authored-context",
  "requestId": "fixture-request-001",
  "payload": {
    "displayName": "Riley Example",
    "organisationName": "ACME Example Organisation",
    "reference": "ACME-LOCAL-001",
    "currentDate": "2026-12-28"
  }
}
```

Do not send cookies, tokens, secrets, arbitrary HTML, or unbounded objects through `postMessage`. Map only known fields to named player variables. Validate field presence, type, length, and allowed characters before assigning them. Prefer a fixed allowlist of variable names instead of accepting a caller-defined variable name.

The following is a fictional adapter shape, not a vendor-specific player API:

```ts
type AuthoredContext = {
  displayName: string
  organisationName: string
  reference: string
  currentDate: string
}

type PlayerAdapter = {
  setVariables(values: AuthoredContext): void
  preparePrint(): void
  print(): void
}

function initializePlayer(player: PlayerAdapter, context: AuthoredContext) {
  player.setVariables({
    displayName: context.displayName,
    organisationName: context.organisationName,
    reference: context.reference,
    currentDate: context.currentDate,
  })
}
```

The concrete player may expose `SetVar`, `GetVar`, a custom LMS API, or an authored-runtime callback. Wrap that vendor detail behind a small adapter and keep the host free of vendor-specific variable access.

## Fictional completion and close messages

Use typed, versioned, request-specific messages rather than separate property-shaped JSON strings:

```ts
type AuthoredMessage =
  | { type: 'authored-completed'; payload: { completedAt: string } }
  | { type: 'authored-close-request'; payload: {} }
  | { type: 'authored-print-request'; payload: {} }
```

From the embedded content:

```ts
declare const parent: Window

const hostOrigin = 'https://host.example.invalid'
const messageTarget = parent

function send(message: AuthoredMessage) {
  messageTarget.postMessage(message, hostOrigin)
}

send({
  type: 'authored-completed',
  payload: { completedAt: new Date().toISOString() },
})

// Later, from the explicit Done/Close action:
send({ type: 'authored-close-request', payload: {} })
```

Completion is a report, not an instruction to close. In the simplified archive variant, completion was posted automatically and close happened only after a separate action. Keep that distinction visible and make completion idempotent.

In the host:

```ts
window.addEventListener('message', (event) => {
  if (event.source !== authoredFrame.contentWindow) return
  if (event.origin !== 'https://content.example.invalid') return
  if (!isAuthoredMessage(event.data)) return

  switch (event.data.type) {
    case 'authored-completed':
      recordValidatedCompletion(event.data.payload.completedAt)
      // Persist now, or retain this validated event for the close/return
      // flow. In either case, call a protected endpoint with idempotency.
      break
    case 'authored-close-request':
      closeAuthoredContent()
      break
    case 'authored-print-request':
      window.print()
      break
  }
})
```

The example `isAuthoredMessage` guard must validate an object shape, exact type names, payload types, string lengths, and unexpected fields before dispatch. Do not rely on JSON parsing or a property name alone. Check `event.source === iframe.contentWindow` and an exact allowlisted `event.origin` before processing. Never use `'*'` for a cross-origin target in a host/content integration.

## Print preparation

Historical print preparation added print CSS and then called `window.print()`. A fictional adapter should keep CSS preparation separate from opening the print dialog:

```ts
const printStyles = `
@media print {
  body, * { visibility: hidden; }
  #authored-print-region,
  #authored-print-region * { visibility: visible; }
  #authored-print-region {
    position: static;
    width: 100%;
  }
  @page { size: A4 landscape; margin: 10mm; }
}`

function preparePrint(): () => void {
  const style = document.createElement('style')
  style.dataset.authoredPrint = 'true'
  style.textContent = printStyles
  document.head.append(style)
  return () => style.remove()
}

function printAuthoredContent() {
  const cleanup = preparePrint()
  window.print()
  cleanup()
}
```

`preparePrint()` should apply only a print-specific region and should restore any injected style after printing. The host should have an intentional print policy rather than relying on vendor-generated slide CSS. Print output is presentation behavior, not persisted completion.

## Safety boundaries

The historical callbacks use wildcard target origins and an unvalidated host listener. The fictional adapter avoids those patterns. It should also avoid:

- treating a displayed completion timestamp as server-verified completion;
- treating close as completion;
- assuming the API call must occur inside the iframe;
- delaying persistence on close without retaining or reconciling the completion report;
- accepting player variable names or values from arbitrary messages;
- merging completion and close handlers;
- invoking print because of a completion event;
- copying training media, generated runtime files, or personal information;
- storing completion in browser storage without an explicit host/tenant/state boundary.

The host may accept a completion report only if the record is known, the source window is the active iframe, the origin matches, the message shape is valid, and the application state permits the transition. Completion acknowledgement should be explicit and idempotent.

## Relationship to DynamicQuestions

The existing [DynamicQuestions iframe adapter](../DynamicQuestions/src/adapters/iframeAssessmentAdapter.ts) is already a stronger, generic host handshake with source/origin checks, request IDs, acknowledgement, and timeout handling. This reference preserves older authored-content lessons without introducing another generic wizard or duplicating that implementation. A future adapter should reuse the existing handshake concepts where applicable.

This is a standalone reference, not a runnable new authored-content demo. No controller, route, catalog panel, media export, vendor runtime, or package was changed.
