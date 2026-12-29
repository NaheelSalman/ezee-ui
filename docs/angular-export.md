# Angular grid export

Import `createHttpGridExporter` from the Angular package:

```ts
exporter = createHttpGridExporter('/api/exports');
```

```html
<ezee-data-grid [source]="loadCustomers"
  [globalSearchFields]="['customer','note']"
  [exportClient]="exporter"></ezee-data-grid>
```

The export dialog freezes the grid's normalized query. The user can choose Excel (.xlsx)
or PDF, current page, all matching records, or an inclusive one-based page range.
The server independently applies authorization, query policy, filtering and sorting;
it generates the file and reports rows processed/total rows. Unknown totals display
indeterminate progress; completed files can be downloaded. Cancellation and failures
have explicit states. Closing an active dialog keeps the job visible on reopening;
destroying the UI stops its requests, not necessarily its server job.

The demo uses a single synthetic ASP.NET provider for both displayed rows and exports.
Its demo owner header is only for local testing, never production authentication.
See [backend export](export.md) for the API contract and limits. Keep authenticated
identity, tenant predicates and job ownership in your production API. A custom
`GridExportClient` adapter may connect your existing API. Large production files
should be downloaded through streaming/authorized direct delivery rather than kept
in browser memory; the provided Blob adapter is intended for bounded exports.

![Format and range choices](images/ezee-export-options.png)
![Actual backend job progress](images/ezee-export-progress.png)
![Completed export](images/ezee-export-completed.png)
