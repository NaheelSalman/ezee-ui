using System.Threading.Channels;
using EzeeUI.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EzeeUI.Export;

public sealed class ExportService : BackgroundService
{
    private sealed class Job(string owner, ExportRequest request, string path)
    {
        public readonly Guid Id = Guid.NewGuid();
        public readonly string Owner = owner;
        public readonly ExportRequest Request = request;
        public readonly string Path = path;
        public readonly CancellationTokenSource Cancel = new();
        public string State = "queued";
        public string? Error;
        public int Rows;
        public int? Total;
        public DateTimeOffset? CompletedAt;
        public ExportStatus Status => new(Id, State, Rows, Total, Error);
    }
    private readonly Dictionary<Guid, Job> jobs = new();
    private readonly object gate = new();
    private readonly Channel<Job> queue;
    private readonly ExportOptions options;
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<ExportService> logger;
    private readonly string root;

    public ExportService(ExportOptions options, IServiceScopeFactory scopes, ILogger<ExportService> logger)
    {
        if (options.MaxRows < 1 || options.MaxRows > 1_048_575 || options.MaxCellCharacters < 1 || options.MaxTotalCharacters < 1 || options.MaxPages < 1 ||
            options.MaxJobs < 1 || options.MaxJobsPerOwner < 1 || options.Workers < 1 ||
            options.Workers > options.MaxJobs || options.Expiry <= TimeSpan.Zero || options.Timeout <= TimeSpan.Zero)
            throw new ArgumentException("Invalid export limits.");
        this.options = options; this.scopes = scopes; this.logger = logger;
        root = Path.Combine(options.TempRoot ?? Path.GetTempPath(), "ezee-export-" + Guid.NewGuid().ToString("N"));
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(root);
        else Directory.CreateDirectory(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        queue = Channel.CreateBounded<Job>(options.MaxJobs);
    }

    public ExportStatus Start(string owner, ExportRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        if (request.Query is null || request.Format is not ("xlsx" or "pdf") ||
            request.Scope is not ("current" or "allMatching" or "pageRange"))
            throw new ExportRejectedException("Unsupported format, scope or missing grid query.");
        if (request.Scope == "pageRange")
        {
            if (request.FromPage is not int from || request.ToPage is not int to || from < 1 || to < from ||
                (long)to - from + 1 > options.MaxPages || ((long)to - 1) * request.Query.PageSize > int.MaxValue)
                throw new ExportRejectedException("Invalid or excessive page range.");
        }
        else if (request.FromPage != null || request.ToPage != null)
            throw new ExportRejectedException("Page bounds apply only to pageRange.");
        lock (gate)
        {
            if (jobs.Count >= options.MaxJobs || jobs.Values.Count(j => j.Owner == owner) >= options.MaxJobsPerOwner)
                throw new ExportRejectedException("Export capacity reached. Try again after existing jobs expire.");
            var job = new Job(owner, request, Path.Combine(root, Guid.NewGuid().ToString("N") + "." + request.Format));
            jobs.Add(job.Id, job);
            if (!queue.Writer.TryWrite(job))
            {
                jobs.Remove(job.Id); job.Cancel.Dispose();
                throw new ExportRejectedException("Export queue is full.");
            }
            return job.Status;
        }
    }

    public ExportStatus? Get(string owner, Guid id)
    {
        lock (gate) return Find(owner, id)?.Status;
    }
    public ExportStatus? Cancel(string owner, Guid id)
    {
        lock (gate)
        {
            var job = Find(owner, id);
            if (job == null) return null;
            if (job.State is "queued" or "running")
            {
                // Worker observes cancellation and removes partially written output.
                job.Cancel.CancelAsync();
                job.State = "cancelled";
            }
            return job.Status;
        }
    }
    public (Stream Stream, string Format)? Download(string owner, Guid id)
    {
        lock (gate)
        {
            var job = Find(owner, id);
            if (job?.State != "completed" || !File.Exists(job.Path)) return null;
            return (new FileStream(job.Path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete), job.Request.Format);
        }
    }

    private Job? Find(string owner, Guid id) => jobs.TryGetValue(id, out var job) && job.Owner == owner ? job : null;
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(Enumerable.Range(0, options.Workers).Select(_ => WorkerAsync(stoppingToken)).Append(CleanupAsync(stoppingToken)));
    private async Task WorkerAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
            await RunAsync(job, stoppingToken);
    }
    private async Task CleanupAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(options.Expiry.TotalSeconds / 2, 1, 60)));
        while (await timer.WaitForNextTickAsync(token))
        {
            lock (gate)
            {
                foreach (var job in jobs.Values.Where(j => j.CompletedAt != null && DateTimeOffset.UtcNow - j.CompletedAt >= options.Expiry).ToArray())
                {
                    TryDelete(job.Path); jobs.Remove(job.Id); job.Cancel.Dispose();
                }
            }
        }
    }
    private async Task RunAsync(Job job, CancellationToken stop)
    {
        using var timeout = new CancellationTokenSource(options.Timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, timeout.Token, job.Cancel.Token);
        var token = linked.Token;
        try
        {
            lock (gate)
            {
                token.ThrowIfCancellationRequested();
                job.State = "running";
            }
            await using var scope = scopes.CreateAsyncScope();
            var provider = scope.ServiceProvider.GetRequiredService<IExportProvider>();
            await using var reader = await provider.OpenAsync(job.Owner, job.Request.Query, token);
            var headers = reader.Columns.ToArray();
            if (headers.Length is < 1 or > 256) throw new ExportRejectedException("Unsupported export column count.");
            GridQuery query = job.Request.Query;
            int first = job.Request.Scope switch { "current" => query.PageIndex, "pageRange" => job.Request.FromPage!.Value - 1, _ => 0 };
            var page = await reader.QueryAsync(query.WithPage(first), token);
            int last = job.Request.Scope switch { "current" => first, "pageRange" => job.Request.ToPage!.Value - 1, _ => Math.Max(0, page.PageCount - 1) };
            if (job.Request.Scope == "pageRange" && (first >= page.PageCount || last >= page.PageCount))
                throw new ExportRejectedException("Requested pages are outside the matching results.");
            long total = Math.Max(0L, Math.Min((long)page.TotalCount, ((long)last + 1) * query.PageSize) - (long)first * query.PageSize);
            if ((long)last - first + 1 > options.MaxPages || total > options.MaxRows)
                throw new ExportRejectedException("Export exceeds the configured page or row limit.");
            lock (gate) job.Total = (int)total;
            int initialCount = page.TotalCount;
            long characters = 0;
            void CheckCells(IEnumerable<string> cells)
            {
                foreach (var value in cells)
                {
                    if (value == null || value.Length > options.MaxCellCharacters || value.Length > options.MaxTotalCharacters - characters)
                        throw new ExportRejectedException("Export exceeds the configured text size limit.");
                    characters += value.Length;
                }
            }
            CheckCells(headers);
            using (IExportWriter writer = job.Request.Format == "xlsx"
                ? new ExcelExportWriter(job.Path, headers) : new PdfExportWriter(job.Path, headers, options.PdfFontFamily))
            {
                for (int index = first; ; index++)
                {
                    if (index != first) page = await reader.QueryAsync(query.WithPage(index), token);
                    if (page.TotalCount != initialCount || page.Query.PageIndex != index || page.Query.PageSize != query.PageSize ||
                        page.Items.Count != Math.Min(query.PageSize, Math.Max(0L, initialCount - (long)index * query.PageSize)))
                        throw new ExportRejectedException("Data changed during export. Retry with a consistent snapshot.");
                    foreach (var row in page.Items)
                    {
                        token.ThrowIfCancellationRequested();
                        if (row.Cells.Count != headers.Length) throw new InvalidOperationException("Provider returned inconsistent columns.");
                        CheckCells(row.Cells);
                        writer.Write(row);
                        lock (gate) job.Rows++;
                    }
                    if (index == last) break;
                }
                token.ThrowIfCancellationRequested();
                writer.Finish();
            }
            lock (gate)
            {
                token.ThrowIfCancellationRequested();
                if (job.State == "cancelled") throw new OperationCanceledException();
                job.State = "completed";
            }
        }
        catch (OperationCanceledException) when (job.Cancel.IsCancellationRequested || stop.IsCancellationRequested || job.State == "cancelled")
        { lock (gate) job.State = "cancelled"; }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Export {ExportId} failed.", job.Id);
            lock (gate)
            {
                if (job.State != "cancelled")
                {
                    job.State = "failed";
                    job.Error = ex is ExportRejectedException ? ex.Message : timeout.IsCancellationRequested ? "Export timed out." : "Export failed.";
                }
            }
        }
        finally
        {
            lock (gate)
            {
                if (job.State != "completed") TryDelete(job.Path);
                job.CompletedAt = DateTimeOffset.UtcNow;
            }
        }
    }
    private static void TryDelete(string path) { try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        queue.Writer.TryComplete();
        await base.StopAsync(cancellationToken);
        lock (gate)
        {
            foreach (var job in jobs.Values) { TryDelete(job.Path); job.Cancel.Dispose(); }
            jobs.Clear();
            try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
