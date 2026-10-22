# XML serialization workbench

Updated: 2026-10-23. Both slices are implemented: typed model, serializer/controller API, catalog JSON/XML editors and production-browser verification. Owner tested the workbench and confirmed PASS on 2026-10-23. Keep passes near ten minutes.

## 1. Technique and lineage

Reviewed testRepo5's integration-tool SerializeTest.cs and the simpler-object/date-time serialization handlers in MainWindow.xaml.cs. The selected extraction preserves XmlElement Order, qualified versus unqualified elements, XmlType namespaces, explicit XmlSerializerNamespaces and indented output without an XML declaration. It adapts the nullable address experiment to fictional ACME data and adds a nullable decimal amount. The historical date/time formatting experiments remain separate provenance, not implemented features of this slice.

No database, WCF/SOAP connection, email, SignalR or historical business schema is needed. The runtime and the examples below are independent of temp. This is a typed XML example, not a general XML converter or a complete schema validator.

## 2. Contract and expected behavior

`Models/XmlExchange.cs` owns the handwritten XML contract; it is unrelated to generated EF files. `XmlSerializationWorkbench` uses the real .NET XmlSerializer. The root is `{urn:acme:exchange:v1}Exchange`. Children appear in this order:

1. Unqualified Reference (required text, maximum 100 characters).
2. Unqualified Customer (required text, maximum 200 characters).
3. Address in `urn:acme:address:v1`, containing unqualified Street and City (maximum 200/100 characters), or xsi:nil when null.
4. Unqualified Amount, a nullable decimal; null emits xsi:nil, zero remains numeric zero.
5. Unqualified Note, maximum 2,000 characters; null omits the element, while an empty string emits an empty element.

Prefix spelling is presentation; namespace URIs determine identity. A null address differs from an address with empty Street/City. Decimal lexical output is culture-independent. Text containing XML metacharacters is escaped; text illegal in XML is rejected. Round trips preserve supported values, not input formatting, namespace-prefix spelling, comments or decimal presentation as a user-entered string.

Example JSON request:

```json
{
  "reference": "ACME-LOCAL-001",
  "customer": "ACME Example Customer",
  "address": null,
  "amount": null,
  "note": null
}
```

Corresponding XML structure (namespace declaration order can vary):

```xml
<acme:Exchange xmlns:acme="urn:acme:exchange:v1"
               xmlns:addr="urn:acme:address:v1"
               xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <Reference>ACME-LOCAL-001</Reference>
  <Customer>ACME Example Customer</Customer>
  <addr:Address xsi:nil="true" />
  <Amount xsi:nil="true" />
</acme:Exchange>
```

There is no XML encoding declaration because these endpoints exchange XML as a JSON string, not as an encoded XML file.

## 3. Controller API and checks

- GET `/api/serialization/xml/sample`: fictional populated JSON payload.
- POST `/api/serialization/xml/roundtrip`: JSON payload -> XML -> restored typed payload. Returns `{ xml, payload }` as JSON.
- POST `/api/serialization/xml/deserialize`: JSON wrapper `{ "xml": "..." }` -> typed payload -> normalized XML. Returns the same result shape.

Invalid input returns 400 with an error. Input XML is bounded to 65,536 .NET string characters, parsed with DTDs prohibited and no external resolver. A bounded XDocument checks attributes before deserialization because XmlSerializer can silently ignore attributes on scalar elements. Unknown/reordered elements and unknown attributes are rejected; namespace declarations and xsi:nil on the nullable Address/Amount elements are allowed. Required Reference/Customer values are checked after materialization. This is deliberately narrower than arbitrary XML and does not perform XSD validation.

POST request-size limits bound the JSON transport too. There are no external service calls or persisted payloads. Existing diagnostics record metadata with body omission for these routes; only the diagnostics echo endpoint captures bodies.

Build and run checks from the repository root:

```powershell
dotnet build .\Jolisoft.Prototypes.slnx
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll
```

With the local API running on port 6041, add HTTP checks:

```powershell
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll --http http://127.0.0.1:6041/
```

The combined suite includes existing diagnostics/storage checks and their documented telemetry clearing/test file operations. XML checks themselves are stateless and use fictional data.

Validation on 2026-10-23: solution build passed with zero errors and 16 existing cryptography dependency warnings; subsequent API/check builds passed after verification fixes. All 92 checks including live HTTP passed: prior 66 plus 26 XML checks. Covered order, namespace identity and alternate prefixes, qualified/unqualified fields, escaping/Unicode, culture-independent decimals, null/empty semantics, malformed/unknown/reordered/wrong-namespace input, invalid decimal, DTD rejection, second root, character limits, illegal text, controller errors and real HTTP round trips. Temporary verification API stopped; isolated storage and logs are under ignored artifacts/verification/xml-serialization. No SQL, EF, frontend or historical source changes in this slice.

## 4. Catalog walkthrough

Start the normal local stack with `.\Start-Local-Stack.ps1` (or `-UseInMemory` for a SQL-free workflow profile). Open `http://localhost:6173/#xml-workbench`, or follow **XML** in the catalog navigation / **Open XML workbench** on the full-system card.

1. Click **Load populated sample**, then **JSON to XML to JSON**. Inspect the generated XML and **Last successful restored JSON**. JSON property order does not set XML order; the model annotations do.
2. Edit Customer to include `&` or `<example>` and run again. XML escapes the text; restored JSON retains it.
3. Click **Load null-value sample** and run the round trip. Address and Amount emit `xsi:nil="true"`; Note is absent. Set Note to `""` and Amount to `0` in JSON and repeat: Note becomes an empty element, while Amount remains zero.
4. Edit XML and click **Deserialize XML**. This updates the XML editor to normalized XML and shows restored JSON; it leaves the JSON input editor available for comparison. Changing namespace prefixes while preserving their URI definitions is accepted. Changing the root namespace URI, element order, unknown elements or DTDs is rejected.
5. Invalid JSON/XML or API failures display errors, retaining the editors and last successful result. Editing an input marks that result as belonging to a prior run. Loading either sample explicitly resets both editors and clears the result. No payloads are persisted.

The browser uses native JSON parsing/numbers, so this small numeric example does not demonstrate arbitrary-precision decimal editing. The .NET serializer itself uses decimal. XML formatting and prefixes can normalize; the demonstration preserves the selected typed values.

## 5. Browser verification and completion

After building the API/catalog and installing dependencies in ShowcaseShell and DynamicQuestions, stop existing servers on 6041/6173 and run:

```powershell
node .\scripts\verify-xml-workbench.mjs
```

The script uses installed Edge and DynamicQuestions' existing Playwright dependency. It refuses occupied IPv4/IPv6 loopback ports, starts hidden API and production-preview processes, disables SQL and sets an isolated storage root. Its XML examples are fictional; it performs no document uploads or external service calls. It stops its own servers and writes screenshots/logs to ignored `artifacts/verification/xml-workbench/`.

Validation on 2026-10-23: catalog production build and lint passed. Production-browser checks passed populated/null samples, Unicode/metacharacter round trip, alternate prefixes, null/empty/zero values, malformed XML/JSON, wrong namespaces, DTD/unknown-element rejection, retained editors/results, API-error recovery and mobile-width checks. Agent inspected desktop/mobile screenshots: readable with no panel overflow. Temporary API/UI stopped. No backend changes in this slice; prior 92 API checks remain backend evidence. Owner visual review is pending.

Selected XML extraction is implemented. After owner review, return to selective archive inventory (ZIP contents and authentication/embedded-content experiments), rather than expanding this workbench without a specific technique to preserve.
