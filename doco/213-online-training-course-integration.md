# Online training course: app and CRM flow

Reviewed: 2026-12-28. This plain-English reference describes the remembered online training flow and what the historical examples do and do not establish. The app launched a course where users watched a video, answered questions, printed a certificate, and had their completion recorded in the CRM. The course files and player software are not included or needed to read this document.

## The remembered training flow

The app and course player had separate responsibilities:

1. The app opens the online course in an embedded player.
2. The app passes a small amount of information, such as the user's name or organisation, for the course to display.
3. The user watches the video, answers knowledge-check questions, and reaches the end of the course.
4. The course reports completion to the app. The user can also print a certificate.
5. The app records the completion in the CRM. The historical examples do not establish whether the app did this immediately or after the user closed the course.
6. Closing the course returns to the app; closing alone does not mean the user completed the training.

The course displays the training; the app launches it and handles the result; the CRM is where the completion record belongs.

## When the app might save completion

- **Before the course closes:** the app receives and checks the completion report, then sends it to the CRM.
- **After the course closes:** the app keeps the checked completion report and sends it to the CRM when the user returns.
- **Check with the CRM after closing:** the app asks the CRM for the saved completion status.

The historical material does not show which timing was used. If a save can be retried, the app should use a unique request identifier so the CRM does not create duplicate completion records.

The historical examples show the embedded course sending a completion message, a separate close action, player values supplied by the app, and print styling. They include a proposal for sending completion to an API, but not a completed app-to-CRM flow. The owner recalls that users printed a certificate; the reviewed examples do not establish the certificate's exact design. The course's browser message included a timestamp, but the course did not itself save a record to the CRM.

## Wider archive evidence for backend persistence

The first statement in the earlier version was incomplete: other numbered test repositories do contain surrounding completion and persistence code, but not a fully connected implementation.

`testRepo/AJAX-Temp-Testing#2.txt` contains an app-side TypeScript example that:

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

This is the strongest evidence found that the app was meant to turn the course's completion message into an API call. It also notes that the course can send `CompletedAt` more than once, so the app or CRM must avoid creating duplicate records.

`testRepo5/MyDemoSolution/Austrade.EMDG.EFLayer/Models/ExportReadiness.cs` defines an EF model for the `ExportReadiness` table. The model stores a person and ABN composite key plus business name, first/last name, email, completion timestamp, API result, API error, and an older person-ID field. The EF DbContext maps it to `dbo.ExportReadiness`. This confirms persistent completion-related fields existed in at least one database-first model, although the archive does not show a completed controller or service implementing the proposed POST route.

`testRepo6/WpfSolution/.../aus_ExportReadiness.cs` confirms a Dataverse-style `aus_exportreadiness` entity in generated SDK models. It includes:

- `aus_CompletedBy`
- `aus_DateCompleted`
- `aus_DateUploaded`
- `aus_ExpiryDate`
- `aus_Organisation`
- `aus_Source`
- Active/inactive state and status

The WPF query example joins training-completion records to organisations and checks whether each record is active and unexpired. This shows how the CRM data was queried; it does not show that the course player writes directly to the CRM.

No completed implementation of `SetExportReadinessInternalTraining` was found in the reviewed source. The MVC `AccountController` has no matching method, and the database models alone do not prove that an API route or CRM write was deployed. The old demo page only logs and displays received messages; it does not check who sent them or save course completion.

## Keep completion, closing, and printing separate

The archived exports demonstrate three concerns that should not be collapsed into one state:

1. **Course display values:** provide approved app information for the course to display.
2. **Completion:** report that the user reached or confirmed a completion boundary.
3. **Close:** return from the course to the app.
4. **Print preparation:** add print-only layout rules and call the browser print command.

Completion, closing, and printing are separate actions. Closing does not prove completion, and printing a certificate should not itself mark training complete. The app checks the completion report and handles saving it.

## Example: information the app passes to the course

The app should pass only the fields the course needs, after checking their types and lengths:

```json
{
  "type": "course-context",
  "requestId": "fixture-request-001",
  "payload": {
    "displayName": "Riley Example",
    "organisationName": "ACME Example Organisation",
    "reference": "ACME-LOCAL-001",
    "currentDate": "2026-12-28"
  }
}
```

