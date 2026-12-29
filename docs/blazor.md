# Blazor

EzeeUI.Blazor is an original MIT-licensed .NET 10 Razor component library. It works in an interactive Blazor application; no required JavaScript library or external service.

## Run the gallery

```bash
dotnet run --project samples/EzeeUI.Blazor.Demo --urls http://localhost:5182
```

The gallery includes a local grid with 100 synthetic records, an asynchronous in-memory remote-source simulation, and a small form sample.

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

Supply an `EzeeUI.Core.IGridDataSource<Customer>`, not both `Items` and `DataSource`. Implement `QueryAsync(GridQuery query, CancellationToken cancellationToken)`, returning `new GridPage<Customer>(pageItems, totalAfterFiltering, query)`. Use zero-based page indices and 1–250 page size. For local search, `GlobalSearchFields` optionally restricts string fields. For remote search, it must be explicitly provided to enable the search input. The adapter owns a corresponding fixed, authorization-checked, indexed text-field allowlist; the UI sends only the search term (no arbitrary field list to the backend). Do not implement global database search by scanning every column. Search the allowed text fields and sort **all matching rows in the backend** before taking the page. The result's query must match the input. Allowlist sort keys, enforce permissions and tenant scope, and stop obsolete requests when cancelled. The grid clamps out-of-range pages after data shrinks, cancels superseded requests, ignores stale results, and displays a generic error on failure; no provider exception content is exposed. `RefreshKey` changing reloads the same provider, and a Refresh button is provided.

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

Browser smoke tests use the Playwright script under `tests/EzeeUI.Blazor.Tests/browser`. This pre-release is early development: no virtual scrolling, spreadsheet editing, export, typed column/range filtering, Excel/PDF export scopes or real backend progress reporting, remote cross-page select-all or official compatibility certification yet.
