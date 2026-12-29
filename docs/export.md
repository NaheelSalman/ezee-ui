# Backend grid exports (.NET 10)

An additive MIT companion for server-backed grid exports. The server writes actual .xlsx or PDF artifacts; the UI polls actual written rows, not a timer-based percentage.

## Integrate

Register one server-owned dataset provider, select an owner key from verified identity and tenant claims, then map endpoints after configuring your application's authentication/authorization.

```csharp
builder.Services.AddEzeeExports<OrderExportProvider>(o =>
{
    o.MaxRows = 25_000;
    o.PdfFontFamily = "Your installed font";
});
// ... host authentication and authorization configuration ...
app.MapEzeeExports(user => ResolveVerifiedTenantAndSubject(user));
```

Implement `IExportProvider.OpenAsync(owner, originalQuery, ct)`. Authorize the owner against the dataset, **validate the query with GridQueryPolicy**, and map only known column names/operator choices to typed database expressions, not interpolated SQL. Use a deterministic sort with a stable unique tie breaker. An `IExportReader` returns a fixed authorized column list and the same filtered rows as the grid via `QueryAsync(query.WithPage(...), ct)`. The service deliberately does not accept client-supplied column definitions or raw SQL. Use a transaction/snapshot or other versioned dataset held by the reader to ensure consistent ordering and rows throughout multi-page reads. Changes in total/count are detected, but equal-count data drift cannot be detected generically. The query is immutable; all matching rows means the authorized filtered dataset, not everything in the database. Configure one endpoint set per dataset (this first version registers one provider per service container).

Provide a PDFsharp-compatible TrueType font resolver before first PDF rendering, using a legally available installed or licensed font and appropriate Unicode glyph coverage. The sample uses a system-installed font and doesn't redistribute it. PDF layout is a simple wrapped row/label list across pages, designed for full values rather than a compact spreadsheet layout. Unsupported glyphs depend on the selected font; complex-script shaping is not guaranteed. XLSX inline-string cells preserve text and never contain formulas, intentionally rejecting values beyond Excel's 32,767-character limit. Numeric/date cells are written as text for this preview; future typed-cell extensions can add explicit server-owned types.

## HTTP contract

```http
POST /api/exports
Content-Type: application/json

{
  "format": "xlsx",
  "scope": "pageRange",
  "fromPage": 2,
  "toPage": 4,
  "query": {
    "pageIndex": 0, "pageSize": 25,
    "sortKey": "amount", "direction": "descending",
    "search": "Customer", "searchFields": ["customer"],
    "filters": [{"columnKey":"amount","kind":"number","operation":"greaterOrEqual","value":"100"}]
  }
}
```

Scope: `current` (zero-based query page index), `allMatching` (ignore page index, walk matching pages), `pageRange` (1-based inclusive fromPage/toPage, only legal with that scope). Formats: `xlsx` or `pdf`. Explicit out-of-range page ranges fail; a current page beyond the end exports an empty document.

POST returns 202 and Location header plus:
```json
{"id":"<guid>","status":"queued","rowsProcessed":0,"totalRows":null,"error":null}
```
Poll GET `/api/exports/{id}`. States are `queued`, `running`, `completed`, `failed`, `cancelled`. `totalRows` remains null until the provider returns the first page. `rowsProcessed` increases after each actual rendered row; if all rows are processed but the file is finalizing, keep showing running until completed. Only completed jobs are downloadable through GET `/api/exports/{id}/download`. DELETE `/api/exports/{id}` requests cancellation. Cross-owner requests return 404; unauthenticated requests are denied. User-visible failures are safe messages; unexpected exceptions are logged on the server.

## Limits and operational details

Default maximum 25,000 rows, 100,000 characters per cell (Excel has its own lower limit), 10,000,000 total text characters, 1,000 pages, 16 retained/active jobs total, three retained/active jobs per owner, one worker, five-minute processing timeout, thirty-minute completed/failed/cancelled retention. Capacity returns 400; adjust limits with care and add normal API rate/body-size limits. Files use a server-owned unique private directory and generated names; successful downloads open read-only handles. Cancellation discards partial files; expiry and graceful shutdown remove temporary outputs. In-memory jobs require same backend instance and are not durable across restart. Production clusters need sticky routing or a persistent queue and protected shared artifact store. Application-owned file retention for abrupt process termination should purge orphaned ezee-export directories at host maintenance. Restrict temp-root ACLs on Windows and ensure enough disk, especially for PDF. Limit size and field lengths at the provider boundary; PDFsharp retains document content in memory while XLSX sheet writing streams.

Use current supported package versions and vulnerability audit in CI before releasing. Open XML SDK 3.3.0 and PDFsharp 6.2.4 use MIT licenses (official NuGet package metadata); newer PDFsharp versions change licensing, so do not blindly upgrade. Security-maintained System.Security.Cryptography.Pkcs is pinned explicitly.

## Real loopback demo/test

```sh
dotnet run --project samples/EzeeUI.Export.Demo
# separate shell: requires Python 3 and pdftotext (poppler-utils), plus a TrueType font.
python3 tests/EzeeUI.Export.Tests/test_http.py
```

The sample binds **loopback only** and uses a deliberately synthetic `X-Demo-Owner` header (demo-alice/demo-bob). Never use this authentication on a deployed app. For production, use your already authenticated claims and tenant scope. The demo's row limit is deliberately eight to exercise cap rejection. Set `EZEE_PDF_FONT` if the default system font path is unavailable.

For the Angular gallery and scope comparison tests, the loopback sample also exposes
`GET /api/export-demo/rows?query=<URL-encoded GridQuery JSON>`. It uses the same authenticated
synthetic owner, provider, typed search/sort/filter validation and pagination as exports, and
returns `{items: [{id, customer, note, amount}], totalCount}`.
Set `EZEE_EXPORT_DEMO_MAX_ROWS=100` before starting the sample to allow the entire nine-row
demonstration dataset to export. This optional cap is bounded from 1 to 100; the default
eight-row cap continues to exercise rejection in the integration suite.
