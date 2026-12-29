using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using EzeeUI.Core;

namespace EzeeUI.Wpf
{
    public enum WpfExportFormat { Xlsx, Pdf }
    public enum WpfExportScope { Current, AllMatching, PageRange }

    public sealed class WpfExportRequest
    {
        public WpfExportRequest(WpfExportFormat format, WpfExportScope scope, GridQuery query, int? fromPage = null, int? toPage = null)
        {
            if (!Enum.IsDefined(typeof(WpfExportFormat), format) || !Enum.IsDefined(typeof(WpfExportScope), scope)) throw new ArgumentException("Invalid export format or scope.");
            if (scope == WpfExportScope.PageRange)
            {
                if (!fromPage.HasValue || !toPage.HasValue || fromPage.Value < 1 || toPage.Value < fromPage.Value) throw new ArgumentException("Enter an inclusive, one-based page range.");
            }
            else if (fromPage.HasValue || toPage.HasValue) throw new ArgumentException("Page bounds require page-range scope.");
            Format = format; Scope = scope; Query = query ?? throw new ArgumentNullException(nameof(query)); FromPage = fromPage; ToPage = toPage;
        }
        public WpfExportFormat Format { get; }
        public WpfExportScope Scope { get; }
        public GridQuery Query { get; }
        public int? FromPage { get; }
        public int? ToPage { get; }
    }
    public sealed class WpfExportStatus
    {
        public WpfExportStatus(Guid id, string status, int rowsProcessed, int? totalRows, string error)
        {
            if (id == Guid.Empty || (status != "queued" && status != "running" && status != "completed" && status != "failed" && status != "cancelled") ||
                rowsProcessed < 0 || totalRows < 0 || totalRows.HasValue && rowsProcessed > totalRows.Value ||
                status == "completed" && (!totalRows.HasValue || rowsProcessed != totalRows.Value))
                throw new ArgumentException("Invalid backend export status.");
            Id = id; Status = status; RowsProcessed = rowsProcessed; TotalRows = totalRows;
            Error = error == null ? null : error.Substring(0, Math.Min(300, error.Length));
        }
        public Guid Id { get; }
        public string Status { get; }
        public int RowsProcessed { get; }
        public int? TotalRows { get; }
        public string Error { get; }
        public bool IsTerminal => Status == "completed" || Status == "failed" || Status == "cancelled";
    }

    /// <summary>Host-provided transport using the same authorized dataset and identity as the remote grid.</summary>
    public interface IWpfExportClient
    {
        Task<WpfExportStatus> StartAsync(WpfExportRequest request, CancellationToken cancellationToken);
        Task<WpfExportStatus> GetStatusAsync(Guid id, CancellationToken cancellationToken);
        Task<WpfExportStatus> CancelAsync(Guid id, CancellationToken cancellationToken);
        Task DownloadAsync(Guid id, WpfExportFormat format, Stream destination, CancellationToken cancellationToken);
    }

