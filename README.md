# Ezee UI

**Developer-friendly UI components. Free, open source, MIT-licensed.**

Ezee UI aims to give solo developers, freelancers and small teams a practical library of high-quality controls for .NET desktop, Angular and Blazor. Inspired by the developer experience of Telerik, Syncfusion, PrimeNG and shadcn, Ezee is an independent project with original code and its own design system.

> 🚧 **Early development:** no NuGet or npm releases yet. The public APIs may change. This repository is the initial foundation, not a production-ready component suite.

![Actual Ezee UI Angular demo with automatically generated customer grid](docs/images/ezee-grid.png)

## Current foundation

| Package (planned registry identity) | Current source |
|---|---|
| `EzeeUI.Core` | Bounded page and sort/search query contracts, data provider interface; compiles for net45, net48 and net10.0. |
| `EzeeUI.Wpf` | Native WPF EzeeDataGrid and EzeePagedDataGrid, local and remote paging, typed filters, backend export and virtualized DataGrid styles for light/dark themes; compiles for net48 and net10.0-windows. |
| `ezee-ui-angular` | Standalone auto-column DataGrid, local, controlled remote or managed provider paging, selection, sortable columns and filtering; Angular 21 package build, typed filters, backend Excel/PDF export dialog and real Chromium smoke tests. |
| `EzeeUI.Blazor` | .NET 10 Razor components, local/remote grid, typed filters, backend exports and form gallery. |
| `EzeeUI.Export` | Bounded ASP.NET backend export jobs, actual XLSX/PDF generation with progress, ownership and cancellation. |

**Compilation is not runtime certification.** The current Angular 21 built package has passed a real Chromium consumer demo smoke test. Native WPF gallery smoke and capture passed on a Windows runner; Angular 22.3.4 consumer smoke tests also pass with the built Angular 21 package. .NET Framework 4.5 is an unsupported Microsoft runtime; this repository only demonstrates that the current Core contract compiles for it. Full UI compatibility is not promised.

## Try the source

Prerequisites: .NET 10 SDK, Windows for running WPF, Node.js 24 and npm.

```bash
dotnet build src/EzeeUI.Core
dotnet build src/EzeeUI.Wpf
dotnet run --project tests/EzeeUI.Core.Tests
cd web
npm ci
npm test
npm run build
# Real Chromium smoke tests of the built Angular package
npx playwright install chromium
npm run test:browser
```

Local package generation (not published):

```bash
dotnet pack src/EzeeUI.Core -c Release -o artifacts
dotnet pack src/EzeeUI.Wpf -c Release -o artifacts
cd web
npm run build
npm pack ./dist --dry-run
```

### WPF

Merge either resource dictionary into `Application.Resources`, then bind an EzeeDataGrid to your authorized dataset. Native sorting, automatic scalar columns and read-only virtualization are enabled. Use EzeePagedDataGrid for integrated local paging and allowlisted text search, or PageBar with a provider for manual remote paging. Bind `PageBar.PageIndex`, `PageSize`, `TotalCount` and `Busy`; handle `PageRequested` in your data provider.

```xml
<ResourceDictionary Source="pack://application:,,,/EzeeUI.Wpf;component/Themes/Light.xaml" />
```

```xml
<ezee:EzeeDataGrid ItemsSource="{Binding Customers}" />
```

### Angular

Import `EzeeDataGrid` from the built library. For complete local datasets, the only required input is `data`:

```html
<ezee-data-grid [data]="customers"></ezee-data-grid>
```

Automatic columns infer scalar fields from at most 250 rows and 32 keys, with readable headers; display-ineligible complex values and common secret-like keys are omitted. This is not access protection: provide only an authorized DTO. Optional schema and hidden columns let you override defaults. Local search and sort operate on the entire dataset before slicing a page. For controlled remote pages, supply rows, columns (recommended for a stable schema), a unique row key if selecting, total count, current query and loading state; handle `queryChange` to load that page from the application's API. Keep tenant scope, sort allowlists, limits and parameterized search on the server. Alternatively give Ezee an asynchronous source callback. Ezee owns the requests, normalizes and coalesces duplicate queries, debounces search, aborts superseded requests, ignores stale responses and presents loading/error/retry states:

```html
<ezee-data-grid [source]="loadCustomers" [globalSearchFields]="['customerName','city']"></ezee-data-grid>
```

```ts
loadCustomers = async (query, signal) => {
  const params = new URLSearchParams({
    pageIndex: String(query.pageIndex), pageSize: String(query.pageSize),
    sortKey: query.sortKey ?? '', direction: query.direction, search: query.search,
    searchFields: JSON.stringify(query.searchFields), filters: JSON.stringify(query.filters)
  });
  const response = await fetch('/api/customers?' + params, { signal });
  if (!response.ok) throw new Error('Request failed');
  return response.json(); // { items, totalCount } for the full filtered result
};
```

The demo includes a synthetic HTTP server and exercises the actual managed source with cancellation and retry, approved text-field search and typed per-column filters. [Read the query policy](docs/QUERY_POLICY.md) for the database index and authorization boundaries. Your production API must enforce authorization independently.

## Native desktop and Blazor galleries

![Actual native WPF gallery on Windows](docs/images/wpf-gallery-light.png)

![Actual Blazor gallery](docs/images/ezee-blazor.png)

## Backend Excel and PDF export

The Angular, Blazor and WPF paged grids support pluggable export clients with current-page, all-matching, or inclusive page-range scope and actual backend progress. See [Angular export](docs/angular-export.md), [Blazor](docs/blazor.md), [WPF](docs/wpf-query-export.md) and [backend API](docs/export.md).

![Actual backend export progress](docs/images/ezee-export-progress.png)

## Roadmap

1. Original, accessible forms, buttons, input, toggles, dropdowns, numeric controls and dialogs.
2. Extend the tested managed backend paging and selection with viewport virtualization, richer column options and keyboard support.
3. Component gallery, docs, CI and tested preview packages.
4. WinForms adapter and tested legacy Framework compatibility where feasible.

See [developer experience research](docs/DEVELOPER_EXPERIENCE_RESEARCH.md) for the evidence behind component defaults. Every release must have tests, versioned source, clear compatibility and release notes. No paywall for components and no claims of support until verified.

## Preview packages

The first candidate is `0.1.0-preview.1`. [Candidate package build and verification](docs/release-preview.md) creates actual local NuGet and npm archives with checksums and consumer tests; registry publishing is not configured yet.

## License

[MIT](LICENSE). Contributions are welcome; please open an issue for ideas, bugs or accessibility problems.
