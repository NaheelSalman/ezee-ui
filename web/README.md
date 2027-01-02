# Ezee UI Angular

Early-development, MIT-licensed Angular paged DataGrid component. It is not yet published or production-ready.

Import `EzeeDataGrid` from the locally built Angular library. The local one-line API is `<ezee-data-grid [data]="customers"></ezee-data-grid>`. Columns, paging, sorting and filtering are automatic. For managed remote paging use `<ezee-data-grid [source]="loadCustomers"></ezee-data-grid>` where `loadCustomers(query, signal)` returns a Promise of `{items,totalCount}`. Ezee debounces search, coalesces duplicate queries, cancels stale requests and handles retry. Remote global search requires explicit approved text fields via `globalSearchFields`; columns can declare `filterKind` and `filterOperators`. Local mode searches inferred text fields and supports typed filters. Null-only columns are unfiltered until their operator is explicitly selected; choose No filter to clear an individual condition without removing other filters. For controlled remote paging, supply a column schema (recommended), current rows, a unique row-key function for selectable rows, current query and total count. Handle `queryChange` to request pages from your server; cancel outdated requests. Sort/filter keys must be allowlisted server-side. Selection is controlled through `selection` and `selectionChange`.

The table scroll region has a visible keyboard focus indicator and an accessible name. Tab from the grid toolbar to the records region and use arrow keys to scroll a wide table; Tab again to reach the sortable column headers.

See [the project roadmap](https://github.com/NaheelSalman/ezee-ui) for build and compatibility details.

For backend XLSX/PDF export, provide `[exportClient]="exporter"` where `exporter = createHttpGridExporter('/api/exports')`. The grid passes a snapshot of its query with current, all matching, or page-range scope; the server enforces authorization and reports actual row progress. See [the export guide](https://github.com/NaheelSalman/ezee-ui/blob/main/docs/angular-export.md).

The built Angular 21 package is also tested in a clean Angular 22.3.4 consumer with the same Chromium smoke suite. Build first, install the Chromium browser, then run `bash demo/angular22-consumer.sh`. The integrated export CI runs this against the ASP.NET demo backend.
