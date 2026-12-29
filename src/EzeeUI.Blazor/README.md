# EzeeUI.Blazor

Original MIT-licensed Razor components targeting .NET 10. The grid works with typed scalar DTOs without handwritten table rows.

```razor
@using EzeeUI.Blazor
<EzeeDataGrid Items="customers" />
```

For async data provide `IGridDataSource<TItem>`, which returns a bounded `GridPage<TItem>` for the requested `GridQuery`. The consumer is responsible for authorization, tenant scope, server allowlists and data access; remote global search requires explicitly configured indexed text fields. See [examples](https://github.com/NaheelSalman/ezee-ui/blob/main/docs/blazor.md). Development preview: contracts may change, no NuGet release yet.

For typed filters and backend XLSX/PDF generation see [Blazor documentation](https://github.com/NaheelSalman/ezee-ui/blob/main/docs/blazor.md). The export client uses the real EzeeUI.Export HTTP API.
