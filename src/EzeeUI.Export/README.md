# EzeeUI.Export

MIT-licensed asynchronous grid export companion for ASP.NET Core on .NET 10. Generate real Excel (.xlsx) and PDF files from server-authorized data for the current page, all filtered matching rows, or an inclusive page range. Exports report actual processed-row progress, support cancellation and enforce owner-only downloads.

```csharp
builder.Services.AddEzeeExports<OrderExportProvider>();
// Configure host authentication and authorization first.
app.MapEzeeExports(user => ResolveVerifiedTenantAndSubject(user));
```

Implement `IExportProvider` and `IExportReader` using server-owned data, column policies, tenant authorization and consistent paging. Configure a legally available TrueType font resolver for PDF generation. Your host remains responsible for authentication, retention of orphaned files, and consistent database snapshots.

See the [export integration guide](https://github.com/NaheelSalman/ezee-ui/blob/main/docs/export.md) for the endpoint contract, limits and demo. This preview uses bounded, single-instance in-memory jobs and is not a durable distributed export service.
