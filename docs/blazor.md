# Blazor

EzeeUI.Blazor is an original MIT-licensed .NET 10 Razor component library. It works in an interactive Blazor application; no required JavaScript library or external service.

## Run the gallery

```bash
dotnet run --project samples/EzeeUI.Blazor.Demo --urls http://localhost:5182
```

The gallery includes a local grid with 100 synthetic records, an asynchronous in-memory remote-source simulation, native forms, and a real backend export example (see below).

![Live Blazor gallery screenshot](images/ezee-blazor.png)

## Quick setup

Reference `src/EzeeUI.Blazor/EzeeUI.Blazor.csproj` (preview package publishing remains pending), add the namespace in your Razor imports, and link theme tokens in the document head:

```html
<link rel="stylesheet" href="_content/EzeeUI.Blazor/ezee.css" />
```

Also include your application-generated `YourApp.styles.css` for Blazor CSS isolation. Set `data-ezee-theme="dark"` or override CSS variables to change appearance. Use an interactive render mode.

```razor
@using EzeeUI.Blazor

<EzeeDataGrid Items="customers" />
```

Typed public scalar DTO fields infer columns up to 64 with readable headers. Indexers, complex objects, non-public getters, `[Browsable(false)]` and common credential-like names are omitted. **Only supply authorized DTOs: display filtering is not a security boundary.** The one-line local grid sorts the entire provided dataset and searches visible string fields, then slices the current page. It is intended for reasonably bounded in-memory lists, not millions of rows.

## Custom columns

```razor
<EzeeDataGrid Items="customers" Columns="columns" HiddenColumns="@(new[] { "City" })"
              Selectable="true" RowKey="@(c => c.Id.ToString())"
              SelectionChanged="OnSelectionChanged" />
@code {
    private readonly GridColumn<Customer>[] columns =
    [
        new("Id","ID",c => c.Id),
        new("Name","Customer",c => c.Name),
        new("City","Location",c => c.City),
        new("Total","Amount",c => c.Total) { Formatter = v => ((decimal)v!).ToString("C2") },
        new("Active","Status",c => c.Active) { Template = c => @<strong>@(c.Active ? "Active" : "Inactive")</strong> }
    ];
    private void OnSelectionChanged(IReadOnlyList<string> keys) { /* application state */ }
}
```

Optional column order, labels, sortability, formatter or Razor cell template can replace inference entirely. Cell template output uses Razor rather than raw HTML. Hidden column names are case-insensitive. Selection requires globally unique immutable string keys; it persists across local sorting/filtering, paging and replacement of rows with the same keys. Keys for deleted local records are pruned; `SelectionChanged` reports explicit user actions. The provider must maintain global uniqueness for remote records.

## Remote mode

```razor
<EzeeDataGrid TItem="Customer" DataSource="customerSource" GlobalSearchFields="searchFields" />
```

Supply an `EzeeUI.Core.IGridDataSource<Customer>`, not both `Items` and `DataSource`. Implement `QueryAsync(GridQuery query, CancellationToken cancellationToken)`, returning `new GridPage<Customer>(pageItems, totalAfterFiltering, query)`. Use zero-based page indices and 1–250 page size. For local search, `GlobalSearchFields` optionally restricts string fields. For remote search, it must be explicitly provided to enable the search input. The adapter owns a corresponding fixed, authorization-checked, indexed text-field allowlist. The grid sends the normalized configured field keys in `GridQuery.SearchFields`; the backend independently validates every key. Never trust browser-provided field names. Do not implement global database search by scanning every column. Search the allowed text fields and sort **all matching rows in the backend** before taking the page. The result's query must match the input. Allowlist sort keys, enforce permissions and tenant scope, and stop obsolete requests when cancelled. The grid clamps out-of-range pages after data shrinks, cancels superseded requests, ignores stale results, and displays a generic error on failure; no provider exception content is exposed. `RefreshKey` changing reloads the same provider, and a Refresh button is provided.