    /// <summary>HTTP implementation of docs/export.md. The caller owns the HttpClient and its authentication/redirect policy.</summary>
    public sealed class WpfHttpExportClient : IWpfExportClient
    {
        static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) }
        };
        readonly HttpClient _http;
        readonly Uri _endpoint;
        readonly long _maxDownloadBytes;

        public WpfHttpExportClient(HttpClient httpClient, Uri endpoint, long maxDownloadBytes = 100L * 1024L * 1024L)
        {
            _http = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            if (endpoint == null || !endpoint.IsAbsoluteUri || !string.IsNullOrEmpty(endpoint.UserInfo) || !string.IsNullOrEmpty(endpoint.Query) ||
                !string.IsNullOrEmpty(endpoint.Fragment) || (endpoint.Scheme != Uri.UriSchemeHttps && !(endpoint.Scheme == Uri.UriSchemeHttp && endpoint.IsLoopback)))
                throw new ArgumentException("Use an HTTPS export endpoint or an HTTP loopback demo.", nameof(endpoint));
            if (maxDownloadBytes < 1 || maxDownloadBytes > 1024L * 1024L * 1024L) throw new ArgumentOutOfRangeException(nameof(maxDownloadBytes));
            _endpoint = new Uri(endpoint.AbsoluteUri.TrimEnd('/')); _maxDownloadBytes = maxDownloadBytes;
        }
        /// <summary>Exact bounded shared GridQuery wire representation, suitable for host read-query adapters.</summary>
        public static string SerializeQuery(GridQuery query)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));
            return JsonSerializer.Serialize(QueryWire(query), Json);
        }
        static object QueryWire(GridQuery query) => new { query.PageIndex, query.PageSize, query.SortKey, query.Direction, query.Search, query.SearchFields, query.Filters };
        static string FormatName(WpfExportFormat format)
        {
            if (format == WpfExportFormat.Xlsx) return "xlsx";
            if (format == WpfExportFormat.Pdf) return "pdf";
            throw new ArgumentOutOfRangeException(nameof(format));
        }
        static string ScopeName(WpfExportScope scope)
        {
            if (scope == WpfExportScope.Current) return "current";
            if (scope == WpfExportScope.AllMatching) return "allMatching";
            if (scope == WpfExportScope.PageRange) return "pageRange";
            throw new ArgumentOutOfRangeException(nameof(scope));
        }
        Uri JobUri(Guid id, bool download = false)
        {
            if (id == Guid.Empty) throw new ArgumentException("Job ID required.", nameof(id));
            return new Uri(_endpoint.AbsoluteUri + "/" + id.ToString("D") + (download ? "/download" : ""));
        }
        public async Task<WpfExportStatus> StartAsync(WpfExportRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var payload = JsonSerializer.Serialize(new { format = FormatName(request.Format), scope = ScopeName(request.Scope), query = QueryWire(request.Query), request.FromPage, request.ToPage }, Json);
            using (var message = new HttpRequestMessage(HttpMethod.Post, _endpoint))
            {
                message.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                using (var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    if (response.StatusCode != HttpStatusCode.Accepted) throw new InvalidOperationException("Export request was not accepted.");
                    return await ReadStatusAsync(response, null, cancellationToken).ConfigureAwait(false);
                }
            }
        }
        public Task<WpfExportStatus> GetStatusAsync(Guid id, CancellationToken cancellationToken) => RequestStatus(HttpMethod.Get, id, cancellationToken);
        public Task<WpfExportStatus> CancelAsync(Guid id, CancellationToken cancellationToken) => RequestStatus(HttpMethod.Delete, id, cancellationToken);
        async Task<WpfExportStatus> RequestStatus(HttpMethod method, Guid id, CancellationToken token)
        {
            using (var message = new HttpRequestMessage(method, JobUri(id)))
            using (var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Export job is unavailable to this caller.");
                return await ReadStatusAsync(response, id, token).ConfigureAwait(false);
            }
        }
        // Explicit bounds on status JSON; no arbitrary response-body buffering.
        static async Task<WpfExportStatus> ReadStatusAsync(HttpResponseMessage response, Guid? expectedId, CancellationToken token)
        {
            using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var buffer = new MemoryStream())
            {
                await CopyBounded(stream, buffer, 16384, token).ConfigureAwait(false);
                using (var document = JsonDocument.Parse(buffer.ToArray()))
                {
                    var status = document.RootElement;
                    var id = status.GetProperty("id").GetGuid();
                    if (expectedId.HasValue && expectedId.Value != id) throw new InvalidOperationException("Export job ID mismatch.");
                    var rows = status.GetProperty("rowsProcessed").GetInt32();
                    var total = status.GetProperty("totalRows");
                    var error = status.GetProperty("error");
                    return new WpfExportStatus(id, status.GetProperty("status").GetString(), rows, total.ValueKind == JsonValueKind.Null ? (int?)null : total.GetInt32(),
                        error.ValueKind == JsonValueKind.Null ? null : error.GetString());
                }
            }
        }
        public async Task DownloadAsync(Guid id, WpfExportFormat format, Stream destination, CancellationToken cancellationToken)
        {
            if (destination == null || !destination.CanWrite) throw new ArgumentException("Writable destination required.", nameof(destination));
            var expected = FormatName(format) == "xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf";
            using (var message = new HttpRequestMessage(HttpMethod.Get, JobUri(id, true)))
            using (var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                if (!response.IsSuccessStatusCode || !string.Equals(response.Content.Headers.ContentType?.MediaType, expected, StringComparison.OrdinalIgnoreCase) ||
                    response.Content.Headers.ContentLength > _maxDownloadBytes)
                    throw new InvalidOperationException("Completed export download unavailable, oversized or wrong format.");
                using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    await CopyBounded(stream, destination, _maxDownloadBytes, cancellationToken).ConfigureAwait(false);
            }
        }
        static async Task CopyBounded(Stream source, Stream destination, long limit, CancellationToken token)
        {
            var buffer = new byte[81920]; long total = 0; int count;
            while ((count = await source.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) != 0)
            {
                total += count;
                if (total > limit) throw new InvalidOperationException("Response exceeds configured limit.");
                await destination.WriteAsync(buffer, 0, count, token).ConfigureAwait(false);
            }
        }
    }
}