Send only the information the course needs; never send passwords, login tokens, secrets, or page markup. Check each value before displaying it, and use only predefined course fields rather than accepting arbitrary field names.

This example shows the shape of the information, not a specific course-player API:

```ts
type CourseContext = {
  displayName: string
  organisationName: string
  reference: string
  currentDate: string
}

type CoursePlayer = {
  setVariables(values: CourseContext): void
  preparePrint(): void
  print(): void
}

function initializeCoursePlayer(player: CoursePlayer, context: CourseContext) {
  player.setVariables({
    displayName: context.displayName,
    organisationName: context.organisationName,
    reference: context.reference,
    currentDate: context.currentDate,
  })
}
```

Different course players use different methods to set display values. Keep those player-specific details separate from the rest of the app.

## Example: course completion and close messages

Give each message a clear type so the app can distinguish completion from a request to close or print:

```ts
type CourseMessage =
  | { type: 'course-completed'; payload: { completedAt: string } }
  | { type: 'course-close-request'; payload: {} }
  | { type: 'course-print-request'; payload: {} }
```

From the embedded content:

```ts
declare const parent: Window

const appOrigin = 'https://app.example.invalid'
const messageTarget = parent

function send(message: CourseMessage) {
  messageTarget.postMessage(message, appOrigin)
}

send({
  type: 'course-completed',
  payload: { completedAt: new Date().toISOString() },
})

// Later, from the explicit Done/Close action:
send({ type: 'course-close-request', payload: {} })
```

Completion is a report, not an instruction to close. In one historical example, completion was reported automatically and closing required a separate user action. The app should handle duplicate reports without creating duplicate CRM records.

In the app:

```ts
window.addEventListener('message', (event) => {
  if (event.source !== courseFrame.contentWindow) return
  if (event.origin !== 'https://content.example.invalid') return
  if (!isCourseMessage(event.data)) return

  switch (event.data.type) {
    case 'course-completed':
      recordCheckedCompletion(event.data.payload.completedAt)
      // Save now, or keep this checked report and save it when the
      // user returns to the app. Prevent duplicate CRM records.
      break
    case 'course-close-request':
      closeCourse()
      break
    case 'course-print-request':
      printCertificate()
      break
  }
})
```

Before acting on a message, the app should check that it came from the active course window, came from the expected web address, and contains the expected fields and values. Do not trust a message just because it is valid JSON. When sending a message to another website, name the exact destination rather than using `'*'`.

## Print preparation

The historical examples added print-only styling before opening the browser's print dialog. Keep certificate layout preparation separate from opening that dialog:

```ts
const printStyles = `
@media print {
  body, * { visibility: hidden; }
  #course-print-region,
  #course-print-region * { visibility: visible; }
  #course-print-region {
    position: static;
    width: 100%;
  }
  @page { size: A4 landscape; margin: 10mm; }
}`

function prepareCertificatePrint(): () => void {
  const style = document.createElement('style')
  style.dataset.coursePrint = 'true'
  style.textContent = printStyles
  document.head.append(style)
  return () => style.remove()
}

function printCertificate() {
  const cleanup = prepareCertificatePrint()
  window.print()
  cleanup()
}
```

The print styling should affect only the certificate area and be removed after printing. Printing is separate from saving course completion.

## Safety boundaries

The historical examples did not check which website sent a message. The app should check the sender and message before acting. It should also avoid:

- treating a displayed completion timestamp as server-verified completion;
- treating close as completion;
- assuming the API call must occur inside the iframe;
- delaying persistence on close without retaining or reconciling the completion report;
- accepting course variable names or values from arbitrary messages;
- merging completion and close handlers;
- invoking print because of a completion event;
- copying training media, generated runtime files, or personal information;
- storing completion in the browser without clearly defining which app, user, and course it belongs to.

The app should accept a completion report only when it came from the active course window, came from the expected website, has the expected format, and matches an active course record. Acknowledging the same completion more than once should not create multiple CRM records.

## Relationship to DynamicQuestions

The existing [DynamicQuestions iframe integration](../DynamicQuestions/src/adapters/iframeAssessmentAdapter.ts) already provides secure message checks, request IDs, acknowledgements, and timeouts. This course reference describes a separate training flow and does not add another general-purpose iframe system.

This is a standalone guide, not a new runnable course demo. No controller, route, catalog panel, course media, player software, or package was added.