## Typed column filters
Inferred scalar columns expose independent typed filters; explicit columns use
`FilterKind` and optionally `FilterOperators` to restrict the available operations.
The global input searches configured text fields only; remote mode requires explicit
`GlobalSearchFields`, marked as text in the column schema. Local inferred DTOs default
to the visible text schema (bounded to 16 fields); local explicit custom columns should
set `FilterKind = GridValueKind.Text` to participate in default search. Use
`FilterOperators = []` to disable filters without disabling a configured text search field.

```csharp
new GridColumn<Order>("amount","Amount",o => o.Amount) {
    FilterKind = GridValueKind.Number,
    FilterOperators = [GridFilterOperator.Equals,GridFilterOperator.Between]
}
```
Each condition is ANDed with the other conditions and global text search, before
sorting and pagination. Date filters use local calendar dates (yyyy-MM-dd) and
numbers use invariant decimal syntax. The filter panel resets to page one on apply.
A remote adapter must validate `GridQuery.Filters`, `SearchFields`, and sort keys
with an authoritative server-side `GridQueryPolicy`, then bind authorized database
expressions. Local typing is not a server authorization mechanism.

![Typed filters in Blazor](images/ezee-blazor-typed-filters.png)

## Real backend export (.xlsx / PDF)

Run the existing loopback-only ASP.NET export demo in a separate terminal:

```bash
EZEE_EXPORT_DEMO_MAX_ROWS=100 dotnet run --project samples/EzeeUI.Export.Demo
dotnet run --project samples/EzeeUI.Blazor.Demo --urls http://localhost:5182
```

Open the gallery Backend exports page. In real apps inject an authenticated
`HttpClient`; use an application-specific handler that obtains the authenticated
user/tenant on the trusted server side. Never reuse the synthetic demo header.
Use the same backend provider and field mapping for displayed rows and generated files.

```razor
<EzeeDataGrid TItem="Order" DataSource="source" Columns="columns"
              GlobalSearchFields="searchFields" ExportClient="exporter" />
```
`exporter = new HttpGridExportClient(authenticatedHttpClient, "/api/exports")`.
A custom `IGridExportClient` adapter may be supplied. The panel freezes the
successfully displayed query, then chooses current page, all matching records, or
inclusive one-based page range. Actual queued/running/processed/total/completed
statuses come from the server; unknown total is indeterminate. If polling disconnects, the known job remains active: retry its status or request cancellation instead of submitting a second job. The default polling interval is 350 ms (bounded 120–5000 ms); the synthetic gallery uses 120 ms for its tiny dataset. Cancellation is
an explicit request and polling continues until terminal status. Closing the
panel does not cancel a running job; navigating away stops client polling, not
necessarily generation. The preview download adapter caps files at 64 MiB and
uses a browser Blob; larger production files should use separately authorized
streaming/direct downloads. See [backend export](export.md) for server authorization,
limits, file lifecycle and format restrictions.

![Export options](images/ezee-blazor-export-options.png)
![Actual export progress](images/ezee-blazor-export-progress.png)
![Completed export](images/ezee-blazor-export-completed.png)

## Form controls

```razor
<EzeeButton OnClick="Save">Save</EzeeButton>
<EzeeToggle Label="Enable notifications" @bind-Value="settings.Notifications" />
```

EzeeToggle uses Blazor InputBase; use it in an EditForm, with a bound value expression. The included `ezee-input` CSS theme works with native Blazor InputText, InputSelect and InputNumber and normal validation. Native numeric input is not a custom localized numeric parser.

## Development checks

```bash
dotnet build samples/EzeeUI.Blazor.Demo
dotnet run --project tests/EzeeUI.Blazor.Tests
dotnet pack src/EzeeUI.Blazor -c Release -o artifacts
```

Browser smoke tests use the Playwright script under `tests/EzeeUI.Blazor.Tests/browser`. This pre-release is early development: no virtual scrolling, spreadsheet editing, remote cross-page select-all or official compatibility certification yet. The backend export uses the server's authorized columns and does not automatically export arbitrary custom Razor templates.
