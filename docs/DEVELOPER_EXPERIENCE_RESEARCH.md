# Developer pain points → Ezee UI design

A qualitative review of long-running Stack Overflow questions, including threads from 2010–2025, supplemented by official library documentation. These are recurring examples, not a statistically ranked survey of all developers. The implementation is original; no answer code is copied.

## P0: reduce grid boilerplate

| Evidence / developer friction | Senior workaround | Ezee behavior and acceptance |
| --- | --- | --- |
| [Generic Angular Material table sorting (2018)](https://stackoverflow.com/questions/52017270/angular-material-table-generic-table-sorting), [dynamic columns without a known model (2018)](https://stackoverflow.com/questions/49868019/angular-material-table-dynamic-columns-without-model/63582168) | Generate definitions from object keys and maintain a separate displayed-column list; wrap table, sort and paginator. | Bind a dataset directly. Infer bounded scalar columns and readable headings in stable order. No caller-written `th`, `tr`, column templates or paginator. Optional schema, hidden columns, typed render functions. Empty, sparse and heterogeneous rows; unknown/complex fields safe by default. |
| [WPF auto-generation exclusions (2010)](https://stackoverflow.com/questions/4000132/is-there-a-way-to-hide-a-specific-column-in-a-datagrid-when-autogeneratecolumns), [nested objects (2020)](https://stackoverflow.com/questions/63594949/how-to-add-nested-objects-to-datagrid-c-sharp-wpf) | Cancel the native AutoGeneratingColumn event or manually define each binding. | Opt-out hidden fields, type-aware auto columns, read-only by default. Explicit definitions for nested data and custom templates. Display options never replace server authorization; map authorized DTOs only. |
| [Per-page rather than global sort/filter (2025)](https://stackoverflow.com/questions/79380690/how-do-i-properly-set-up-sorting-and-filtering-using-angular-material), [server filtering (2021)](https://stackoverflow.com/questions/67255121/angular-material-table-server-side-filtering) | Provide a server-aware data source; send one complete query and receive matching total rows. | Distinct local dataset versus remote-page modes. Local filters/sorts entire dataset before slicing. Remote sends query + count; never sort only a single remote page and imply global sorting. |
| [PrimeNG repeated lazy requests (2021)](https://stackoverflow.com/questions/67597803/primeng-lazy-load-triggering-multiple-times-while-update-the-sortfield-and-sorto), [lazy load firing repeatedly (2023)](https://stackoverflow.com/questions/77394993/pime-ng-p-table-onlazy-load-works-randomly) | Check previous query, avoid separate sort/filter updates. | Managed provider adapter uses normalized query fingerprint, deduped requests, debounced filter, cancellation and latest-request-wins, deliberately distinguish refresh from duplicate. Test out-of-order results. |
| [Current-page selection (2018)](https://stackoverflow.com/questions/52861003/mat-table-selection-only-on-current-pagesize), [cross-page selection (2019)](https://stackoverflow.com/questions/57439421/select-all-of-current-page-per-page-for-angular-material-table), [WPF selection lost on refresh (2010)](https://stackoverflow.com/questions/3628751/how-to-prevent-wpf-datagrid-from-de-selecting-selecteditem-when-items-updated) | Select stable records rather than indices; distinguish current page from all matching rows. | Controlled selection by unique key. Current-page select-all versus explicit all-matching selection; off-screen selections retained independently of visual rows. Never silently apply a bulk operation to all records. |
| [WPF slow rendering (2011)](https://stackoverflow.com/questions/6680879/wpf-datagrid-is-very-slow-to-render), [scrolling disables virtualization (2010)](https://stackoverflow.com/questions/2303120/smooth-scrolling-for-wpf-datagrid/3322668), [wrapped ScrollViewer (2020)](https://stackoverflow.com/questions/60168552/scrollviewer-is-disabling-virtualization-thus-causing-slow-performance-in-wpf) | Bound the viewport, keep native virtualizing/recycling enabled, avoid unnecessary layouts. | Native virtualization defaults and clear layout guidance. Remote page bounds; separate true viewport virtualization. Benchmark 10k/100k synthetic rows, memory, time to usable first page and scroll responsiveness; no unsupported performance claims. |
| [Async refresh rows not appearing (2022)](https://stackoverflow.com/questions/71758166/angular-material-table-shows-no-rows-until-i-click-to-sort-or-use-pagination), [WPF single-cell update (2012)](https://stackoverflow.com/questions/10487690/update-single-row-in-a-wpf-datagrid/10492039) | Immutable updated references, property change notifications, correct lifecycle. | Async input changes recompute after first render and after refresh; stable identity + error/loading/empty states. Test array replacement, rapid sort/search and refresh while selected. |

## P1: forms and overlays

- [WPF decimal typing (2013)](https://stackoverflow.com/questions/16914224/wpf-textbox-to-enter-decimal-values), [numeric text/paste (2009)](https://stackoverflow.com/questions/1268552/how-do-i-get-a-textbox-to-only-accept-numeric-input-in-wpf): a typed numeric control with locale-aware parsing, step/min/max, nullable state, intermediate typing, paste and commit validation, including keyboard and accessibility. Don't require application developers to write regex per field.
- [Searchable WPF ComboBox loses selection text (2017)](https://stackoverflow.com/questions/47812405/wpf-combobox-loses-text-after-selection): separate key, selected object, display label and search query. Preserve selection across remote filtering, loading and refresh; prevent arbitrary value changes on typing.
- [Angular custom form validation (2022)](https://stackoverflow.com/questions/72549813/angular-custom-form-control), [validation not updating (2025)](https://stackoverflow.com/questions/79344852/validation-not-updating-in-custom-form-controls-using-angulars-control-value-ac): standard ControlValueAccessor integration for typed values, disabled, touched, required/error messages; test reactive forms and template forms; never double-emit programmatic writes.
- [PrimeNG dropdown clipped in dialog (2016)](https://stackoverflow.com/questions/40484717/primeng-dropdown-hidden-by-dialog), [dropdown z-index (2024)](https://stackoverflow.com/questions/79046794/how-to-apply-z-index-on-primeng-dropdown): shared positioned overlay, stacking and scroll behavior; focus trap and restoration, Escape, viewport edge reposition, keyboard navigation; no arbitrary z-index hacks or per-screen append-to-body boilerplate.

## Reference documentation

- [WPF DataGrid](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/controls/datagrid) and [control performance](https://learn.microsoft.com/en-us/dotnet/framework/wpf/advanced/optimizing-performance-controls): native auto generation, change notifications and virtualization constraints.
- [Angular Material Table API](https://v16.material.angular.dev/components/table/api) distinguishes simple client-array data sources from server-side adapters.
- [PrimeNG Table](https://v19.primeng.org/table) includes dynamic column and lazy/virtual-scroll features that a simpler Ezee API can unify.
- [Angular ControlValueAccessor](https://angular.dev/api/forms/ControlValueAccessor) defines native forms integration.

## Intended minimal user API

Angular local data:

```html
<ezee-data-grid [data]="customers"></ezee-data-grid>
```

WPF:

```xml
<ezee:EzeeDataGrid ItemsSource="{Binding Customers}" />
```

Power users can specify authorized columns, labels/formatters, actions, remote provider and selection explicitly. This is the API goal, not a blanket support claim. Tests must prove both minimal and customized flows. The component owns the internal table markup and defaults; the application owns permissions, business operations and remote data access.
