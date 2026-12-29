# Native WPF typed filters and real backend exports

The local one-line grid remains unchanged:

```xml
<ezee:EzeePagedDataGrid ItemsSource="{Binding Orders}" />
```

Click **Filters** to select a displayed field and a permitted operator. Text values use a text editor, numbers use an invariant decimal filter, date/range values use native DatePicker controls, and booleans use a true/false dropdown. One filter per column, up to 32 filters, combined with AND before global text search, sorting and paging. Null filters apply only where the field type supports null; null values do not match comparison operators. Dates compare date portions (DateTimeOffset uses its stored date). Non-finite/out-of-range numeric values do not match decimal filters. The immutable `QuerySnapshot` is the successful page's shared Core GridQuery, including actual search fields, typed filters, sorting and page. It is cleared during loading and on error; `Filters` is bindable or use `ApplyFilters()`.

Local global search uses at most 16 displayed string properties, narrowed using `SearchFields`. For **remote** mode, each globally searchable string field must be explicitly enabled in host metadata, and the application's server must validate the field against its indexed/search policy; the WPF library does not create database indexes or translate arbitrary fields into SQL.

## Attach a remote dataset and its matching export transport

The host implements Core `IGridDataSource<T>` with authorized, bounded server paging. Adapt the typed DTO properties to explicit server keys and allowed operations:

```csharp
RemoteOrders = new WpfGridSource<OrderDto>(ordersDataSource, new[]
{
    new WpfGridField(nameof(OrderDto.Customer), "customer", "Customer", GridValueKind.Text,
        sortable: true, globalSearchable: true,
        permittedOperators: new[] { GridFilterOperator.Contains, GridFilterOperator.Equals }),
    new WpfGridField(nameof(OrderDto.Amount), "amount", "Amount", GridValueKind.Number,
        permittedOperators: new[] { GridFilterOperator.Between, GridFilterOperator.GreaterOrEqual })
});
Exports = new WpfHttpExportClient(authenticatedHttpClient,
    new Uri("https://your-api.example/api/exports"));
```

```xml
<ezee:EzeePagedDataGrid RemoteSource="{Binding RemoteOrders}"
    ExportClient="{Binding Exports}" PageSize="25"/>
```

The remote source owns the dataset; only selected, scalar DTO properties in the metadata appear. Native DataGrid still virtualizes rows; the client requests only a page and cancels superseded calls. A stale provider response cannot overwrite a newer query. The backend must enforce row authorization, tenant boundaries, indexed text search fields, allowed operators and stable sorting independently of the client metadata. No arbitrary remote database fetch or automatic query translation is provided. `WpfHttpExportClient.SerializeQuery()` creates the documented shared HTTP query representation for host read adapters.

The optional export button appears only with a remote provider and its explicitly supplied export client. Local-only data cannot be advertised as server-backed output. Use the same authorized dataset, server query semantics and authenticated subject for grid reads and exports. The client accepts HTTPS endpoints (HTTP only on loopback), does not follow untrusted job Location values, uses generated GUIDs, and limits status/download bytes. The caller owns the HttpClient and must configure authentication and disable inappropriate cross-origin redirects. The HTTP adapter pins System.Text.Json 10.0.16, the patched December 2026 servicing version; host applications must keep their .NET runtime and all packages patched independently.

## Real backend job UX

Choose Excel (.xlsx) or PDF, current page, all matching authorized rows, or inclusive 1-based page range. The dialog snapshots the last successful query: changing another grid cannot change that job. It calls the real [backend export contract](export.md), polls actual rows written by the service, shows unknown totals as indeterminate, and keeps finalizing distinct from completion. Cancel issues DELETE and displays the returned/next backend state; it does not stop the local polling timer and pretend cancellation succeeded. Transport failure preserves the server job ID for explicit status retry or cancellation. Download is enabled only for completed jobs and writes through a temporary sibling file to the user-selected path; no partial artifact is retained.

## Windows gallery and test

Terminal 1, real synthetic demo backend (loopback only):

```powershell
$env:EZEE_EXPORT_DEMO_MAX_ROWS = "100"
dotnet run --project samples/EzeeUI.Export.Demo
```

Terminal 2, native gallery:

```powershell
dotnet run --project samples/EzeeUI.Wpf.Gallery
```

Open **Filters & export demo**. The local tab exposes text, number, date and boolean filters; the remote tab calls the existing ASP.NET sample using a synthetic loopback identity. Do not deploy the demo identity scheme. To run the genuine Windows visual + HTTP smoke:

```powershell
dotnet run --project samples/EzeeUI.Wpf.Gallery -c Release -- --capture-parity artifacts/wpf-parity
```

For a platform-neutral test of the exact linked HTTP transport source against the same running loopback backend, run `dotnet run --project tests/EzeeUI.Wpf.Http.Tests -c Release`.

The smoke exercises the native date-range modal, local filters, actual server query with explicit customer search allowlist, filtered amount sort, XLSX current and page-range rows, real all-matching PDF, backend cancellation and cross-owner job denial. PNG captures are rendered by the actual WPF visual tree. The GitHub Windows job starts only the synthetic loopback backend and terminates that test process afterward; generated artifacts remain synthetic.
