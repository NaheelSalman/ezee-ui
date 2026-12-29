using EzeeUI.Core;

namespace EzeeUI.Export;

public sealed record ExportRequest(string Format, string Scope, GridQuery Query, int? FromPage = null, int? ToPage = null);
public sealed record ExportStatus(Guid Id, string Status, int RowsProcessed, int? TotalRows, string? Error);
public sealed record ExportRow(IReadOnlyList<string> Cells);

/// <summary>One server-owned dataset. Resolve the owner's authorization and reject unsupported query fields
/// before opening a consistent, deterministic ordered read. Dispose releases snapshot resources.</summary>
public interface IExportProvider
{
    Task<IExportReader> OpenAsync(string owner, GridQuery query, CancellationToken cancellationToken);
}
public interface IExportReader : IAsyncDisposable
{
    IReadOnlyList<string> Columns { get; }
    Task<GridPage<ExportRow>> QueryAsync(GridQuery query, CancellationToken cancellationToken);
}

public sealed class ExportOptions
{
    public int MaxRows { get; set; } = 25_000;
    public int MaxCellCharacters { get; set; } = 100_000;
    public long MaxTotalCharacters { get; set; } = 10_000_000;
    public int MaxPages { get; set; } = 1_000;
    public int MaxJobs { get; set; } = 16;
    public int MaxJobsPerOwner { get; set; } = 3;
    public int Workers { get; set; } = 1;
    public TimeSpan Expiry { get; set; } = TimeSpan.FromMinutes(30);
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(5);
    public string PdfFontFamily { get; set; } = "DejaVu Sans";
    public string? TempRoot { get; set; }
}

public sealed class ExportRejectedException(string message) : Exception(message);
